using StudentTesting.Api.Security;

namespace StudentTesting.Api.Tests;

public sealed class PasswordPolicyTests
{
    [Theory]
    [InlineData("StudentPass123!")]
    [InlineData("A-longer-password9.")]
    public void AcceptsPasswordMeetingAllRequirements(string password)
    {
        Assert.True(PasswordPolicy.IsValid(password));
    }

    [Theory]
    [InlineData("Short1!")]
    [InlineData("alllowercase123!")]
    [InlineData("ALLUPPERCASE123!")]
    [InlineData("NoDigitsOrSymbol")]
    [InlineData("PasswordOnly123")]
    [InlineData("Password123!" + "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void RejectsPasswordMissingARequirement(string password)
    {
        Assert.False(PasswordPolicy.IsValid(password));
    }
}
