using System.ComponentModel.DataAnnotations;
using Focal.Web.Domain.Enums;

namespace Focal.Web.Models;

public sealed class UserPreferencesDto
{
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
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Dark;
    public bool EnableBrowserNotifications { get; set; }
    public bool EnableSoundCues { get; set; } = true;
    public string CompletionSound { get; set; } = "WarmPiano";
    public bool EnableStretchReminders { get; set; } = true;
    public bool EnableHydrationReminders { get; set; } = true;
    public bool HasCompletedOnboarding { get; set; }
}

public sealed class UpdatePreferencesRequest
{
    [StringLength(60)]
    public string PreferredName { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string PrimaryStudyPurpose { get; set; } = "General Study";

    [Range(10, 90)]
    public int PreferredFocusMinutes { get; set; } = 25;

    [Range(3, 30)]
    public int PreferredBreakMinutes { get; set; } = 5;

    [Range(10, 45)]
    public int LongBreakMinutes { get; set; } = 15;

    [Range(2, 8)]
    public int SessionsBeforeLongBreak { get; set; } = 4;

    [Range(10, 60)]
    public int MinFocusMinutes { get; set; } = 15;

    [Range(15, 90)]
    public int MaxFocusMinutes { get; set; } = 60;

    public bool AdaptationEnabled { get; set; } = true;
    public AdaptationSensitivity AdaptationSensitivity { get; set; } = AdaptationSensitivity.Balanced;

    [StringLength(160)]
    public string? StudyScheduleNote { get; set; }

    public ThemeMode ThemeMode { get; set; } = ThemeMode.Dark;
    public bool EnableBrowserNotifications { get; set; }
    public bool EnableSoundCues { get; set; } = true;

    [Required, StringLength(40)]
    public string CompletionSound { get; set; } = "WarmPiano";

    public bool EnableStretchReminders { get; set; } = true;
    public bool EnableHydrationReminders { get; set; } = true;
}

public sealed record InitialConfigRecommendation(
    int FocusMinutes,
    int BreakMinutes,
    int LongBreakMinutes,
    int MinFocusMinutes,
    int MaxFocusMinutes,
    string Rationale);
