using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;

namespace ExamDesk.Core.Excel;

/// <summary>
/// Excel lists of people for bulk account creation: template, reading the filled list and the credentials sheet
/// with temporary passwords that the administrator hands out (and then deletes).
/// </summary>
public static class UserListExcel
{
    public const int MaxRows = 2000;

    public static readonly string[] Headers = { "Full name", "Username", "Role", "E-mail", "Student ID" };

    public static byte[] CreateTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Users");
        for (var c = 0; c < Headers.Length; c++) ws.Cell(1, c + 1).Value = Headers[c];
        object[][] sample =
        {
            new object[] { "Jānis Bērziņš", "", "Student", "janis@example.lv", "IT-24-001" },
            new object[] { "Anna Kalniņa", "", "Student", "", "IT-24-002" },
            new object[] { "Pēteris Ozols", "p.ozols", "Teacher", "peteris@example.lv", "" }
        };
        for (var r = 0; r < sample.Length; r++)
            for (var c = 0; c < sample[r].Length; c++) ws.Cell(r + 2, c + 1).Value = sample[r][c]?.ToString();
        var note = wb.AddWorksheet("Help");
        note.Cell(1, 1).Value = "Role: Student / Teacher / Test administrator / System administrator (also skolēns, skolotājs, ученик, учитель).";
        note.Cell(2, 1).Value = "Username can be left empty: it is created from the name (janis.berzins).";
        note.Cell(3, 1).Value = "Every new user gets a temporary password and must change it at the first sign-in.";
        Style(ws, Headers.Length);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Reads the list. Rows with problems are returned in <paramref name="errors"/> with the row number and a localization key.</summary>
    public static List<UserImportRow> Parse(Stream stream, out List<(int Row, string Key)> errors)
    {
        errors = new();
        var rows = new List<UserImportRow>();
        XLWorkbook wb;
        try { wb = new XLWorkbook(stream); }
        catch { errors.Add((0, "Import.Error.NotExcel")); return rows; }
        using (wb)
        {
            var ws = wb.Worksheets.First();
            var last = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= last; r++)
            {
                string Cell(int c) => ws.Cell(r, c).GetFormattedString().Trim();
                var name = Cell(1);
                if (name.Length == 0 && Cell(2).Length == 0 && Cell(3).Length == 0) continue; // empty row
                if (rows.Count >= MaxRows) { errors.Add((r, "Users.Import.TooMany")); break; }
                if (name.Length == 0) { errors.Add((r, "Users.Import.NoName")); continue; }
                var role = ParseRole(Cell(3));
                if (role is null) { errors.Add((r, "Users.Import.BadRole")); continue; }
                rows.Add(new UserImportRow
                {
                    RowNumber = r, FullName = name, Username = NullIfEmpty(Cell(2)), Role = role.Value,
                    Email = NullIfEmpty(Cell(4)), StudentNumber = NullIfEmpty(Cell(5))
                });
            }
        }
        return rows;
    }

    /// <summary>Accepts English, Latvian and Russian role names; empty = student.</summary>
    public static UserRole? ParseRole(string text)
    {
        var t = text.Trim().ToLowerInvariant();
        if (t.Length == 0) return UserRole.Student;
        if (t.Contains("sist") || t.Contains("system") || t.Contains("систем") || t == "admin") return UserRole.SystemAdministrator;
        if (t.Contains("test") || t.Contains("тест")) return UserRole.TestAdministrator;
        if (t.Contains("teach") || t.Contains("skolot") || t.Contains("pasnied") || t.Contains("учит") || t.Contains("преп") || t.Contains("supervis")) return UserRole.Teacher;
        if (t.Contains("stud") || t.Contains("skolēn") || t.Contains("skolen") || t.Contains("учен") || t.Contains("студ")) return UserRole.Student;
        return null;
    }

    /// <summary>"Jānis Bērziņš" -> "janis.berzins" (Latvian and Russian letters transliterated).</summary>
    public static string UsernameFromName(string fullName)
    {
        var map = new Dictionary<char, string>
        {
            ['ā'] = "a", ['č'] = "c", ['ē'] = "e", ['ģ'] = "g", ['ī'] = "i", ['ķ'] = "k", ['ļ'] = "l", ['ņ'] = "n", ['š'] = "s", ['ū'] = "u", ['ž'] = "z", ['ō'] = "o",
            ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e", ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "j",
            ['к'] = "k", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u", ['ф'] = "f",
            ['х'] = "h", ['ц'] = "c", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sch", ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "ju", ['я'] = "ja"
        };
        var parts = fullName.ToLowerInvariant().Split(new[] { ' ', '\t', '-' }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        foreach (var part in parts)
        {
            if (sb.Length > 0) sb.Append('.');
            foreach (var ch in part)
            {
                if (map.TryGetValue(ch, out var s)) sb.Append(s);
                else if (ch is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(ch);
            }
        }
        var result = sb.ToString().Trim('.');
        if (result.Length > 50) result = result[..50];
        return result.Length >= 3 ? result : "user" + result;
    }

    /// <summary>Sheet for handing out the new accounts. It contains passwords: store it safely and delete it afterwards.</summary>
    public static byte[] CreateCredentials(IEnumerable<UserImportResultDto> results, Func<string, string> t)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Accounts");
        string[] headers = { t("Users.Col.Name"), t("Users.Col.Username"), t("Users.Col.Role"), t("Users.Import.TempPassword"), t("Users.Import.Status") };
        for (var c = 0; c < headers.Length; c++) ws.Cell(1, c + 1).Value = headers[c];
        var r = 2;
        foreach (var x in results)
        {
            ws.Cell(r, 1).Value = x.FullName;
            ws.Cell(r, 2).Value = x.Username;
            ws.Cell(r, 3).Value = t($"Enum.UserRole.{x.Role}");
            ws.Cell(r, 4).Value = x.TemporaryPassword ?? "";
            ws.Cell(r, 4).Style.Font.FontName = "Consolas";
            ws.Cell(r, 5).Value = x.Error is null ? t("Users.Import.Created") : t(x.Error);
            r++;
        }
        Style(ws, headers.Length);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Style(IXLWorksheet ws, int columns)
    {
        var header = ws.Range(1, 1, 1, columns);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#DBEAFE");
        ws.SheetView.FreezeRows(1);
        ws.Columns(1, columns).AdjustToContents(1, 200);
    }

    private static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;
}
