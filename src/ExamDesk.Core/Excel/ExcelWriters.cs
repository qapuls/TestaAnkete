using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using ExamDesk.Core.Contracts;

namespace ExamDesk.Core.Excel;

public static class QuestionTemplateWriter
{
    /// <summary>Creates an import template with sample rows. When questions are given they are exported instead (round-trip editing).</summary>
    public static byte[] Create(IReadOnlyList<QuestionDto>? questions = null, int optionColumns = 6)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Questions");
        var maxOptions = Math.Max(optionColumns, questions?.Select(q => q.Options.Count).DefaultIfEmpty(0).Max() ?? 0);
        maxOptions = Math.Min(maxOptions, QuestionExcelImporter.MaxOptions);

        var headers = new List<string> { "ID", "Question", "Category" };
        headers.AddRange(Enumerable.Range(0, maxOptions).Select(i => $"Option {(char)('A' + i)}"));
        headers.Add("Correct");
        headers.Add("Explanation");
        for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = headers[c];

        var rows = questions?.Select(q => (q.ExternalId, q.Text, q.Category, q.Options.Select(o => o.Text).ToList(),
                       string.Join(",", q.Options.Select((o, i) => (o, i)).Where(x => x.o.IsCorrect).Select(x => (char)('A' + x.i))),
                       q.Explanation)).ToList()
                   ?? new()
                   {
                       ("Q001", "Which unit is used to measure the frequency of a processor?", "Hardware",
                           new List<string> { "Hertz (Hz)", "Byte (B)", "Volt (V)", "Watt (W)" }, "A", "Clock frequency is measured in hertz, usually GHz."),
                       ("Q002", "Which of the following are input devices?", "Hardware",
                           new List<string> { "Keyboard", "Monitor", "Mouse", "Printer" }, "A,C", "Keyboard and mouse send data into the computer."),
                       ("Q003", "What does HTTPS add compared to HTTP?", "Networks",
                           new List<string> { "Compression", "Encryption with TLS", "Faster DNS" }, "B", null)
                   };

        var r = 2;
        foreach (var (id, text, cat, opts, correct, expl) in rows)
        {
            ws.Cell(r, 1).Value = id;
            ws.Cell(r, 2).Value = text;
            ws.Cell(r, 3).Value = cat ?? "";
            for (var i = 0; i < opts.Count && i < maxOptions; i++) ws.Cell(r, 4 + i).Value = opts[i];
            ws.Cell(r, 4 + maxOptions).Value = correct;
            ws.Cell(r, 5 + maxOptions).Value = expl ?? "";
            r++;
        }

        var header = ws.Range(1, 1, 1, headers.Count);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
        ws.SheetView.FreezeRows(1);
        ws.Column(2).Width = 60;
        ws.Columns(4, 3 + maxOptions).Width = 24;
        ws.Column(5 + maxOptions).Width = 50;
        ws.Column(2).Style.Alignment.WrapText = true;

        var help = wb.AddWorksheet("Instructions");
        var lines = new[]
        {
            "ExamDesk — question import template",
            "",
            "ID: unique question identifier. Re-importing a row with the same ID updates that question (Merge mode).",
            "Question: question text (required).",
            "Category: optional topic used for grouping.",
            "Option A … Option J: answer variants, at least two are required.",
            "Correct: letter(s) or number(s) of the correct option(s), e.g. A or A,C or 1;3. Several letters = multiple-choice question.",
            "Explanation: optional text shown to students when reviewing mistakes.",
            "",
            "Column names in Latvian (Jautājums, Kategorija, Pareizā atbilde, Paskaidrojums) and Russian (Вопрос, Категория, Правильный ответ, Пояснение) are also accepted."
        };
        for (var i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
        help.Cell(1, 1).Style.Font.Bold = true;
        help.Cell(1, 1).Style.Font.FontSize = 14;
        help.Column(1).Width = 120;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}

public sealed record ExportColumn(string Header, Func<ResultRowDto, object?> Value);

public static class ResultExporter
{
    public static IReadOnlyList<ExportColumn> DefaultColumns(Func<string, string> t) => new List<ExportColumn>
    {
        new(t("Results.Col.Student"), r => r.StudentName),
        new(t("Results.Col.Username"), r => r.Username),
        new(t("Results.Col.StudentNumber"), r => r.StudentNumber),
        new(t("Results.Col.Test"), r => r.TestTitle),
        new(t("Results.Col.Started"), r => r.StartedAt.ToLocalTime()),
        new(t("Results.Col.Finished"), r => r.FinishedAt?.ToLocalTime()),
        new(t("Results.Col.Duration"), r => r.Duration.ToString(@"hh\:mm\:ss")),
        new(t("Results.Col.Correct"), r => r.Correct),
        new(t("Results.Col.Total"), r => r.Total),
        new(t("Results.Col.Percent"), r => r.Percent),
        new(t("Results.Col.Status"), r => r.Passed is null ? "" : r.Passed.Value ? t("Result.Passed") : t("Result.Failed"))
    };

    public static byte[] ToXlsx(IEnumerable<ResultRowDto> rows, IReadOnlyList<ExportColumn> columns, string sheetName = "Results")
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(sheetName.Length > 31 ? sheetName[..31] : sheetName);
        for (var c = 0; c < columns.Count; c++) ws.Cell(1, c + 1).Value = columns[c].Header;
        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Count; c++)
            {
                var cell = ws.Cell(r, c + 1);
                switch (columns[c].Value(row))
                {
                    case null: break;
                    case DateTime d: cell.Value = d; cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm"; break;
                    case int i: cell.Value = i; break;
                    case double dbl: cell.Value = dbl; break;
                    case var v: cell.Value = v.ToString(); break;
                }
            }
            r++;
        }
        var header = ws.Range(1, 1, 1, columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
        if (r > 2) ws.Range(1, 1, r - 1, columns.Count).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents(1, Math.Min(r, 200));
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>UTF-8 (with BOM so Excel detects the encoding), RFC 4180 quoting.</summary>
    public static byte[] ToCsv(IEnumerable<ResultRowDto> rows, IReadOnlyList<ExportColumn> columns, char separator = ',') =>
        ToCsv(rows, columns, separator, CultureInfo.InvariantCulture);

    /// <summary>
    /// CSV that opens correctly in Excel for the given regional settings: Latvian / Russian Windows use ";" as list
    /// separator and a decimal comma, so a comma-separated file would land in a single column.
    /// </summary>
    public static byte[] ToCsv(IEnumerable<ResultRowDto> rows, IReadOnlyList<ExportColumn> columns, CultureInfo regional)
    {
        var list = regional.TextInfo.ListSeparator;
        var separator = list.Length == 1 ? list[0] : ',';
        // A decimal comma is only safe when the separator is not a comma.
        var numbers = separator == ',' || regional.NumberFormat.NumberDecimalSeparator == "." ? CultureInfo.InvariantCulture : regional;
        return ToCsv(rows, columns, separator, numbers);
    }

    private static byte[] ToCsv(IEnumerable<ResultRowDto> rows, IReadOnlyList<ExportColumn> columns, char separator, CultureInfo numbers)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(separator, columns.Select(c => Quote(c.Header, separator))));
        foreach (var row in rows)
            sb.AppendLine(string.Join(separator, columns.Select(c => Quote(Format(c.Value(row), numbers), separator))));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Format(object? v, CultureInfo numbers) => v switch
    {
        null => "",
        DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        double dbl => dbl.ToString("0.#", numbers),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? ""
    };

    private static string Quote(string s, char sep)
    {
        // Neutralize spreadsheet formula injection (=, +, -, @ at start).
        if (s.Length > 0 && "=+-@".Contains(s[0]) && !double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out _)) s = "'" + s;
        return s.IndexOfAny(new[] { sep, '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
