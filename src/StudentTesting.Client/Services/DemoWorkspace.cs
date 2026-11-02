using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;

namespace StudentTesting.Client.Services;

public sealed partial class DemoWorkspace
{
    private readonly DemoWorkspaceStore _store;
    private readonly Dictionary<Guid, List<QuizQuestion>> _questions = [];
    private readonly Dictionary<Guid, string> _correctOptions = [];
    private readonly Dictionary<string, DemoInviteState> _invites = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, DemoAttemptState> _attempts = [];
    private readonly List<AttemptResult> _results = [];
    private readonly Dictionary<Guid, Guid> _resultOwners = [];
    private readonly HashSet<Guid> _inactiveQuizzes = [];
    private readonly Dictionary<string, DemoCredential> _credentials = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DemoUser> _users = [];
    private bool _initialized;

    public DemoWorkspace(DemoWorkspaceStore store)
    {
        _store = store;
        SeedDefaults();
    }

    public void Initialize()
    {
        if (_initialized)
            return;

        var snapshot = _store.Load<DemoWorkspaceSnapshot>();
        if (snapshot is null)
            SaveState();
        else
            Restore(snapshot);
        EnsureStudioExamples();
        _initialized = true;
    }

    public void Reset()
    {
        ClearState();
        SeedDefaults();
        EnsureStudioExamples();
        SaveState();
        _initialized = true;
    }

    private void SeedDefaults()
    {
        _users.AddRange(
        [
            new(Guid.Parse("5644ce8d-e7be-428b-a66f-9bacdd3109a1"), "Alex Morgan", "admin@demo.invalid", Roles.SystemAdministrator, true),
            new(Guid.Parse("7aed68cd-3232-4c7a-89e2-e3599f86941e"), "Jamie Taylor", "tests@demo.invalid", Roles.TestAdministrator, true),
            new(Guid.Parse("f7a2c363-81ba-4c15-a499-93b1a1af6d1b"), "Jordan Lee", "teacher@demo.invalid", Roles.Teacher, true),
            new(Guid.Parse("00b53c03-0d68-4401-8ed2-20f14e74c0d2"), "Demo Student", "student.demo@demo.invalid", Roles.Student, true),
            new(Guid.Parse("7aa71812-2c37-46ec-9151-8a10405c0e0a"), "Riley Parker", "riley.parker@demo.invalid", Roles.Student, true),
            new(Guid.Parse("8f2ab5a8-7452-4327-99c8-246993e259b0"), "Casey Brown", "casey.brown@demo.invalid", Roles.Student, true)
        ]);
        AddSeedCredential("admin@demo.invalid", "DemoAdmin2026!");
        AddSeedCredential("tests@demo.invalid", "DemoTests2026!");
        AddSeedCredential("teacher@demo.invalid", "DemoTeacher2026!");
        AddSeedCredential("student.demo@demo.invalid", "DemoStudent2026!");
        AddSeedCredential("riley.parker@demo.invalid", "DemoStudent2026!");
        AddSeedCredential("casey.brown@demo.invalid", "DemoStudent2026!");
        AddQuiz(
            Guid.Parse("f4d15b43-18a7-4e8f-a790-245c803c0921"),
            "English grammar essentials",
            10,
            1,
            true,
            [
                new("Choose the correct form: She ___ to university every day.", "go", "goes", "going", "gone", "B"),
                new("What is the past tense of \"write\"?", "writed", "written", "wrote", "writing", "C"),
                new("Choose the correct article: I saw ___ interesting film.", "an", "a", "the", "no article", "A")
            ]);
        AddQuiz(
            Guid.Parse("7d9d4b8c-89e2-49e9-9f63-98c1db40f164"),
            "Academic vocabulary",
            15,
            2,
            true,
            [
                new("Which word means \"to make something clear\"?", "clarify", "complicate", "assume", "interrupt", "A"),
                new("A reliable source is one that is...", "very recent", "trustworthy", "very long", "anonymous", "B"),
                new("Choose the closest meaning to \"significant\".", "ordinary", "temporary", "important", "uncertain", "C")
            ]);
        SeedLearningHistory();
    }

    private void SeedLearningHistory()
    {
        // Seed snapshots directly: demo history must not run live attempts or persist halfway through initialization.
        var quizId = Guid.Parse("a6d05de2-78a2-48ed-b5c2-1584c12a3854");
        AddQuiz(quizId, "Digital literacy & information security", 20, 3, false,
        [
            new("Which action best protects an institutional account?", "Reuse a password", "Enable multifactor authentication", "Share the login", "Disable updates", "B"),
            new("You receive an unexpected sign-in link. What should you do?", "Enter your password", "Forward it to students", "Open the official site directly", "Reply with a code", "C"),
            new("Which source is most suitable for academic research?", "An anonymous comment", "An unsourced post", "A promotional banner", "A peer-reviewed publication", "D"),
            new("Where should confidential student records be kept?", "An approved access-controlled system", "A public folder", "A shared personal account", "An open chat", "A"),
            new("What does a backup restore test verify?", "The desktop theme", "That saved data can be recovered", "The Wi-Fi password", "The screen resolution", "B")
        ]);
        var students = _users.Where(u => u.Role == Roles.Student).ToArray();
        for (var index = 0; index < students.Length; index++)
        {
            var questions = _questions[quizId];
            var review = questions.Select((q, n) => {
                var correct = _correctOptions[q.Id];
                var selected = n == index ? "C" : correct;
                string Answer(string option) => option switch { "A" => q.OptionA, "B" => q.OptionB, "C" => q.OptionC, _ => q.OptionD };
                return new QuestionReview(q.Id, q.Text, Answer(selected), Answer(correct), selected == correct);
            }).ToArray();
            var id = Guid.NewGuid();
            var ended = DateTimeOffset.UtcNow.AddDays(-index - 1);
            _results.Add(new AttemptResult(id, quizId, _quizSummaries[quizId].Title, students[index].Name,
                ended.AddMinutes(-8), ended, review.Count(r => r.IsCorrect), review.Length, review));
            _resultOwners.Add(id, students[index].Id);
        }
        // The first student has an assigned invitation, ready to exercise the complete offline flow.
        var assigned = Guid.Parse("f4d15b43-18a7-4e8f-a790-245c803c0921");
        _invites.Add("sample-assignment", new DemoInviteState(Guid.NewGuid(), assigned, DateTimeOffset.UtcNow.AddYears(1), students[0].Id));
    }

    public IReadOnlyList<DemoUser> Users => _users;
    public static IReadOnlyList<DemoLoginHint> SampleLogins =>
    [
        new("System administrator", "admin@demo.invalid", "DemoAdmin2026!"),
        new("Test administrator", "tests@demo.invalid", "DemoTests2026!"),
        new("Teacher / observer", "teacher@demo.invalid", "DemoTeacher2026!"),
        new("Student", "student.demo@demo.invalid", "DemoStudent2026!")
    ];
    public IReadOnlyList<AttemptResult> Results => _results.OrderByDescending(result => result.SubmittedAtUtc).ToArray();
    public IReadOnlyList<AttemptResult> GetResults(Guid studentId) =>
        _results.Where(result => _resultOwners.GetValueOrDefault(result.AttemptId) == studentId)
            .OrderByDescending(result => result.SubmittedAtUtc)
            .ToArray();
    public IReadOnlyList<QuizSummary> AllQuizzes => _questions.Keys
        .Where(id => _quizSummaries.ContainsKey(id) && !_inactiveQuizzes.Contains(id))
        .Select(id => _quizSummaries[id])
        .OrderBy(quiz => quiz.Title)
        .ToArray();

    private readonly Dictionary<Guid, QuizSummary> _quizSummaries = [];

    public DemoUser GetDemoUserForRole(string role) =>
        _users.First(user => user.Role == role);

    public IReadOnlyList<QuizSummary> GetAvailableQuizzes(Guid studentId)
    {
        var allowed = _invites.Values
            .Where(invite => invite.RedeemedBy == studentId)
            .Select(invite => invite.QuizId)
            .ToHashSet();
        return AllQuizzes.Where(quiz => !quiz.RequiresInvitation || allowed.Contains(quiz.Id)).ToArray();
    }

    public IReadOnlyList<QuizQuestion> GetQuestions(Guid quizId) =>
        _questions.TryGetValue(quizId, out var questions) ? questions.ToArray() : [];

    public QuizSummary CreateQuiz(string title, int durationMinutes, int maxAttempts, bool requiresInvitation)
    {
        ValidateQuiz(title, durationMinutes, maxAttempts);
        var id = Guid.NewGuid();
        var questions = new List<QuizQuestion>();

        _questions.Add(id, questions);
        var summary = new QuizSummary(id, title.Trim(), durationMinutes, questions.Count, maxAttempts, requiresInvitation);
        _quizSummaries.Add(id, summary);
        SaveState();
        return summary;
    }

    public void UpdateQuiz(Guid quizId, string title, int durationMinutes, int maxAttempts, bool requiresInvitation)
    {
        ValidateQuiz(title, durationMinutes, maxAttempts);
        var current = _quizSummaries[quizId];
        _quizSummaries[quizId] = current with
        {
            Title = title.Trim(),
            DurationMinutes = durationMinutes,
            MaxAttempts = maxAttempts,
            RequiresInvitation = requiresInvitation
        };
        SaveState();
    }

    public void ImportQuestions(Guid quizId, Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.FirstOrDefault(item =>
            item.Name.Equals("Questions", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("The workbook must contain a 'Questions' worksheet.");
        var questions = new List<QuizQuestion>();
        var correctOptions = new Dictionary<Guid, string>();
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var row = sheet.Row(rowNumber);
            var text = row.Cell(1).GetString().Trim();
            var options = Enumerable.Range(2, 4).Select(column => row.Cell(column).GetString().Trim()).ToArray();
            var correct = row.Cell(6).GetString().Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(text) || options.Any(string.IsNullOrWhiteSpace) || correct is not ("A" or "B" or "C" or "D"))
                throw new InvalidDataException($"Invalid question data in row {rowNumber}.");
            if (questions.Count == 200)
                throw new InvalidDataException("A test may contain no more than 200 questions.");

            var question = new QuizQuestion(Guid.NewGuid(), text, options[0], options[1], options[2], options[3]);
            questions.Add(question);
            correctOptions.Add(question.Id, correct);
        }
        if (questions.Count == 0)
            throw new InvalidDataException("The worksheet contains no questions.");

        foreach (var previous in _questions[quizId])
            _correctOptions.Remove(previous.Id);
        _questions[quizId] = questions;
        foreach (var (questionId, correct) in correctOptions)
            _correctOptions.Add(questionId, correct);
        _quizSummaries[quizId] = _quizSummaries[quizId] with { QuestionCount = questions.Count };
        if (GetRules(quizId).QuestionLimit > questions.Count) _rules[quizId] = GetRules(quizId) with { QuestionLimit = 0 };
        SaveState();
    }

    public InviteCreated CreateInvite(Guid quizId, int validForMinutes)
    {
        if (!_quizSummaries.ContainsKey(quizId)) throw new InvalidOperationException("Assessment not found.");
        if (validForMinutes is < 1 or > 1440) throw new InvalidOperationException("Choose a validity period from 1 to 1440 minutes.");
        if (_inactiveQuizzes.Contains(quizId))
            throw new InvalidOperationException("This test is inactive.");
        var quiz = _quizSummaries[quizId];
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(validForMinutes);
        var id = Guid.NewGuid();
        _invites.Add(token, new DemoInviteState(id, quizId, expiresAt, null));
        SaveState();
        return new InviteCreated(id, quizId, quiz.Title, token, expiresAt);
    }

    public RedeemedInvite RedeemInvite(string token, Guid studentId)
    {
        if (!_users.Any(u => u.Id == studentId && u.IsActive && u.Role == Roles.Student)) throw new InvalidOperationException("Choose an active student account.");
        if (!_invites.TryGetValue(token.Trim(), out var invite))
            throw new InvalidOperationException("This demo invitation is invalid.");
        if (invite.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("This demo invitation has expired.");
        if (invite.RedeemedBy is not null)
            throw new InvalidOperationException("This demo invitation has already been used.");
        if (_inactiveQuizzes.Contains(invite.QuizId))
            throw new InvalidOperationException("This test is inactive.");
        _invites[token.Trim()] = invite with { RedeemedBy = studentId };
        SaveState();
        return new RedeemedInvite(invite.QuizId, _quizSummaries[invite.QuizId].Title, invite.ExpiresAtUtc);
    }

    public bool CanStart(Guid quizId, Guid studentId) =>
        _users.Any(u => u.Id == studentId && u.IsActive && u.Role == Roles.Student) &&
        _questions.TryGetValue(quizId, out var readyQuestions) && readyQuestions.Count > 0 &&
        !_inactiveQuizzes.Contains(quizId) &&
        (!_quizSummaries[quizId].RequiresInvitation ||
         _invites.Values.Any(invite => invite.QuizId == quizId && invite.RedeemedBy == studentId)) &&
        !_attempts.Values.Any(attempt => attempt.UserId == studentId) &&
        _results.Count(result => result.QuizId == quizId && _resultOwners.GetValueOrDefault(result.AttemptId) == studentId) <
        _quizSummaries[quizId].MaxAttempts;

    public AttemptInProgress StartAttempt(Guid quizId, Guid studentId)
    {
        if (!CanStart(quizId, studentId))
            throw new InvalidOperationException("Scan a valid invitation first, or the maximum number of attempts has been reached.");

        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid();
        var quiz = _quizSummaries[quizId];
        var attempt = new AttemptInProgress(
            id,
            quiz.Title,
            now,
            now.AddMinutes(quiz.DurationMinutes),
            BuildVariant(quizId, out var answerKey));
        _attempts.Add(id, new DemoAttemptState(
            quizId,
            studentId,
            attempt,
            [],
            answerKey));
        SaveState();
        return attempt;
    }

    public AttemptInProgress? GetActiveAttempt(Guid studentId) =>
        _attempts.Values
            .Where(state => state.UserId == studentId)
            .Select(state => state.Attempt with
            {
                Questions = state.Attempt.Questions
                    .Select(question => question with { SelectedOption = state.Answers.GetValueOrDefault(question.Id) })
                    .ToArray()
            })
            .SingleOrDefault();

    public void SaveAnswerDraft(Guid attemptId, IReadOnlyDictionary<Guid, string?> selectedOptions)
    {
        if (!_attempts.TryGetValue(attemptId, out var state))
            throw new InvalidOperationException("This demo attempt is no longer active.");
        if (DateTimeOffset.UtcNow >= state.Attempt.EndsAtUtc) throw new InvalidOperationException("The assessment time has expired.");
        ValidateAnswers(state, selectedOptions);
        _attempts[attemptId] = state with { Answers = new Dictionary<Guid, string?>(selectedOptions) };
        SaveState();
    }

    public AttemptResult SubmitAttempt(AttemptInProgress attempt, IReadOnlyDictionary<Guid, string?> selectedOptions)
    {
        if (!_attempts.TryGetValue(attempt.AttemptId, out var state))
            throw new InvalidOperationException("This demo attempt has already been submitted.");
        if (DateTimeOffset.UtcNow >= state.Attempt.EndsAtUtc) selectedOptions = state.Answers;
        ValidateAnswers(state, selectedOptions);
        var review = state.Attempt.Questions.Select(question =>
        {
            var selected = selectedOptions.GetValueOrDefault(question.Id);
            return new QuestionReview(
                question.Id,
                question.Text,
                DisplayAnswer(question, selected),
                DisplayAnswer(question, state.CorrectOptions[question.Id])!,
                AnswersMatch(question.Kind, selected, state.CorrectOptions[question.Id]), question.Kind);
        }).ToArray();
        var result = new AttemptResult(
            attempt.AttemptId,
            state.QuizId,
            state.Attempt.QuizTitle,
            _users.Single(user => user.Id == state.UserId).Name,
            state.Attempt.StartedAtUtc,
            DateTimeOffset.UtcNow,
            review.Count(item => item.IsCorrect),
            review.Length,
            review);
        _attempts.Remove(attempt.AttemptId);
        _results.Add(result);
        _resultOwners.Add(attempt.AttemptId, state.UserId);
        SaveState();
        return result;
    }

    public AttemptResult? GetResult(Guid attemptId) => _results.SingleOrDefault(result => result.AttemptId == attemptId);

    public void DeactivateQuiz(Guid quizId)
    {
        _inactiveQuizzes.Add(quizId);
        SaveState();
    }

    public DemoUser? Authenticate(string email, string password)
    {
        if (!_credentials.TryGetValue(email.Trim(), out var credential))
            return null;

        var candidate = Rfc2898DeriveBytes.Pbkdf2(password, credential.Salt, 120_000, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(candidate, credential.PasswordHash))
            return null;
        return _users.Single(user => user.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public DemoUser RegisterStudent(string name, string email, string password)
    {
        AddUser(name, email, Roles.Student, password);
        return _users.Single(user => user.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public void AddUser(string name, string email, string role, string password)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException("Enter a name and email address.");
        if (email.Trim().Length > 320 || !System.Net.Mail.MailAddress.TryCreate(email.Trim(), out _))
            throw new InvalidOperationException("Enter a valid email address.");
        if (role is not (Roles.Student or Roles.Teacher or Roles.TestAdministrator or Roles.SystemAdministrator))
            throw new InvalidOperationException("Choose a valid account role.");
        if (!IsValidPassword(password))
            throw new InvalidOperationException("Use at least 12 characters with uppercase, lowercase, a number, and a symbol.");
        if (_users.Any(user => user.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("An account with this email already exists.");

        var normalizedEmail = email.Trim();
        _users.Add(new DemoUser(Guid.NewGuid(), name.Trim(), normalizedEmail, role, true));
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);
        _credentials.Add(normalizedEmail, new DemoCredential(salt, hash));
        SaveState();
    }

    private void AddSeedCredential(string email, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);
        _credentials.Add(email, new DemoCredential(salt, hash));
    }

    private void ClearState()
    {
        _questions.Clear();
        _correctOptions.Clear();
        _invites.Clear();
        _attempts.Clear();
        _results.Clear();
        _resultOwners.Clear();
        _inactiveQuizzes.Clear();
        _credentials.Clear();
        _users.Clear();
        _quizSummaries.Clear();
        _rules.Clear();
    }

    private void SaveState() => _store.Save(new DemoWorkspaceSnapshot(
        _users,
        _credentials,
        _questions,
        _correctOptions,
        _invites,
        _attempts,
        _results,
        _resultOwners,
        _inactiveQuizzes,
        _quizSummaries,
        _rules));

    private void Restore(DemoWorkspaceSnapshot snapshot)
    {
        if (snapshot.Users.Count == 0 || snapshot.QuizSummaries.Count == 0)
            throw new InvalidDataException("The saved demo workspace is incomplete. Use the reset option in Demo Settings.");

        ClearState();
        _users.AddRange(snapshot.Users);
        foreach (var item in snapshot.Credentials)
            _credentials.Add(item.Key, item.Value);
        foreach (var item in snapshot.Questions)
            _questions.Add(item.Key, item.Value);
        foreach (var item in snapshot.CorrectOptions)
            _correctOptions.Add(item.Key, item.Value);
        foreach (var item in snapshot.Invites)
            _invites.Add(item.Key, item.Value);
        foreach (var item in snapshot.Attempts)
            _attempts.Add(item.Key, item.Value);
        _results.AddRange(snapshot.Results);
        foreach (var item in snapshot.ResultOwners)
            _resultOwners.Add(item.Key, item.Value);
        _inactiveQuizzes.UnionWith(snapshot.InactiveQuizzes);
        foreach (var item in snapshot.QuizSummaries)
            _quizSummaries.Add(item.Key, item.Value);
        if (snapshot.Rules is not null)
            foreach (var item in snapshot.Rules) _rules.Add(item.Key, item.Value);
    }

    private static bool IsValidPassword(string password) =>
        Encoding.UTF8.GetByteCount(password) <= 72 &&
        password.Length >= 12 &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit) &&
        password.Any(character => !char.IsLetterOrDigit(character));

    private static void ValidateQuiz(string title, int durationMinutes, int maxAttempts)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
            throw new InvalidOperationException("Enter a test title up to 200 characters.");
        if (durationMinutes is < 1 or > 600)
            throw new InvalidOperationException("Test duration must be from 1 to 600 minutes.");
        if (maxAttempts is < 1 or > 100)
            throw new InvalidOperationException("Maximum attempts must be from 1 to 100.");
    }

    private void AddQuiz(Guid id, string title, int duration, int maxAttempts, bool requiresInvite, IReadOnlyList<DemoQuestionSeed> seed)
    {
        var questions = new List<QuizQuestion>(seed.Count);
        foreach (var row in seed)
        {
            var question = new QuizQuestion(Guid.NewGuid(), row.Text, row.A, row.B, row.C, row.D);
            questions.Add(question);
            _correctOptions.Add(question.Id, row.Correct);
        }
        _questions.Add(id, questions);
        _quizSummaries.Add(id, new QuizSummary(id, title, duration, questions.Count, maxAttempts, requiresInvite));
    }

    private static string? GetOption(QuizQuestion question, string? option) => option switch
    {
        "A" => question.OptionA,
        "B" => question.OptionB,
        "C" => question.OptionC,
        "D" => question.OptionD,
        _ => null
    };

    private static string? GetOption(AttemptQuestion question, string? option) => option switch
    {
        "A" => question.OptionA,
        "B" => question.OptionB,
        "C" => question.OptionC,
        "D" => question.OptionD,
        _ => null
    };

    private sealed record DemoQuestionSeed(string Text, string A, string B, string C, string D, string Correct);
}
