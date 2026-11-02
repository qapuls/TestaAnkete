namespace StudentTesting.Client.Services;

public sealed partial class DemoWorkspace
{
    private readonly Dictionary<Guid, AssessmentRules> _rules = [];
    private void EnsureStudioExamples()
    {
        var id = Guid.Parse("bc47665c-7fa5-499e-9420-35d465733e11");
        if (_quizSummaries.ContainsKey(id)) return;
        AddQuiz(id,"Critical thinking · mixed-format practice",25,5,false,
        [
            new("Which source gives the strongest support for a scientific claim?","A peer-reviewed study","An anonymous comment","A sponsored banner","A personal guess","A"),
            new("Select the two actions that help evaluate a source.","Check the author’s expertise","Trust the headline alone","Look for supporting evidence","Ignore the publication date","A"),
            new("A correlation always proves that one event caused the other.","True","False","","","B"),
            new("What is the common abbreviation for a digital object identifier?","","","","","DOI")
        ]);
        _questions[id][1] = _questions[id][1] with { Kind="MultipleChoice" };
        _correctOptions[_questions[id][1].Id]="A,C";
        _questions[id][2] = _questions[id][2] with { Kind="TrueFalse" };
        _questions[id][3] = _questions[id][3] with { Kind="ShortAnswer" };
        _rules[id]=new("This practice assessment includes four question types. For multiple-answer questions, select every correct option. For short answers, enter the requested term.",true,true,0);
        SaveState();
    }
    public AssessmentRules GetRules(Guid quizId) => _rules.GetValueOrDefault(quizId) ?? new();
    public IReadOnlyList<AuthoredQuestion> GetAuthoredQuestions(Guid quizId) =>
        GetQuestions(quizId).Select(q => new AuthoredQuestion(q, _correctOptions[q.Id])).ToArray();

    public void SaveRules(Guid quizId, AssessmentRules rules)
    {
        if (!_quizSummaries.ContainsKey(quizId)) throw new InvalidOperationException("Assessment not found.");
        if (rules.QuestionLimit < 0 || rules.QuestionLimit > _questions[quizId].Count)
            throw new InvalidOperationException("The question sample must be between 0 (all questions) and the size of the question bank.");
        if (rules.Instructions.Length > 4000) throw new InvalidOperationException("Instructions must be under 4,000 characters.");
        _rules[quizId] = rules;
        SaveState();
    }

    public void SaveQuestion(Guid quizId, QuizQuestion question, string correct)
    {
        if (!_questions.TryGetValue(quizId, out var questions)) throw new InvalidOperationException("Assessment not found.");
        if (string.IsNullOrWhiteSpace(question.Text) || question.Text.Length > 4000) throw new InvalidOperationException("Enter a question of 1–4,000 characters.");
        if (question.Kind is not ("SingleChoice" or "MultipleChoice" or "TrueFalse" or "ShortAnswer")) throw new InvalidOperationException("Choose a supported question type.");
        if (question.Kind=="TrueFalse") question=question with { OptionA="True",OptionB="False",OptionC="",OptionD="" };
        if (question.Kind == "ShortAnswer") {
            correct = correct.Trim();
            if (correct.Length == 0 || correct.Length > 500) throw new InvalidOperationException("Enter an accepted answer of 1–500 characters.");
        } else {
            correct = NormalizeChoices(correct);
            var allowed = question.Kind == "TrueFalse" ? "AB" : "ABCD";
            if (correct.Length == 0 || correct.Split(',').Any(token => token.Length != 1 || !allowed.Contains(token[0])) || (question.Kind != "MultipleChoice" && correct.Length != 1))
                throw new InvalidOperationException("Select the correct answer(s).");
            if (string.IsNullOrWhiteSpace(question.OptionA) || string.IsNullOrWhiteSpace(question.OptionB) ||
                (question.Kind != "TrueFalse" && (string.IsNullOrWhiteSpace(question.OptionC) || string.IsNullOrWhiteSpace(question.OptionD))))
                throw new InvalidOperationException("Fill in every answer option.");
        }
        var index = questions.FindIndex(q => q.Id == question.Id);
        if (index < 0) {
            if (questions.Count >= 200) throw new InvalidOperationException("An assessment can contain up to 200 questions.");
            questions.Add(question);
        } else questions[index] = question;
        _correctOptions[question.Id] = correct;
        _quizSummaries[quizId] = _quizSummaries[quizId] with { QuestionCount = questions.Count };
        SaveState();
    }

    public void DeleteQuestion(Guid quizId, Guid questionId)
    {
        _questions[quizId].RemoveAll(q => q.Id == questionId);
        _correctOptions.Remove(questionId);
        _quizSummaries[quizId] = _quizSummaries[quizId] with { QuestionCount = _questions[quizId].Count };
        if (GetRules(quizId).QuestionLimit > _questions[quizId].Count) _rules[quizId] = GetRules(quizId) with { QuestionLimit = 0 };
        SaveState();
    }

    public void MoveQuestion(Guid quizId, Guid questionId, int direction)
    {
        var questions = _questions[quizId];
        var index = questions.FindIndex(q => q.Id == questionId);
        var destination = index + direction;
        if (index < 0 || destination < 0 || destination >= questions.Count) return;
        (questions[index], questions[destination]) = (questions[destination], questions[index]);
        SaveState();
    }

    public QuizSummary DuplicateQuiz(Guid quizId)
    {
        var source = _quizSummaries[quizId];
        var copy = CreateQuiz(source.Title[..Math.Min(source.Title.Length,193)] + " (copy)", source.DurationMinutes, source.MaxAttempts, source.RequiresInvitation);
        foreach (var q in GetAuthoredQuestions(quizId)) SaveQuestion(copy.Id, q.Question with { Id = Guid.NewGuid() }, q.CorrectAnswer);
        _rules[copy.Id] = GetRules(quizId);
        SaveState(); return _quizSummaries[copy.Id];
    }

    private IReadOnlyList<AttemptQuestion> BuildVariant(Guid quizId, out Dictionary<Guid, string> key)
    {
        var rules = GetRules(quizId);
        IEnumerable<QuizQuestion> source = _questions[quizId];
        if (rules.ShuffleQuestions || rules.QuestionLimit > 0) source = source.OrderBy(_ => System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue));
        if (rules.QuestionLimit > 0) source = source.Take(rules.QuestionLimit);
        key = [];
        var result = new List<AttemptQuestion>();
        foreach (var q in source) {
            var correct = _correctOptions[q.Id];
            var options = new[] { q.OptionA, q.OptionB, q.OptionC, q.OptionD };
            if (rules.ShuffleAnswers && q.Kind is "SingleChoice" or "MultipleChoice") {
                var order = Enumerable.Range(0,4).OrderBy(_ => System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray();
                correct = string.Join(",", Enumerable.Range(0,4).Where(i => correct.Split(',').Contains(((char)('A' + order[i])).ToString())).Select(i => ((char)('A' + i)).ToString()));
                options = order.Select(i => options[i]).ToArray();
            }
            key[q.Id] = correct;
            result.Add(new(q.Id, q.Text, options[0], options[1], options[2], options[3], null, q.Kind));
        }
        return result;
    }

    private static string NormalizeChoices(string value) => string.Join(",", value.ToUpperInvariant().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct().Order());
    private static void ValidateAnswers(DemoAttemptState state, IReadOnlyDictionary<Guid,string?> answers)
    {
        foreach(var (id,value) in answers) {
            var question=state.Attempt.Questions.FirstOrDefault(q=>q.Id==id);
            if(question is null) throw new InvalidOperationException("The answer does not belong to this attempt.");
            if(string.IsNullOrWhiteSpace(value)) continue;
            if(question.Kind=="ShortAnswer") {
                if(value.Length>500) throw new InvalidOperationException("A short answer cannot exceed 500 characters.");
                continue;
            }
            var allowed=question.Kind=="TrueFalse" ? "AB" : "ABCD";
            var choices=value.Split(',');
            if((question.Kind!="MultipleChoice" && choices.Length!=1) || choices.Any(c=>c.Length!=1 || !allowed.Contains(c[0])) || choices.Distinct().Count()!=choices.Length)
                throw new InvalidOperationException("Select a valid answer option.");
        }
    }
    private static bool AnswersMatch(string kind, string? selected, string correct) =>
        selected is not null && (kind == "ShortAnswer" ? selected.Trim().Equals(correct.Trim(), StringComparison.OrdinalIgnoreCase) : NormalizeChoices(selected) == NormalizeChoices(correct));
    private static string? DisplayAnswer(AttemptQuestion question, string? selected)
    {
        if (string.IsNullOrWhiteSpace(selected)) return null;
        if (question.Kind == "ShortAnswer") return selected;
        return string.Join("; ", selected.Split(',').Select(option => GetOption(question, option)).Where(option => option is not null));
    }
}
