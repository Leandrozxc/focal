using System.ComponentModel.DataAnnotations;
using Focal.Web.Domain.Enums;

namespace Focal.Web.Models;

public sealed class ReflectionRequest
{
    [Range(1, 5)]
    public int FocusRating { get; set; } = 3;

    [Range(1, 5)]
    public int DifficultyRating { get; set; } = 3;

    public InterruptionLevel InterruptionLevel { get; set; } = InterruptionLevel.None;
    public DurationPreference DurationPreference { get; set; } = DurationPreference.JustRight;

    [StringLength(500)]
    public string? Notes { get; set; }

    [StringLength(500)]
    public string? KeyTakeaways { get; set; }

    [StringLength(500)]
    public string? DifficultConcepts { get; set; }

    [StringLength(500)]
    public string? TopicsToRevisit { get; set; }
}

public sealed class ReflectionDto
{
    public int Id { get; set; }
    public int FocusRating { get; set; }
    public int DifficultyRating { get; set; }
    public InterruptionLevel InterruptionLevel { get; set; }
    public DurationPreference DurationPreference { get; set; }
    public string? Notes { get; set; }
    public string? KeyTakeaways { get; set; }
    public string? DifficultConcepts { get; set; }
    public string? TopicsToRevisit { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class SessionHistoryItemDto
{
    public int Id { get; set; }
    public string? ObjectiveText { get; set; }
    public string? TaskTitle { get; set; }
    public string? SubjectName { get; set; }
    public SessionStatus Status { get; set; }
    public SessionPhase Phase { get; set; }
    public int RecommendedDurationMinutes { get; set; }
    public int PlannedDurationMinutes { get; set; }
    public int ActualFocusedSeconds { get; set; }
    public bool WasManualOverride { get; set; }
    public string RecommendationReason { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public ReflectionDto? Reflection { get; set; }
}
