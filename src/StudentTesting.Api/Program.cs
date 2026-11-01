using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;
using StudentTesting.Api.Endpoints;
using StudentTesting.Api.Security;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Database or DATABASE_URL.");
var signingKey = builder.Configuration["Authentication:SigningKey"]
    ?? Environment.GetEnvironmentVariable("JWT_SIGNING_KEY")
    ?? throw new InvalidOperationException("Set Authentication__SigningKey or JWT_SIGNING_KEY.");
if (Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("The JWT signing key must contain at least 32 UTF-8 bytes.");

var issuer = builder.Configuration["Authentication:Issuer"] ?? "StudentTesting.Api";
var audience = builder.Configuration["Authentication:Audience"] ?? "StudentTesting.Client";

builder.Services.AddDbContext<TestingDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<AuditWriter>();
builder.Services.AddSingleton<EntraIdentityTokenValidator>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy, out var address))
            options.KnownProxies.Add(address);
    }
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseForwardedHeaders();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAuthEndpoints();
app.MapQuizEndpoints();
app.MapInviteEndpoints();
app.MapAttemptEndpoints();
app.MapAdminEndpoints();

await InitializeDatabaseAsync(app);
app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<TestingDbContext>();
    await db.Database.MigrateAsync();

    var email = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_EMAIL");
    var password = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD");
    if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        return;
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        throw new InvalidOperationException("Set both BOOTSTRAP_ADMIN_EMAIL and BOOTSTRAP_ADMIN_PASSWORD.");
    if (!PasswordPolicy.IsValid(password))
        throw new InvalidOperationException("The bootstrap administrator password does not meet the password policy.");

    var normalizedEmail = email.Trim().ToUpperInvariant();
    if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail))
        return;

    db.Users.Add(new AppUser
    {
        Email = email.Trim(),
        NormalizedEmail = normalizedEmail,
        DisplayName = "System Administrator",
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Role = Roles.SystemAdministrator
    });
    await db.SaveChangesAsync();
}

public partial class Program;
