using Dennis.Modules.FamilyAI.Services;

namespace Dennis.UnitTests;

public class UsageTrackerTests
{
    [Fact]
    public void TryReserve_EnforcesDailyLimit()
    {
        var tracker = new UsageTracker();

        Assert.True(tracker.TryReserveTtsCharacters("user1", 600, dailyLimit: 1000));
        Assert.True(tracker.TryReserveTtsCharacters("user1", 400, dailyLimit: 1000));
        Assert.False(tracker.TryReserveTtsCharacters("user1", 1, dailyLimit: 1000));
        Assert.Equal(1000, tracker.GetTtsCharactersToday("user1"));
    }

    [Fact]
    public void TryReserve_IsPerUser()
    {
        var tracker = new UsageTracker();

        Assert.True(tracker.TryReserveTtsCharacters("user1", 1000, dailyLimit: 1000));
        Assert.True(tracker.TryReserveTtsCharacters("user2", 1000, dailyLimit: 1000));
    }
}
