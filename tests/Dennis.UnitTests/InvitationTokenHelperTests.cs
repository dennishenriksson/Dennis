using Dennis.Infrastructure.Services;

namespace Dennis.UnitTests;

public class InvitationTokenHelperTests
{
    [Fact]
    public void GenerateToken_ProducesUniqueUrlSafeTokens()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => InvitationTokenHelper.GenerateToken()).ToList();

        Assert.Equal(100, tokens.Distinct().Count());
        Assert.All(tokens, t =>
        {
            Assert.DoesNotContain('+', t);
            Assert.DoesNotContain('/', t);
            Assert.DoesNotContain('=', t);
            Assert.True(t.Length >= 32);
        });
    }

    [Fact]
    public void HashToken_IsDeterministicAndDiffersPerToken()
    {
        var token = InvitationTokenHelper.GenerateToken();
        var other = InvitationTokenHelper.GenerateToken();

        Assert.Equal(InvitationTokenHelper.HashToken(token), InvitationTokenHelper.HashToken(token));
        Assert.NotEqual(InvitationTokenHelper.HashToken(token), InvitationTokenHelper.HashToken(other));
        // Raw token must never equal its stored hash.
        Assert.NotEqual(token, InvitationTokenHelper.HashToken(token));
    }
}
