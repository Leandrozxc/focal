using Focal.Web.Domain.Enums;

namespace Focal.Web.Domain.Entities;

public class UserPreferences
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;

    public string PreferredName { get; set; } = string.Empty;
    public string PrimaryStudyPurpose { get; set; } = "General Study";

    public int PreferredFocusMinutes { get; set; } = 25;
    public int PreferredBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public int SessionsBeforeLongBreak { get; set; } = 4;

    public int MinFocusMinutes { get; set; } = 15;
    public int MaxFocusMinutes { get; set; } = 60;

    public bool AdaptationEnabled { get; set; } = true;
    public AdaptationSensitivity AdaptationSensitivity { get; set; } = AdaptationSensitivity.Balanced;

    public string? StudyScheduleNote { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Dark;

    public bool EnableBrowserNotifications { get; set; }
    public bool EnableSoundCues { get; set; } = true;
    public string CompletionSound { get; set; } = "WarmPiano";
    public bool EnableStretchReminders { get; set; } = true;
    public bool EnableHydrationReminders { get; set; } = true;

    // Ambient Study Spaces
    public string AmbientSpace { get; set; } = "None";
    public bool EnableAmbientSound { get; set; }
    public bool EnableAmbientVisuals { get; set; } = true;

    // Focus Rituals
    public bool EnablePreSessionRitual { get; set; }
    public string PreSessionRitualItems { get; set; } = "Clear workspace\nPut phone out of reach\nReview study objective";
    public bool EnablePostSessionRitual { get; set; }
    public string PostSessionRitualItems { get; set; } = "Stretch and rest eyes\nRecord key learning takeaways";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }
}
