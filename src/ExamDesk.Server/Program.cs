using System.Threading.RateLimiting;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Security;
using ExamDesk.Data;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database ----------
var provider = config["Database:Provider"] ?? "PostgreSQL";
var connectionString = config.GetConnectionString("ExamDesk") ?? throw new InvalidOperationException("ConnectionStrings:ExamDesk is not configured.");
builder.Services.AddDbContextFactory<ExamDbContext>(o =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)) o.UseSqlite(connectionString);
    else o.UseNpgsql(connectionString, npg => npg.EnableRetryOnFailure(3));
});

// ---------- Encryption of secret fields (two-factor secrets) ----------
// The key comes from the environment (Security__DataKey) or a key file; it is never stored in the database.
var dataKey = config["Security:DataKey"];
if (string.IsNullOrWhiteSpace(dataKey) && config["Security:DataKeyFile"] is { Length: > 0 } keyFile && File.Exists(keyFile))
    dataKey = File.ReadAllText(keyFile).Trim();
if (string.IsNullOrWhiteSpace(dataKey) && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Security:DataKey (or Security:DataKeyFile) must be configured in production. Generate one with: openssl rand -base64 32");
FieldProtector.Configure(dataKey);

// ---------- Business layer ----------
var apiOptions = new ExamApiOptions();
config.GetSection("ExamDesk").Bind(apiOptions);
builder.Services.AddSingleton(apiOptions);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new PasswordHasher(config.GetValue("Security:BcryptWorkFactor", 12)));
builder.Services.AddSingleton<ExamApi>();
builder.Services.AddHostedService<RetentionWorker>();

// ---------- Protection against brute force / abuse ----------
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = config.GetValue("RateLimit:RequestsPerMinutePerIp", 600),
            Window = TimeSpan.FromMinutes(1)
        }));
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = config.GetValue("RateLimit:LoginsPerMinutePerIp", 30),
        Window = TimeSpan.FromMinutes(1)
    }));
    o.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(new ApiErrorBody { Code = ApiErrorCode.TooManyRequests }, ct);
});

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownProxies.Clear();
    foreach (var proxy in config.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? ["127.0.0.1", "::1"])
        o.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
});
builder.Services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(365));
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 30 * 1024 * 1024);

var app = builder.Build();

// ---------- Startup: schema + first administrator ----------
var factory = app.Services.GetRequiredService<IDbContextFactory<ExamDbContext>>();
await DatabaseInitializer.InitializeAsync(factory);
if (await DatabaseInitializer.EncryptLegacySecretsAsync(factory) is > 0 and var converted)
    app.Logger.LogInformation("Encrypted {Count} two-factor secrets that were stored in plain text", converted);
if (config["Bootstrap:AdminPassword"] is { Length: > 0 } bootstrapPassword)
{
    var created = await DatabaseInitializer.EnsureBootstrapAdminAsync(factory, app.Services.GetRequiredService<PasswordHasher>(),
        config["Bootstrap:AdminUsername"] ?? "admin", bootstrapPassword, "System Administrator");
    if (created) app.Logger.LogWarning("Bootstrap administrator created. The password must be changed at first login.");
}
if (config.GetValue("Demo:SeedData", false))
    await DemoSeeder.SeedIfEmptyAsync(factory, app.Services.GetRequiredService<PasswordHasher>());

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Map business errors to stable JSON bodies; never leak stack traces.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (ApiException ex)
    {
        ctx.Response.StatusCode = ex.HttpStatus;
        await ctx.Response.WriteAsJsonAsync(new ApiErrorBody { Code = ex.Code, Detail = ex.Detail });
    }
    catch (BadHttpRequestException)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new ApiErrorBody { Code = ApiErrorCode.Validation });
    }
    catch (Exception ex) when (!ctx.Response.HasStarted)
    {
        app.Logger.LogError(ex, "Unhandled error on {Path}", ctx.Request.Path);
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new ApiErrorBody { Code = ApiErrorCode.Unknown });
    }
});
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Cache-Control"] = "no-store";
    await next();
});
app.UseRateLimiter();

var api = app.MapGroup("/api/v1");
static CallContext Ctx(HttpContext http)
{
    var auth = http.Request.Headers.Authorization.ToString();
    var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth["Bearer ".Length..].Trim() : null;
    return new CallContext(token, ClientIp(http));
}

api.MapGet("/info", (ExamApi a) => a.Ping());
api.MapGet("/health", async (IDbContextFactory<ExamDbContext> f) =>
{
    await using var db = await f.CreateDbContextAsync();
    return await db.Database.CanConnectAsync() ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503);
});

// Authentication
api.MapPost("/auth/login", (HttpContext h, ExamApi a, LoginRequest r) => a.LoginAsync(Ctx(h), r)).RequireRateLimiting("login");
api.MapPost("/auth/logout", (HttpContext h, ExamApi a) => a.LogoutAsync(Ctx(h)));
api.MapPost("/auth/password", (HttpContext h, ExamApi a, ChangePasswordRequest r) => a.ChangePasswordAsync(Ctx(h), r)).RequireRateLimiting("login");
api.MapPost("/auth/mfa/setup", (HttpContext h, ExamApi a) => a.BeginMfaSetupAsync(Ctx(h)));
api.MapPost("/auth/mfa/confirm", (HttpContext h, ExamApi a, CodeRequest r) => a.ConfirmMfaSetupAsync(Ctx(h), r.Code)).RequireRateLimiting("login");
api.MapPost("/auth/mfa/disable", (HttpContext h, ExamApi a, CodeRequest r) => a.DisableMfaAsync(Ctx(h), r.Code)).RequireRateLimiting("login");

// Users
api.MapPost("/users/search", (HttpContext h, ExamApi a, UserFilter f) => a.GetUsersAsync(Ctx(h), f));
api.MapPost("/users", (HttpContext h, ExamApi a, UserSaveRequest r) => a.SaveUserAsync(Ctx(h), r));
api.MapPost("/users/import", (HttpContext h, ExamApi a, List<UserImportRow> rows) => a.ImportUsersAsync(Ctx(h), rows));
api.MapPost("/users/{id:int}/unlock", (HttpContext h, ExamApi a, int id) => a.UnlockUserAsync(Ctx(h), id));
api.MapPost("/users/{id:int}/anonymize", (HttpContext h, ExamApi a, int id) => a.AnonymizeUserAsync(Ctx(h), id));

// Categories & tests
api.MapGet("/categories", (HttpContext h, ExamApi a) => a.GetCategoriesAsync(Ctx(h)));
api.MapPost("/categories", (HttpContext h, ExamApi a, CategoryDto c) => a.SaveCategoryAsync(Ctx(h), c));
api.MapDelete("/categories/{id:int}", (HttpContext h, ExamApi a, int id) => a.DeleteCategoryAsync(Ctx(h), id));
api.MapGet("/tests", (HttpContext h, ExamApi a) => a.GetTestsAsync(Ctx(h)));
api.MapGet("/tests/{id:int}", (HttpContext h, ExamApi a, int id) => a.GetTestAsync(Ctx(h), id));
api.MapPost("/tests", (HttpContext h, ExamApi a, TestDetailDto t) => a.SaveTestAsync(Ctx(h), t));
api.MapDelete("/tests/{id:int}", (HttpContext h, ExamApi a, int id) => a.DeleteTestAsync(Ctx(h), id));
api.MapPost("/tests/{id:int}/copy", (HttpContext h, ExamApi a, int id, string? suffix) => a.CopyTestAsync(Ctx(h), id, suffix));
api.MapPost("/tests/{id:int}/import", (HttpContext h, ExamApi a, int id, ImportRequest r) => { r.TestId = id; return a.ImportQuestionsAsync(Ctx(h), r); });
api.MapGet("/tests/{id:int}/versions", (HttpContext h, ExamApi a, int id) => a.GetTestVersionsAsync(Ctx(h), id));
api.MapGet("/tests/{id:int}/access-codes", (HttpContext h, ExamApi a, int id) => a.GetAccessCodesAsync(Ctx(h), id));
api.MapPost("/access-codes", (HttpContext h, ExamApi a, AccessCodeRequest r) => a.CreateAccessCodeAsync(Ctx(h), r));
api.MapDelete("/access-codes/{id:int}", (HttpContext h, ExamApi a, int id) => a.RevokeAccessCodeAsync(Ctx(h), id));

// Student testing
api.MapGet("/student/tests", (HttpContext h, ExamApi a) => a.GetAvailableTestsAsync(Ctx(h)));
api.MapPost("/student/redeem", (HttpContext h, ExamApi a, CodeRequest r) => a.RedeemAccessCodeAsync(Ctx(h), r.Code)).RequireRateLimiting("login");
api.MapPost("/attempts", (HttpContext h, ExamApi a, StartAttemptRequest r) => a.StartAttemptAsync(Ctx(h), r));
api.MapGet("/attempts/active", async (HttpContext h, ExamApi a) => await a.GetActiveAttemptAsync(Ctx(h)) is { } s ? Results.Ok(s) : Results.NoContent());
api.MapPut("/attempts/{id:int}/answers", (HttpContext h, ExamApi a, int id, SaveAnswerRequest r) => a.SaveAnswerAsync(Ctx(h), id, r));
api.MapPost("/attempts/{id:int}/submit", (HttpContext h, ExamApi a, int id) => a.SubmitAttemptAsync(Ctx(h), id));
api.MapGet("/attempts/mine", (HttpContext h, ExamApi a) => a.GetMyResultsAsync(Ctx(h)));
api.MapGet("/attempts/{id:int}/review", (HttpContext h, ExamApi a, int id) => a.GetAttemptReviewAsync(Ctx(h), id));

// Results, audit, maintenance
api.MapPost("/results/search", (HttpContext h, ExamApi a, ResultFilter f) => a.SearchResultsAsync(Ctx(h), f));
api.MapGet("/dashboard", (HttpContext h, ExamApi a) => a.GetDashboardAsync(Ctx(h)));
api.MapPost("/audit/search", (HttpContext h, ExamApi a, AuditFilter f) => a.SearchAuditAsync(Ctx(h), f));
api.MapPost("/maintenance/retention", (HttpContext h, ExamApi a) => a.RunRetentionAsync(Ctx(h)));

app.Run();

static string ClientIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

/// <summary>Applies the data-retention policy once a day (automatic deletion / anonymization).</summary>
internal sealed class RetentionWorker(ExamApi api, ILogger<RetentionWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                if (await api.RunScheduledRetentionAsync() is { } r)
                    log.LogInformation("Retention run: {Anonymized} users anonymized, {Results} results deleted", r.AnonymizedUsers, r.DeletedAttempts);
            }
            catch (Exception ex) { log.LogError(ex, "Retention run failed"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public partial class Program;
