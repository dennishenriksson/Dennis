using System.Collections.Concurrent;

namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// In-process, best-effort usage measurement (local estimates, distinct from provider billing).
/// Used to cap TTS characters per user per day.
/// </summary>
public class UsageTracker
{
    private readonly ConcurrentDictionary<string, int> _ttsCharacters = new();

    private static string Key(string userId) => $"{userId}:{DateTime.UtcNow:yyyyMMdd}";

    /// <summary>Attempts to reserve TTS characters for the user. Returns false when the cap is exceeded.</summary>
    public bool TryReserveTtsCharacters(string userId, int characters, int dailyLimit)
    {
        var key = Key(userId);
        while (true)
        {
            var current = _ttsCharacters.GetOrAdd(key, 0);
            if (current + characters > dailyLimit)
            {
                return false;
            }

            if (_ttsCharacters.TryUpdate(key, current + characters, current))
            {
                return true;
            }
        }
    }

    public int GetTtsCharactersToday(string userId) =>
        _ttsCharacters.TryGetValue(Key(userId), out var value) ? value : 0;
}
