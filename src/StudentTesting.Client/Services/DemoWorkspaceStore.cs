using System.Text.Json;
using SQLite;

namespace StudentTesting.Client.Services;

public sealed class DemoWorkspaceStore : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SQLiteConnection _database;

    public DemoWorkspaceStore(string databasePath)
    {
        _database = new SQLiteConnection(databasePath);
        _database.CreateTable<DemoWorkspaceStateRow>();
    }

    public T? Load<T>() where T : class
    {
        var row = _database.Find<DemoWorkspaceStateRow>(1);
        return row is null ? null : JsonSerializer.Deserialize<T>(row.Payload, JsonOptions);
    }

    public void Save<T>(T state)
    {
        var row = new DemoWorkspaceStateRow
        {
            Id = 1,
            Payload = JsonSerializer.Serialize(state, JsonOptions)
        };
        _database.RunInTransaction(() => _database.InsertOrReplace(row));
    }

    public void Dispose() => _database.Dispose();
}

[Table("workspace_state")]
public sealed class DemoWorkspaceStateRow
{
    [PrimaryKey]
    public int Id { get; set; }

    [NotNull]
    public string Payload { get; set; } = string.Empty;
}

public sealed record DemoWorkspaceSnapshot(
    List<DemoUser> Users,
    Dictionary<string, DemoCredential> Credentials,
    Dictionary<Guid, List<QuizQuestion>> Questions,
    Dictionary<Guid, string> CorrectOptions,
    Dictionary<string, DemoInviteState> Invites,
    Dictionary<Guid, DemoAttemptState> Attempts,
    List<AttemptResult> Results,
    Dictionary<Guid, Guid> ResultOwners,
    HashSet<Guid> InactiveQuizzes,
    Dictionary<Guid, QuizSummary> QuizSummaries,
    Dictionary<Guid, AssessmentRules>? Rules = null);

public sealed record DemoCredential(byte[] Salt, byte[] PasswordHash);

public sealed record DemoInviteState(Guid Id, Guid QuizId, DateTimeOffset ExpiresAtUtc, Guid? RedeemedBy);

public sealed record DemoAttemptState(
    Guid QuizId,
    Guid UserId,
    AttemptInProgress Attempt,
    Dictionary<Guid, string?> Answers,
    Dictionary<Guid, string> CorrectOptions);
