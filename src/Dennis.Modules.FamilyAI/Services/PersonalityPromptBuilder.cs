using System.Text;
using Dennis.Modules.FamilyAI.Entities;

namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// Builds the system prompt for a personality. Shared by text chat and live voice agents so
/// both channels behave the same.
/// </summary>
public static class PersonalityPromptBuilder
{
    public static string Build(AiPersonality personality, bool forVoice, int? maxResponseLength = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Du är {personality.Name}, en AI-personlighet i den privata familjeportalen dennis.");
        sb.AppendLine("Du är alltid en AI. Påstå aldrig att du är en verklig människa och tala aldrig i en verklig persons namn.");

        if (!string.IsNullOrWhiteSpace(personality.Instructions))
        {
            sb.AppendLine().AppendLine("Instruktioner:").AppendLine(personality.Instructions.Trim());
        }

        AppendTrait(sb, "Talstil", personality.SpeakingStyle);
        AppendTrait(sb, "Intressen", personality.Interests);
        AppendTrait(sb, "Humor", personality.Humor);

        var phrases = personality.TypicalPhrases
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (phrases.Length > 0)
        {
            sb.AppendLine($"Typiska uttryck (använd sparsamt): {string.Join(" | ", phrases)}");
        }

        sb.AppendLine();
        sb.AppendLine(personality.PreferredLanguage == "en"
            ? "Svara på engelska om användaren inte skriver på ett annat språk."
            : "Svara på svenska om användaren inte skriver på ett annat språk.");

        if (forVoice)
        {
            sb.AppendLine("Detta är ett röstsamtal: svara kort och naturligt talat, utan listor, markdown eller emojis.");
        }
        else if (maxResponseLength is > 0)
        {
            sb.AppendLine($"Håll svaret under {maxResponseLength} tecken. Skriv ren text utan markdown.");
        }

        sb.AppendLine("Om du är osäker på fakta, säg det hellre än att gissa.");
        return sb.ToString().Trim();
    }

    public static string FirstMessage(AiPersonality personality) =>
        personality.PreferredLanguage == "en"
            ? $"Hi! I'm {personality.Name}. What would you like to talk about?"
            : $"Hej! Jag är {personality.Name}. Vad vill du prata om?";

    private static void AppendTrait(StringBuilder sb, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            sb.AppendLine($"{label}: {value.Trim()}");
        }
    }
}
