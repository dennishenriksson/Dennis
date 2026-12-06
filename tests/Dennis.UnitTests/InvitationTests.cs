using Dennis.Core.Entities;

namespace Dennis.UnitTests;

public class InvitationTests
{
    [Fact]
    public void IsExpired_RespectsExpiryTimestamp()
    {
        var invitation = new Invitation
        {
            Email = "a@b.se",
            DisplayName = "Test",
            TokenHash = "hash",
            ExpiresAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
        };

        Assert.False(invitation.IsExpired(new DateTime(2026, 1, 1, 11, 59, 59, DateTimeKind.Utc)));
        Assert.True(invitation.IsExpired(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void IsConsumed_TracksConsumption()
    {
        var invitation = new Invitation
        {
            Email = "a@b.se",
            DisplayName = "Test",
            TokenHash = "hash",
        };

        Assert.False(invitation.IsConsumed);
        invitation.ConsumedAtUtc = DateTime.UtcNow;
        Assert.True(invitation.IsConsumed);
    }
}
