using ExamDesk.Core.Domain;
using ExamDesk.Core.Scoring;
using ExamDesk.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public static class DatabaseInitializer
{
    /// <summary>Creates the schema when missing and records the schema version for future upgrades.</summary>
    public static async Task InitializeAsync(IDbContextFactory<ExamDbContext> factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        if (db.Database.IsSqlite())
        {
            // WAL lets readers work while an answer is being written; FULL sync protects results on power loss.
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
            await db.Database.ExecuteSqlRawAsync("PRAGMA synchronous=FULL;");
        }
        var version = await db.Settings.FirstOrDefaultAsync(s => s.Key == "Schema.Version");
        if (version is null)
        {
            // Freshly created by EnsureCreated: already at the current schema.
            db.Settings.Add(new AppSetting { Key = "Schema.Version", Value = ExamDbContext.SchemaVersion.ToString() });
        }
        else
        {
            var current = int.TryParse(version.Value, out var v) ? v : 1;
            if (current < 2) await UpgradeTo2Async(db);
            if (current < 3) await UpgradeTo3Async(db);
            version.Value = ExamDbContext.SchemaVersion.ToString();
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Upgrades databases created by version 1.0 in place, keeping all data.</summary>
    private static async Task UpgradeTo2Async(ExamDbContext db)
    {
        var sql = db.Database.IsSqlite()
            ? "ALTER TABLE \"Tests\" ADD COLUMN \"IsSharedTemplate\" INTEGER NOT NULL DEFAULT 0"
            : "ALTER TABLE \"Tests\" ADD COLUMN IF NOT EXISTS \"IsSharedTemplate\" boolean NOT NULL DEFAULT FALSE";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    /// <summary>Version 3: two-factor secrets are stored encrypted, which needs longer columns (PostgreSQL only; SQLite has no length limits).</summary>
    private static async Task UpgradeTo3Async(ExamDbContext db)
    {
        if (db.Database.IsSqlite()) return;
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" ALTER COLUMN \"MfaSecret\" TYPE character varying(256)");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" ALTER COLUMN \"PendingMfaSecret\" TYPE character varying(256)");
    }

    /// <summary>
    /// When the server has a data protection key, re-saves two-factor secrets that are still plain text
    /// (created before encryption was switched on) so that they are stored encrypted. Returns the number converted.
    /// </summary>
    public static async Task<int> EncryptLegacySecretsAsync(IDbContextFactory<ExamDbContext> factory)
    {
        if (!FieldProtector.IsEnabled) return 0;
        await using var db = await factory.CreateDbContextAsync();
        // Raw SQL sees the stored text (the EF converter would already decrypt it).
        var ids = await db.Database.SqlQueryRaw<int>(
            "SELECT \"Id\" AS \"Value\" FROM \"Users\" WHERE (\"MfaSecret\" IS NOT NULL AND \"MfaSecret\" NOT LIKE 'enc1:%') " +
            "OR (\"PendingMfaSecret\" IS NOT NULL AND \"PendingMfaSecret\" NOT LIKE 'enc1:%')").ToListAsync();
        if (ids.Count == 0) return 0;
        var users = await db.Users.Where(u => ids.Contains(u.Id)).ToListAsync();
        foreach (var u in users)
        {
            var entry = db.Entry(u);
            if (u.MfaSecret is not null) entry.Property(x => x.MfaSecret).IsModified = true;
            if (u.PendingMfaSecret is not null) entry.Property(x => x.PendingMfaSecret).IsModified = true;
        }
        await db.SaveChangesAsync();
        return users.Count;
    }

    /// <summary>Creates the first system administrator on an empty server database.</summary>
    public static async Task<bool> EnsureBootstrapAdminAsync(IDbContextFactory<ExamDbContext> factory, PasswordHasher hasher, string username, string password, string fullName)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Users.AnyAsync()) return false;
        if (!PasswordPolicy.IsValid(password)) throw new InvalidOperationException("Bootstrap admin password does not satisfy the password policy.");
        db.Users.Add(new User
        {
            Username = username.Trim().ToLowerInvariant(),
            FullName = fullName,
            Role = UserRole.SystemAdministrator,
            PasswordHash = hasher.Hash(password),
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow
        });
        db.AuditLog.Add(new AuditEntry { Timestamp = DateTime.UtcNow, Category = AuditCategory.Administration, Action = "BootstrapAdminCreated", Username = username });
        await db.SaveChangesAsync();
        return true;
    }
}

/// <summary>Fictional demo data — no real personal data is ever used in demo mode.</summary>
public static class DemoSeeder
{
    public sealed record DemoAccount(string Username, string Password, UserRole Role, string FullName);

    public static readonly DemoAccount[] Accounts =
    {
        new("admin", "Admin#Demo2026", UserRole.SystemAdministrator, "Demo System Administrator"),
        new("testadmin", "Tests#Demo2026", UserRole.TestAdministrator, "Demo Test Administrator"),
        new("teacher", "Teach#Demo2026", UserRole.Teacher, "Demo Teacher"),
        new("student", "Study#Demo2026", UserRole.Student, "Demo Student"),
    };

    private const string ExtraStudentPassword = "Study#Demo2026";

    private static readonly string[] ExtraStudents =
    {
        "Alex Example", "Maria Sample", "Ivan Testov", "Laura Demo", "Peter Placeholder", "Anna Fictive", "Jonas Mock", "Elena Specimen"
    };

    /// <summary>
    /// Demo databases created before the shared library existed (schema 1) have an empty library.
    /// Marks the demo security test as a template once, so the feature can be tried right after an upgrade.
    /// </summary>
    private static async Task MarkDemoTemplateAsync(ExamDbContext db)
    {
        const string flag = "Demo.TemplateMarked";
        if (await db.Settings.AnyAsync(s => s.Key == flag)) return;
        if (!await db.Tests.AnyAsync(t => t.IsSharedTemplate))
        {
            var test = await db.Tests.FirstOrDefaultAsync(t => t.Title == "Information Security Fundamentals" && !t.IsDeleted);
            if (test is not null) test.IsSharedTemplate = true;
        }
        db.Settings.Add(new AppSetting { Key = flag, Value = "1" });
        await db.SaveChangesAsync();
    }

    public static async Task<bool> SeedIfEmptyAsync(IDbContextFactory<ExamDbContext> factory, PasswordHasher hasher)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Users.AnyAsync())
        {
            await MarkDemoTemplateAsync(db);
            return false;
        }
        var now = DateTime.UtcNow;

        foreach (var a in Accounts)
            db.Users.Add(new User
            {
                Username = a.Username, FullName = a.FullName, Role = a.Role, PasswordHash = hasher.Hash(a.Password), CreatedAt = now,
                Email = $"{a.Username}@demo.example", StudentNumber = a.Role == UserRole.Student ? "DEMO-0001" : null
            });
        var extraHash = hasher.Hash(ExtraStudentPassword);
        for (var i = 0; i < ExtraStudents.Length; i++)
            db.Users.Add(new User
            {
                Username = $"student{i + 2:00}", FullName = ExtraStudents[i], Role = UserRole.Student, PasswordHash = extraHash, CreatedAt = now,
                Email = $"student{i + 2:00}@demo.example", StudentNumber = $"DEMO-{i + 2:0000}"
            });

        var itCat = new Category { Name = "Information Technology", Description = "Computer and network fundamentals" };
        var secCat = new Category { Name = "Information Security", Description = "Security awareness" };
        db.Categories.AddRange(itCat, secCat);
        await db.SaveChangesAsync();

        var admin = await db.Users.FirstAsync(u => u.Username == "testadmin");
        var t1 = BuildTest("Computer Science Basics", "Hardware, software and networking fundamentals.", itCat, 20, 60, ItQuestions);
        var t2 = BuildTest("Information Security Fundamentals", "Passwords, phishing, encryption and safe behaviour online.", secCat, 15, 70, SecurityQuestions);
        t2.MaxAttempts = 3;
        t2.IsSharedTemplate = true; // appears in the teachers' shared library
        var t3 = BuildTest("Networking Quiz (code only)", "Available only with an access code / QR code from the teacher.", itCat, 10, 50, ItQuestions.Skip(8).ToArray());
        t3.OpenToAllStudents = false;
        t3.AllowNavigation = false;
        foreach (var t in new[] { t1, t2, t3 }) t.CreatedById = admin.Id;
        db.Tests.AddRange(t1, t2, t3);
        await db.SaveChangesAsync();

        foreach (var t in new[] { t1, t2, t3 })
            db.TestVersions.Add(new TestVersion
            {
                TestId = t.Id, Version = 1, CreatedAt = now, CreatedById = admin.Id, CreatedByName = admin.FullName,
                SnapshotJson = System.Text.Json.JsonSerializer.Serialize(new { t.Title, Questions = t.Questions.Select(q => new { q.ExternalId, q.Text }) })
            });

        // Historical results so that statistics, filtering and export can be demonstrated immediately.
        var rnd = new Random(2026);
        var students = await db.Users.Where(u => u.Role == UserRole.Student && u.Username != "student").ToListAsync();
        foreach (var s in students)
        foreach (var t in new[] { t1, t2 })
        {
            var started = now.AddDays(-rnd.Next(1, 40)).AddMinutes(-rnd.Next(0, 600));
            var snapshot = new AttemptSnapshot
            {
                Questions = t.Questions.Select(q => new SnapshotQuestion
                {
                    QuestionId = q.Id, ExternalId = q.ExternalId, Text = q.Text, Category = q.Category, Explanation = q.Explanation,
                    Options = q.Options.Select(o => new SnapshotOption { Id = o.Id, Text = o.Text, IsCorrect = o.IsCorrect }).ToList()
                }).ToList()
            };
            var attempt = new TestAttempt
            {
                TestId = t.Id, UserId = s.Id, TestVersion = 1, TestTitle = t.Title, StartedAt = started,
                FinishedAt = started.AddMinutes(rnd.Next(4, Math.Max(5, t.TimeLimitMinutes))), Status = AttemptStatus.Submitted,
                AllowNavigation = t.AllowNavigation, SnapshotJson = snapshot.ToJson(), PassThresholdPercent = t.PassThresholdPercent
            };
            var skill = 0.45 + rnd.NextDouble() * 0.5;
            var answers = new Dictionary<int, int[]>();
            foreach (var q in snapshot.Questions)
            {
                var pick = rnd.NextDouble() < skill
                    ? q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToArray()
                    : new[] { q.Options[rnd.Next(q.Options.Count)].Id };
                answers[q.QuestionId] = pick;
                attempt.Answers.Add(new AttemptAnswer { QuestionId = q.QuestionId, SelectedOptionIds = ScoreCalculator.FormatIds(pick), AnsweredAt = attempt.FinishedAt!.Value });
            }
            var score = ScoreCalculator.Calculate(snapshot, answers, t.PassThresholdPercent);
            attempt.CorrectCount = score.Correct;
            attempt.IncorrectCount = score.Incorrect;
            attempt.UnansweredCount = score.Unanswered;
            attempt.TotalQuestions = score.Total;
            attempt.ScorePercent = score.Percent;
            attempt.Passed = score.Passed;
            db.Attempts.Add(attempt);
        }
        db.AuditLog.Add(new AuditEntry { Timestamp = now, Category = AuditCategory.Administration, Action = "DemoDataCreated", Username = "system" });
        await db.SaveChangesAsync();
        return true;
    }

    private static Test BuildTest(string title, string description, Category cat, int minutes, double threshold, (string id, string cat, string text, string[] options, int[] correct, string? expl)[] questions)
    {
        var now = DateTime.UtcNow;
        var test = new Test
        {
            Title = title, Description = description, Category = cat, TimeLimitMinutes = minutes, PassThresholdPercent = threshold,
            IsPublished = true, OpenToAllStudents = true, AllowReview = true, AllowNavigation = true, CreatedAt = now, UpdatedAt = now, Version = 1
        };
        var i = 0;
        foreach (var q in questions)
            test.Questions.Add(new Question
            {
                ExternalId = q.id, Category = q.cat, Text = q.text, Explanation = q.expl, OrderIndex = i++,
                Options = q.options.Select((o, j) => new AnswerOption { Text = o, IsCorrect = q.correct.Contains(j), OrderIndex = j }).ToList()
            });
        return test;
    }

    private static readonly (string, string, string, string[], int[], string?)[] ItQuestions =
    {
        ("IT01", "Hardware", "Which component executes program instructions?", new[] { "CPU", "Hard disk", "Monitor", "Power supply" }, new[] { 0 }, "The central processing unit (CPU) fetches and executes instructions."),
        ("IT02", "Hardware", "Which of these are input devices?", new[] { "Keyboard", "Speaker", "Mouse", "Scanner" }, new[] { 0, 2, 3 }, "Keyboard, mouse and scanner send data into the computer; a speaker is an output device."),
        ("IT03", "Hardware", "What happens to data in RAM when the computer is switched off?", new[] { "It is lost", "It is moved to the CPU", "It stays until overwritten", "It is compressed" }, new[] { 0 }, "RAM is volatile memory."),
        ("IT04", "Software", "Which of the following is an operating system?", new[] { "Windows 11", "Microsoft Excel", "Google Chrome", "Adobe Reader" }, new[] { 0 }, null),
        ("IT05", "Software", "How many bits are in one byte?", new[] { "4", "8", "16", "1024" }, new[] { 1 }, "1 byte = 8 bits."),
        ("IT06", "Software", "Which file formats are spreadsheet formats?", new[] { ".xlsx", ".docx", ".ods", ".mp3" }, new[] { 0, 2 }, ".xlsx (Excel) and .ods (OpenDocument) are spreadsheet formats."),
        ("IT07", "Software", "What does a compiler do?", new[] { "Translates source code into machine code", "Deletes viruses", "Stores files in the cloud", "Connects to Wi-Fi" }, new[] { 0 }, null),
        ("IT08", "Data", "What is 1 kibibyte (KiB)?", new[] { "1000 bytes", "1024 bytes", "1024 bits", "8 bytes" }, new[] { 1 }, "Binary prefixes: 1 KiB = 2^10 = 1024 bytes."),
        ("IT09", "Networks", "What does IP stand for?", new[] { "Internet Protocol", "Internal Program", "Integrated Processor", "Input Port" }, new[] { 0 }, null),
        ("IT10", "Networks", "Which device forwards packets between different networks?", new[] { "Router", "Keyboard", "Monitor", "Printer" }, new[] { 0 }, null),
        ("IT11", "Networks", "Which protocol translates domain names into IP addresses?", new[] { "DNS", "FTP", "SMTP", "USB" }, new[] { 0 }, "The Domain Name System resolves names like example.com."),
        ("IT12", "Networks", "Which are valid private IPv4 address ranges?", new[] { "192.168.0.0/16", "10.0.0.0/8", "8.8.8.0/24", "172.16.0.0/12" }, new[] { 0, 1, 3 }, "RFC 1918 defines 10/8, 172.16/12 and 192.168/16 as private."),
        ("IT13", "Networks", "Which port does HTTPS use by default?", new[] { "21", "80", "443", "3389" }, new[] { 2 }, null),
        ("IT14", "Data", "Which number system uses digits 0–9 and letters A–F?", new[] { "Binary", "Octal", "Decimal", "Hexadecimal" }, new[] { 3 }, null),
        ("IT15", "Software", "What is the purpose of a database index?", new[] { "Speed up data lookup", "Encrypt data", "Back up data", "Compress images" }, new[] { 0 }, null),
    };

    private static readonly (string, string, string, string[], int[], string?)[] SecurityQuestions =
    {
        ("SEC01", "Passwords", "Which password is the strongest?", new[] { "password123", "Summer2024", "t7#Kq!v9Lp2@wZ", "qwerty" }, new[] { 2 }, "Long, random passwords with mixed character types are hardest to guess."),
        ("SEC02", "Phishing", "Which are typical signs of a phishing e-mail?", new[] { "Urgent request to verify your account", "Sender address that does not match the organisation", "Correct personal greeting from a known colleague", "Link pointing to an unexpected domain" }, new[] { 0, 1, 3 }, "Urgency, spoofed senders and mismatched links are classic phishing signals."),
        ("SEC03", "Authentication", "What is multi-factor authentication?", new[] { "Using two or more different types of proof of identity", "Using a very long password", "Logging in from two computers", "Changing the password every week" }, new[] { 0 }, null),
        ("SEC04", "Encryption", "What does HTTPS protect?", new[] { "Data in transit between browser and server", "Files on your hard drive", "Your computer from viruses", "Your screen from shoulder surfing" }, new[] { 0 }, "TLS encrypts the connection, not stored data."),
        ("SEC05", "Malware", "What is ransomware?", new[] { "Malware that encrypts files and demands payment", "A type of firewall", "A backup program", "An antivirus scanner" }, new[] { 0 }, null),
        ("SEC06", "Backups", "Which practices follow the 3-2-1 backup rule?", new[] { "Three copies of data", "Two different media types", "One copy off-site", "One copy on the same disk only" }, new[] { 0, 1, 2 }, "3 copies, 2 media types, 1 off-site."),
        ("SEC07", "Privacy", "Under GDPR, which of these is personal data?", new[] { "A student's name", "A student ID number", "The average score of a whole class", "An e-mail address" }, new[] { 0, 1, 3 }, "Aggregated statistics that cannot identify a person are not personal data."),
        ("SEC08", "Passwords", "Where should passwords be stored by an application?", new[] { "As salted hashes (bcrypt/Argon2)", "In plain text", "Base64-encoded", "In the source code" }, new[] { 0 }, null),
        ("SEC09", "Web", "What does SQL injection exploit?", new[] { "Unsanitized input concatenated into SQL queries", "Weak Wi-Fi passwords", "Outdated monitors", "Large file uploads" }, new[] { 0 }, "Parameterized queries prevent SQL injection."),
        ("SEC10", "Social engineering", "A caller claims to be IT support and asks for your password. What should you do?", new[] { "Refuse and report the call", "Give the password", "Give only half of it", "Send it by e-mail instead" }, new[] { 0 }, null),
    };
}
