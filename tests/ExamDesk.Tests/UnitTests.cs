using System.Text;
using ClosedXML.Excel;
using ExamDesk.Core.Excel;
using ExamDesk.Core.Qr;
using ExamDesk.Core.Scoring;
using ExamDesk.Core.Security;

namespace ExamDesk.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Short#1a", false)]            // too short
    [InlineData("alllowercase#123", false)]    // no upper
    [InlineData("ALLUPPERCASE#123", false)]    // no lower
    [InlineData("NoDigitsHere#!!", false)]     // no digit
    [InlineData("NoSpecialChar123", false)]    // no special
    [InlineData("Valid#Password1", true)]
    [InlineData("Študents#2026ok", true)]
    public void Validates_all_rules(string password, bool valid) => Assert.Equal(valid, PasswordPolicy.IsValid(password));

    [Fact]
    public void Bcrypt_hash_is_salted_and_verifies()
    {
        var hasher = new PasswordHasher(4);
        var a = hasher.Hash("Valid#Password1");
        var b = hasher.Hash("Valid#Password1");
        Assert.NotEqual(a, b);
        Assert.StartsWith("$2", a);
        Assert.True(hasher.Verify("Valid#Password1", a));
        Assert.False(hasher.Verify("valid#Password1", a));
        Assert.False(hasher.Verify("x", "not-a-hash"));
    }
}

public class TotpTests
{
    [Fact]
    public void Matches_rfc6238_test_vector()
    {
        // RFC 6238 appendix B, SHA1, T=59s → 94287082 (8 digits) → last 6 digits 287082.
        var secret = Totp.Base32Encode(Encoding.ASCII.GetBytes("12345678901234567890"));
        Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", secret);
        Assert.Equal("287082", Totp.Compute(secret, 1));
    }

    [Fact]
    public void Rejects_replayed_and_wrong_codes()
    {
        var secret = Totp.GenerateSecret();
        var now = DateTimeOffset.UtcNow;
        var code = Totp.Compute(secret, Totp.CurrentStep(now));
        var step = Totp.Verify(secret, code, now, 0);
        Assert.NotNull(step);
        Assert.Null(Totp.Verify(secret, code, now, step!.Value)); // replay
        Assert.Null(Totp.Verify(secret, "000000" == code ? "111111" : "000000", now, 0));
    }

    [Fact]
    public void Base32_round_trip()
    {
        var bytes = new byte[] { 0, 1, 2, 250, 251, 252, 253, 254, 255, 77 };
        Assert.Equal(bytes, Totp.Base32Decode(Totp.Base32Encode(bytes)));
    }
}

public class ScoringTests
{
    private static AttemptSnapshot Snapshot() => new()
    {
        Questions =
        {
            new SnapshotQuestion { QuestionId = 1, Options = { new() { Id = 10, IsCorrect = true }, new() { Id = 11 } } },
            new SnapshotQuestion { QuestionId = 2, Options = { new() { Id = 20, IsCorrect = true }, new() { Id = 21, IsCorrect = true }, new() { Id = 22 } } },
            new SnapshotQuestion { QuestionId = 3, Options = { new() { Id = 30 }, new() { Id = 31, IsCorrect = true } } },
            new SnapshotQuestion { QuestionId = 4, Options = { new() { Id = 40 }, new() { Id = 41, IsCorrect = true } } },
        }
    };

    [Fact]
    public void Multiple_choice_requires_exact_set()
    {
        var q = Snapshot().Questions[1];
        Assert.True(q.IsMultiple);
        Assert.True(ScoreCalculator.IsCorrect(q, new[] { 21, 20 }));
        Assert.False(ScoreCalculator.IsCorrect(q, new[] { 20 }));          // partial
        Assert.False(ScoreCalculator.IsCorrect(q, new[] { 20, 21, 22 }));  // extra
        Assert.False(ScoreCalculator.IsCorrect(q, Array.Empty<int>()));
    }

    [Fact]
    public void Calculates_counts_percent_and_pass()
    {
        var answers = new Dictionary<int, int[]> { [1] = new[] { 10 }, [2] = new[] { 20 }, [3] = new[] { 31 } };
        var r = ScoreCalculator.Calculate(Snapshot(), answers, 50);
        Assert.Equal(2, r.Correct);
        Assert.Equal(2, r.Incorrect);
        Assert.Equal(1, r.Unanswered);
        Assert.Equal(4, r.Total);
        Assert.Equal(50, r.Percent);
        Assert.True(r.Passed);
        Assert.False(ScoreCalculator.Calculate(Snapshot(), answers, 75).Passed);
        Assert.Null(ScoreCalculator.Calculate(Snapshot(), answers, null).Passed);
    }

    [Fact]
    public void Example_from_specification_10_of_20_is_50_percent()
    {
        var snap = new AttemptSnapshot();
        var answers = new Dictionary<int, int[]>();
        for (var i = 1; i <= 20; i++)
        {
            snap.Questions.Add(new SnapshotQuestion { QuestionId = i, Options = { new() { Id = i * 10, IsCorrect = true }, new() { Id = i * 10 + 1 } } });
            answers[i] = new[] { i <= 10 ? i * 10 : i * 10 + 1 };
        }
        var r = ScoreCalculator.Calculate(snap, answers, null);
        Assert.Equal((10, 10, 20, 50.0), (r.Correct, r.Incorrect, r.Total, r.Percent));
    }
}

public class ExcelImportTests
{
    [Fact]
    public void Template_round_trips_through_importer()
    {
        var bytes = QuestionTemplateWriter.Create();
        var result = new QuestionExcelImporter().Parse(new MemoryStream(bytes));
        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => $"{e.Row}:{e.MessageKey}")));
        Assert.Equal(3, result.Questions.Count);
        var q2 = result.Questions[1];
        Assert.Equal("Q002", q2.ExternalId);
        Assert.Equal(new[] { true, false, true, false }, q2.Options.Select(o => o.IsCorrect));
        Assert.Equal("Networks", result.Questions[2].Category);
        Assert.Null(result.Questions[2].Explanation);
    }

    [Fact]
    public void Accepts_latvian_headers_numbers_and_option_text()
    {
        var bytes = Workbook(
            new[] { "Nr", "Jautājums", "Kategorija", "Atbilde A", "Atbilde B", "Atbilde C", "Pareizās atbildes", "Paskaidrojums" },
            new object[] { "J1", "2+2?", "Matemātika", "3", "4", "5", "2", "Elementāri" },
            new object[] { "J2", "Galvaspilsēta?", "", "Rīga", "Tallina", "", "Rīga", "" },
            new object[] { "J3", "Pāra skaitļi?", "", "2", "3", "4", "1;3", "" });
        var r = new QuestionExcelImporter().Parse(new MemoryStream(bytes));
        Assert.True(r.IsValid, string.Join("; ", r.Errors.Select(e => $"{e.Row}:{e.MessageKey}:{e.Value}")));
        Assert.True(r.Questions[0].Options[1].IsCorrect);
        Assert.True(r.Questions[1].Options[0].IsCorrect);
        Assert.Equal(2, r.Questions[1].Options.Count);
        Assert.Equal(2, r.Questions[2].Options.Count(o => o.IsCorrect));
    }

    [Fact]
    public void Reports_invalid_rows()
    {
        var bytes = Workbook(
            new[] { "ID", "Question", "Option A", "Option B", "Option C", "Correct" },
            new object[] { "Q1", "", "a", "b", "", "A" },        // no text
            new object[] { "Q2", "Only one option", "a", "", "", "A" },
            new object[] { "Q3", "No correct", "a", "b", "", "" },
            new object[] { "Q4", "Bad token", "a", "b", "", "Z" },
            new object[] { "Q5", "Points at empty", "a", "b", "", "C" },
            new object[] { "Q5", "Duplicate id", "a", "b", "", "A" },
            new object[] { "", "", "", "", "", "" });              // blank row ignored
        var r = new QuestionExcelImporter().Parse(new MemoryStream(bytes));
        var keys = r.Errors.Select(e => (e.Row, e.MessageKey)).ToList();
        Assert.Contains((2, "Import.Error.NoText"), keys);
        Assert.Contains((3, "Import.Error.TooFewOptions"), keys);
        Assert.Contains((4, "Import.Error.NoCorrect"), keys);
        Assert.Contains((5, "Import.Error.BadCorrectToken"), keys);
        Assert.Contains((6, "Import.Error.CorrectNotAnOption"), keys);
        Assert.Contains((7, "Import.Error.DuplicateId"), keys);
        Assert.False(r.IsValid);
    }

    [Fact]
    public void Missing_columns_and_non_excel_files_are_rejected()
    {
        var r = new QuestionExcelImporter().Parse(new MemoryStream(Workbook(new[] { "Foo", "Bar" }, new object[] { "x", "y" })));
        Assert.Contains(r.Errors, e => e.MessageKey == "Import.Error.MissingColumn");
        var junk = new QuestionExcelImporter().Parse(new MemoryStream(Encoding.UTF8.GetBytes("not an excel file")));
        Assert.Equal("Import.Error.NotExcel", Assert.Single(junk.Errors).MessageKey);
    }

    [Fact]
    public void Csv_export_quotes_and_blocks_formula_injection()
    {
        var rows = new[] { new ExamDesk.Core.Contracts.ResultRowDto { StudentName = "=HYPERLINK(\"x\")", Username = "a,b", TestTitle = "T", Correct = 1, Total = 2, Percent = 50 } };
        var csv = Encoding.UTF8.GetString(ResultExporter.ToCsv(rows, ResultExporter.DefaultColumns(k => k)));
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", csv);
        Assert.Contains("\"a,b\"", csv);
        var xlsx = ResultExporter.ToXlsx(rows, ResultExporter.DefaultColumns(k => k));
        Assert.True(xlsx.Length > 1000);
    }

    [Fact]
    public void Csv_export_follows_regional_separators()
    {
        var rows = new[] { new ExamDesk.Core.Contracts.ResultRowDto { StudentName = "Jānis Bērziņš", Username = "a;b", TestTitle = "T", Correct = 1, Total = 2, Percent = 72.5 } };
        var lv = new System.Globalization.CultureInfo("lv-LV");
        lv.TextInfo.ListSeparator = ";";
        var csv = Encoding.UTF8.GetString(ResultExporter.ToCsv(rows, ResultExporter.DefaultColumns(k => k), lv));
        var line = csv.Split('\n')[1];
        Assert.Contains("Jānis Bērziņš;", line);
        Assert.Contains(";72,5", line);
        Assert.Contains("\"a;b\"", line);
    }

    internal static byte[] Workbook(string[] headers, params object[][] rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Questions");
        for (var c = 0; c < headers.Length; c++) ws.Cell(1, c + 1).Value = headers[c];
        for (var r = 0; r < rows.Length; r++)
        for (var c = 0; c < rows[r].Length; c++)
            ws.Cell(r + 2, c + 1).Value = rows[r][c]?.ToString() ?? "";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}

public class QrTests
{
    [Fact]
    public void Generates_png_and_extracts_code_without_personal_data()
    {
        var uri = QrCodeService.BuildJoinUri("ABCD2345");
        Assert.Equal("examdesk://join/ABCD2345", uri);
        var png = QrCodeService.GeneratePng(uri);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
        Assert.Equal("ABCD2345", QrCodeService.ExtractCode(uri));
        Assert.Equal("ABCD2345", QrCodeService.ExtractCode(" ABCD2345 "));
        Assert.Equal("ABCD2345", Tokens.NormalizeAccessCode("abcd-2345"));
    }
}
