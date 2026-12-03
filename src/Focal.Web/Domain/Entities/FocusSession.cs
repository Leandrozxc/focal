using Focal.Web.Domain.Enums;

namespace Focal.Web.Domain.Entities;

public class FocusSession
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;

    public int? StudyTaskId { get; set; }
    public int? SubjectId { get; set; }
    public string? ObjectiveText { get; set; }

    public SessionStatus Status { get; set; } = SessionStatus.Active;
    public SessionPhase Phase { get; set; } = SessionPhase.Focus;

    public int RecommendedDurationMinutes { get; set; }
    public int PlannedDurationMinutes { get; set; }
    public int ActualFocusedSeconds { get; set; }
    public bool WasManualOverride { get; set; }
    public string RecommendationReason { get; set; } = string.Empty;

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastResumedAtUtc { get; set; }
    public DateTime? PausedAtUtc { get; set; }
    public int AccumulatedPausedSeconds { get; set; }
    public DateTime? EndedAtUtc { get; set; }

    public ApplicationUser? User { get; set; }
    public StudyTask? StudyTask { get; set; }
    public Subject? Subject { get; set; }
    public SessionReflection? Reflection { get; set; }
}
