using System.ComponentModel.DataAnnotations;
using Focal.Web.Domain.Enums;

namespace Focal.Web.Models;

public sealed class StartFocusSessionRequest
{
    public int? StudyTaskId { get; set; }
    public int? SubjectId { get; set; }

    [StringLength(140)]
    public string? ObjectiveText { get; set; }

    /// <summary>
    /// Optional manual duration override in minutes. When null, the adaptive recommendation is used.
    /// </summary>
    [Range(1, 120)]
    public int? OverrideDurationMinutes { get; set; }
}

public sealed class ActiveSessionDto
{
    public int Id { get; set; }
    public int? StudyTaskId { get; set; }
    public string? TaskTitle { get; set; }
    public string? SubjectName { get; set; }
    public string? ObjectiveText { get; set; }

    public SessionStatus Status { get; set; }
    public SessionPhase Phase { get; set; }

    public int RecommendedDurationMinutes { get; set; }
    public int PlannedDurationMinutes { get; set; }
    public bool WasManualOverride { get; set; }
    public string RecommendationReason { get; set; } = string.Empty;

    public DateTime StartedAtUtc { get; set; }
    public DateTime? PausedAtUtc { get; set; }
    public int AccumulatedPausedSeconds { get; set; }

    public int ElapsedSeconds { get; set; }
    public int RemainingSeconds { get; set; }
    public int ProgressPercent { get; set; }
    public bool IsTimeElapsed => RemainingSeconds <= 0;
}

public sealed class CompletedSessionSummaryDto
{
    public int SessionId { get; set; }
    public SessionPhase Phase { get; set; }
    public SessionStatus Status { get; set; }
    public int PlannedDurationMinutes { get; set; }
    public int ActualFocusedSeconds { get; set; }
    public SessionPhase RecommendedNextBreakPhase { get; set; }
    public int RecommendedNextBreakMinutes { get; set; }
    public string NextFocusSummary { get; set; } = string.Empty;
}
