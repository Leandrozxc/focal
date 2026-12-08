using Focal.Web.Domain.Enums;

namespace Focal.Web.Domain.Entities;

public class SessionReflection
{
    public int Id { get; set; }
    public int FocusSessionId { get; set; }
    public string UserId { get; set; } = string.Empty;

    public int FocusRating { get; set; } = 3;
    public int DifficultyRating { get; set; } = 3;
    public InterruptionLevel InterruptionLevel { get; set; } = InterruptionLevel.None;
    public DurationPreference DurationPreference { get; set; } = DurationPreference.JustRight;
    public string? Notes { get; set; }

    // Session Journal fields
    public string? KeyTakeaways { get; set; }
    public string? DifficultConcepts { get; set; }
    public string? TopicsToRevisit { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public FocusSession? FocusSession { get; set; }
}
