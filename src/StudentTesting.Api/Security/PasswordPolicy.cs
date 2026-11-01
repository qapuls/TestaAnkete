using System.Text;
using System.Text.RegularExpressions;

namespace StudentTesting.Api.Security;

public static partial class PasswordPolicy
{
    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{12,}$", RegexOptions.CultureInvariant)]
    private static partial Regex PasswordPattern();

    public static bool IsValid(string? password) =>
        !string.IsNullOrEmpty(password) &&
        Encoding.UTF8.GetByteCount(password) <= 72 &&
        PasswordPattern().IsMatch(password);
}
