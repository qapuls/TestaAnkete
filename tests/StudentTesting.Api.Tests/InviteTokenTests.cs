using StudentTesting.Api.Security;

namespace StudentTesting.Api.Tests;

public sealed class InviteTokenTests
{
    [Fact]
    public void CreateReturnsHighEntropyUrlSafeToken()
    {
        var token = InviteToken.Create();

        Assert.Equal(43, token.Length);
        Assert.All(token, character =>
            Assert.True(char.IsAsciiLetterOrDigit(character) || character is '-' or '_'));
    }

    [Fact]
    public void CreateReturnsUniqueTokens()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => InviteToken.Create()).ToArray();

        Assert.Equal(tokens.Length, tokens.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void HashIsStableAndDoesNotContainOriginalToken()
    {
        const string token = "sample-invitation-token";

        var firstHash = InviteToken.Hash(token);
        var secondHash = InviteToken.Hash(token);

        Assert.Equal(firstHash, secondHash);
        Assert.Equal(64, firstHash.Length);
        Assert.DoesNotContain(token, firstHash, StringComparison.Ordinal);
    }
}
