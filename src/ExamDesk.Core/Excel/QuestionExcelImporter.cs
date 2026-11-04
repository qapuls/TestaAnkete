using System.Text.RegularExpressions;
using ClosedXML.Excel;
using ExamDesk.Core.Contracts;

namespace ExamDesk.Core.Excel;

public sealed class ParsedOption
{
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public sealed class ParsedQuestion
{
    public int Row { get; set; }
    public string ExternalId { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public string? Explanation { get; set; }
    public List<ParsedOption> Options { get; set; } = new();
}

public sealed class ParseResult
{
    public List<ParsedQuestion> Questions { get; } = new();
    public List<ImportIssue> Errors { get; } = new();
    public List<ImportIssue> Warnings { get; } = new();
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Reads questions from an .xlsx workbook. The header row may use English, Latvian or Russian column names.
/// Columns: ID | Question | Category | Option A..J | Correct | Explanation.
/// "Correct" accepts letters (A, C), numbers (1;3) or the exact option text.
/// </summary>
public sealed class QuestionExcelImporter
{
    public const int MaxOptions = 10;
    public const int MaxTextLength = 4000;

    private static readonly string[] IdAliases = { "id", "question id", "questionid", "nr", "no", "#", "jautājuma id", "jautajuma id", "№", "id вопроса", "номер" };
    private static readonly string[] QuestionAliases = { "question", "question text", "text", "jautājums", "jautajums", "jautājuma teksts", "вопрос", "текст вопроса" };
    private static readonly string[] CategoryAliases = { "category", "kategorija", "категория", "topic", "tēma" };
    private static readonly string[] CorrectAliases = { "correct", "correct answer", "correct answers", "answer", "pareizā atbilde", "pareizās atbildes", "pareiza atbilde", "pareizas atbildes", "правильный ответ", "правильные ответы", "ответ" };
    private static readonly string[] ExplanationAliases = { "explanation", "paskaidrojums", "skaidrojums", "пояснение", "объяснение", "comment", "komentārs" };

    private static readonly Regex OptionHeader = new(
        @"^(option|answer|choice|variant|variants|atbilde|atbildes variants|вариант|ответ)\s*([a-j]|\d{1,2})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public ParseResult Parse(Stream xlsx)
    {
        var result = new ParseResult();
        XLWorkbook workbook;
        try { workbook = new XLWorkbook(xlsx); }
        catch (Exception)
        {
            result.Errors.Add(new ImportIssue { Row = 0, MessageKey = "Import.Error.NotExcel" });
            return result;
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault(w => Normalize(w.Name) is "questions" or "jautājumi" or "вопросы")
                        ?? workbook.Worksheets.FirstOrDefault();
            var used = sheet?.RangeUsed();
            if (sheet is null || used is null)
            {
                result.Errors.Add(new ImportIssue { Row = 0, MessageKey = "Import.Error.Empty" });
                return result;
            }

            var headerRow = used.FirstRow().RowNumber();
            var lastRow = used.LastRow().RowNumber();
            var lastCol = used.LastColumn().ColumnNumber();

            int? idCol = null, textCol = null, catCol = null, correctCol = null, explCol = null;
            var optionCols = new List<(int order, int col)>();
            for (var c = 1; c <= lastCol; c++)
            {
                var h = Normalize(sheet.Cell(headerRow, c).GetString());
                if (h.Length == 0) continue;
                if (IdAliases.Contains(h)) idCol ??= c;
                else if (QuestionAliases.Contains(h)) textCol ??= c;
                else if (CategoryAliases.Contains(h)) catCol ??= c;
                else if (CorrectAliases.Contains(h)) correctCol ??= c;
                else if (ExplanationAliases.Contains(h)) explCol ??= c;
                else
                {
                    var m = OptionHeader.Match(h);
                    if (m.Success) optionCols.Add((OptionOrder(m.Groups[2].Value), c));
                    else if (h.Length == 1 && h[0] is >= 'a' and <= 'j') optionCols.Add((h[0] - 'a', c));
                }
            }
            optionCols = optionCols.OrderBy(o => o.order).Take(MaxOptions).ToList();

            if (textCol is null) result.Errors.Add(new ImportIssue { Row = headerRow, Column = "Question", MessageKey = "Import.Error.MissingColumn" });
            if (correctCol is null) result.Errors.Add(new ImportIssue { Row = headerRow, Column = "Correct", MessageKey = "Import.Error.MissingColumn" });
            if (optionCols.Count < 2) result.Errors.Add(new ImportIssue { Row = headerRow, Column = "Option A, Option B", MessageKey = "Import.Error.MissingColumn" });
            if (!result.IsValid) return result;

            var seenIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var autoId = 1;
            for (var r = headerRow + 1; r <= lastRow; r++)
            {
                string Cell(int? col) => col is null ? "" : sheet.Cell(r, col.Value).GetFormattedString().Trim();

                var text = Cell(textCol);
                var options = optionCols.Select(o => Cell(o.col)).ToList();
                var correctRaw = Cell(correctCol);
                var id = Cell(idCol);

                if (text.Length == 0 && options.All(o => o.Length == 0) && correctRaw.Length == 0 && id.Length == 0)
                    continue; // blank row

                var q = new ParsedQuestion
                {
                    Row = r,
                    Text = text,
                    Category = NullIfEmpty(Cell(catCol)),
                    Explanation = NullIfEmpty(Cell(explCol))
                };
                var rowErrors = result.Errors.Count;

                if (text.Length == 0) result.Errors.Add(Issue(r, "Question", "Import.Error.NoText"));
                else if (text.Length > MaxTextLength) result.Errors.Add(Issue(r, "Question", "Import.Error.TooLong"));

                // Keep original option positions so letters in "Correct" map to the right column even when one is blank.
                var positions = new List<int>();
                for (var i = 0; i < options.Count; i++)
                {
                    if (options[i].Length == 0) continue;
                    if (options[i].Length > MaxTextLength) result.Errors.Add(Issue(r, $"Option {(char)('A' + i)}", "Import.Error.TooLong"));
                    q.Options.Add(new ParsedOption { Text = options[i] });
                    positions.Add(i);
                }
                if (q.Options.Count < 2) result.Errors.Add(Issue(r, "Options", "Import.Error.TooFewOptions"));

                if (correctRaw.Length == 0) result.Errors.Add(Issue(r, "Correct", "Import.Error.NoCorrect"));
                else
                {
                    var exact = q.Options.FindIndex(o => string.Equals(o.Text, correctRaw, StringComparison.OrdinalIgnoreCase));
                    if (exact >= 0) q.Options[exact].IsCorrect = true;
                    else
                    {
                        foreach (var token in correctRaw.Split(new[] { ',', ';', ' ', '/', '|', '+' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var pos = TokenToIndex(token);
                            var optIndex = pos is null ? -1 : positions.IndexOf(pos.Value);
                            if (pos is null) result.Errors.Add(Issue(r, "Correct", "Import.Error.BadCorrectToken", token));
                            else if (optIndex < 0) result.Errors.Add(Issue(r, "Correct", "Import.Error.CorrectNotAnOption", token));
                            else q.Options[optIndex].IsCorrect = true;
                        }
                        if (result.Errors.Count == rowErrors && !q.Options.Any(o => o.IsCorrect))
                            result.Errors.Add(Issue(r, "Correct", "Import.Error.NoCorrect"));
                    }
                }

                if (q.Options.GroupBy(o => o.Text, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                    result.Warnings.Add(Issue(r, "Options", "Import.Warning.DuplicateOption"));

                if (id.Length == 0)
                {
                    while (seenIds.ContainsKey($"Q{autoId:000}")) autoId++;
                    id = $"Q{autoId++:000}";
                    result.Warnings.Add(Issue(r, "ID", "Import.Warning.GeneratedId", id));
                }
                else if (id.Length > 64) result.Errors.Add(Issue(r, "ID", "Import.Error.TooLong", id));

                if (seenIds.TryGetValue(id, out var firstRow))
                    result.Errors.Add(Issue(r, "ID", "Import.Error.DuplicateId", $"{id} (row {firstRow})"));
                else seenIds[id] = r;

                q.ExternalId = id;
                result.Questions.Add(q);
            }

            if (result.Questions.Count == 0 && result.Errors.Count == 0)
                result.Errors.Add(new ImportIssue { Row = headerRow, MessageKey = "Import.Error.Empty" });
        }
        return result;
    }

    private static ImportIssue Issue(int row, string column, string key, string? value = null) =>
        new() { Row = row, Column = column, MessageKey = key, Value = value };

    private static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;

    private static string Normalize(string s) => Regex.Replace(s.Trim().TrimEnd(':', '*').ToLowerInvariant(), @"\s+", " ");

    private static int OptionOrder(string token) =>
        char.IsLetter(token[0]) ? char.ToLowerInvariant(token[0]) - 'a' : int.Parse(token) - 1;

    private static int? TokenToIndex(string token)
    {
        token = token.Trim().TrimEnd(')', '.').ToUpperInvariant();
        if (token.Length == 1 && token[0] is >= 'A' and <= 'J') return token[0] - 'A';
        if (int.TryParse(token, out var n) && n is >= 1 and <= MaxOptions) return n - 1;
        return null;
    }
}
