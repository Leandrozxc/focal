using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IFocusSessionService
{
    Task<ActiveSessionDto?> GetActiveSessionAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<ActiveSessionDto>> StartFocusSessionAsync(string userId, StartFocusSessionRequest request, CancellationToken ct = default);
    Task<ServiceResult<ActiveSessionDto>> StartBreakSessionAsync(string userId, SessionPhase breakPhase, int durationMinutes, CancellationToken ct = default);
    Task<ServiceResult<ActiveSessionDto>> PauseSessionAsync(string userId, int sessionId, CancellationToken ct = default);
    Task<ServiceResult<ActiveSessionDto>> ResumeSessionAsync(string userId, int sessionId, CancellationToken ct = default);
    Task<ServiceResult<CompletedSessionSummaryDto>> CompleteSessionAsync(string userId, int sessionId, CancellationToken ct = default);
    Task<ServiceResult<CompletedSessionSummaryDto>> EndSessionEarlyAsync(string userId, int sessionId, CancellationToken ct = default);
}

public sealed class FocusSessionService : IFocusSessionService
{
    private static readonly TimeSpan StalePausedThreshold = TimeSpan.FromHours(12);

    private readonly IDbContextFactory<FocalDbContext> _dbFactory;
    private readonly IAdaptiveRecommendationService _recommendationService;
    private readonly TimeProvider _timeProvider;

    public FocusSessionService(
        IDbContextFactory<FocalDbContext> dbFactory,
        IAdaptiveRecommendationService recommendationService,
        TimeProvider timeProvider)
    {
        _dbFactory = dbFactory;
        _recommendationService = recommendationService;
        _timeProvider = timeProvider;
    }

    public async Task<ActiveSessionDto?> GetActiveSessionAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Silently reconcile expired breaks and 12h+ abandoned paused sessions.
        await ReconcileExpiredSessionsAsync(db, userId, nowUtc, reconcileExpiredFocus: false, ct);

        var session = await db.FocusSessions
            .AsNoTracking()
            .Include(s => s.StudyTask)
            .Include(s => s.Subject)
            .FirstOrDefaultAsync(
                s => s.UserId == userId && (s.Status == SessionStatus.Active || s.Status == SessionStatus.Paused),
                ct);

        return session is null ? null : MapActive(session, nowUtc);
    }

    public async Task<ServiceResult<ActiveSessionDto>> StartFocusSessionAsync(
        string userId,
        StartFocusSessionRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ServiceResult<ActiveSessionDto>.Fail("User identity is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Reconcile any expired break, overdue focus session, or abandoned paused session before checking conflicts.
        await ReconcileExpiredSessionsAsync(db, userId, nowUtc, reconcileExpiredFocus: true, ct);

        var hasActive = await db.FocusSessions.AnyAsync(
            s => s.UserId == userId && (s.Status == SessionStatus.Active || s.Status == SessionStatus.Paused), ct);
        if (hasActive)
        {
            return ServiceResult<ActiveSessionDto>.Fail("You already have an active session. Resume or end it before starting a new one.");
        }

        StudyTask? linkedTask = null;
        if (request.StudyTaskId.HasValue)
        {
            linkedTask = await db.StudyTasks
                .Include(t => t.Subject)
                .FirstOrDefaultAsync(t => t.Id == request.StudyTaskId.Value && t.UserId == userId, ct);
            if (linkedTask is null)
            {
                return ServiceResult<ActiveSessionDto>.Fail("Selected study task was not found.");
            }
        }

        var subjectId = request.SubjectId ?? linkedTask?.SubjectId;
        Subject? subject = linkedTask?.Subject;
        if (subjectId.HasValue && subject is null)
        {
            subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == subjectId.Value && s.UserId == userId, ct);
            if (subject is null)
            {
                return ServiceResult<ActiveSessionDto>.Fail("Selected subject was not found.");
            }
        }

        var recommendation = await _recommendationService.GetRecommendationAsync(userId, ct);
        var plannedMinutes = request.OverrideDurationMinutes.HasValue
            ? Math.Clamp(request.OverrideDurationMinutes.Value, 1, 120)
            : recommendation.RecommendedFocusMinutes;

        var wasManualOverride = plannedMinutes != recommendation.RecommendedFocusMinutes;
        var objective = !string.IsNullOrWhiteSpace(request.ObjectiveText)
            ? request.ObjectiveText.Trim()
            : linkedTask?.Title;

        var session = new FocusSession
        {
            UserId = userId,
            StudyTaskId = linkedTask?.Id,
            SubjectId = subject?.Id,
            ObjectiveText = objective,
            Status = SessionStatus.Active,
            Phase = SessionPhase.Focus,
            RecommendedDurationMinutes = recommendation.RecommendedFocusMinutes,
            PlannedDurationMinutes = plannedMinutes,
            WasManualOverride = wasManualOverride,
            RecommendationReason = recommendation.Reason,
            StartedAtUtc = nowUtc,
            LastResumedAtUtc = nowUtc,
            AccumulatedPausedSeconds = 0,
            ActualFocusedSeconds = 0
        };

        db.FocusSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Another active session was just started. Please refresh to resume it.");
        }

        session.StudyTask = linkedTask;
        session.Subject = subject;
        return ServiceResult<ActiveSessionDto>.Ok(MapActive(session, nowUtc));
    }

    public async Task<ServiceResult<ActiveSessionDto>> StartBreakSessionAsync(
        string userId,
        SessionPhase breakPhase,
        int durationMinutes,
        CancellationToken ct = default)
    {
        if (breakPhase is not (SessionPhase.ShortBreak or SessionPhase.LongBreak))
        {
            return ServiceResult<ActiveSessionDto>.Fail("Break phase must be ShortBreak or LongBreak.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await ReconcileExpiredSessionsAsync(db, userId, nowUtc, reconcileExpiredFocus: true, ct);

        var hasActive = await db.FocusSessions.AnyAsync(
            s => s.UserId == userId && (s.Status == SessionStatus.Active || s.Status == SessionStatus.Paused), ct);
        if (hasActive)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Finish or end your current session before starting a break.");
        }

        var clampedMinutes = Math.Clamp(durationMinutes, 1, 60);

        var session = new FocusSession
        {
            UserId = userId,
            Status = SessionStatus.Active,
            Phase = breakPhase,
            ObjectiveText = breakPhase == SessionPhase.LongBreak ? "Long Break" : "Short Break",
            RecommendedDurationMinutes = clampedMinutes,
            PlannedDurationMinutes = clampedMinutes,
            RecommendationReason = breakPhase == SessionPhase.LongBreak
                ? "Scheduled long break after completing your focus cycle."
                : "Short recovery break before your next focus interval.",
            StartedAtUtc = nowUtc,
            LastResumedAtUtc = nowUtc,
            AccumulatedPausedSeconds = 0,
            ActualFocusedSeconds = 0
        };

        db.FocusSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Another active session already exists.");
        }

        return ServiceResult<ActiveSessionDto>.Ok(MapActive(session, nowUtc));
    }

    public async Task<ServiceResult<ActiveSessionDto>> PauseSessionAsync(string userId, int sessionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var session = await db.FocusSessions
            .Include(s => s.StudyTask)
            .Include(s => s.Subject)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Session not found.");
        }

        if (session.Status != SessionStatus.Active)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Only an active session can be paused.");
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var (elapsed, _) = ComputeElapsedAndRemaining(session, nowUtc);

        session.Status = SessionStatus.Paused;
        session.PausedAtUtc = nowUtc;
        session.ActualFocusedSeconds = elapsed;

        await db.SaveChangesAsync(ct);
        return ServiceResult<ActiveSessionDto>.Ok(MapActive(session, nowUtc));
    }

    public async Task<ServiceResult<ActiveSessionDto>> ResumeSessionAsync(string userId, int sessionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var session = await db.FocusSessions
            .Include(s => s.StudyTask)
            .Include(s => s.Subject)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Session not found.");
        }

        if (session.Status != SessionStatus.Paused)
        {
            return ServiceResult<ActiveSessionDto>.Fail("Only a paused session can be resumed.");
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (session.PausedAtUtc.HasValue)
        {
            var pausedDelta = Math.Max(0, (int)Math.Floor((nowUtc - session.PausedAtUtc.Value).TotalSeconds));
            session.AccumulatedPausedSeconds += pausedDelta;
        }

        session.PausedAtUtc = null;
        session.LastResumedAtUtc = nowUtc;
        session.Status = SessionStatus.Active;

        await db.SaveChangesAsync(ct);
        return ServiceResult<ActiveSessionDto>.Ok(MapActive(session, nowUtc));
    }

    public Task<ServiceResult<CompletedSessionSummaryDto>> CompleteSessionAsync(string userId, int sessionId, CancellationToken ct = default)
        => FinalizeSessionAsync(userId, sessionId, SessionStatus.Completed, ct);

    public Task<ServiceResult<CompletedSessionSummaryDto>> EndSessionEarlyAsync(string userId, int sessionId, CancellationToken ct = default)
        => FinalizeSessionAsync(userId, sessionId, SessionStatus.EndedEarly, ct);

    private async Task<ServiceResult<CompletedSessionSummaryDto>> FinalizeSessionAsync(
        string userId,
        int sessionId,
        SessionStatus targetStatus,
        CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var session = await db.FocusSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        if (session is null)
        {
            return ServiceResult<CompletedSessionSummaryDto>.Fail("Session not found.");
        }

        // Idempotent completion for multi-tab / reconnect scenarios: if already finalized, return its summary cleanly.
        if (session.Status is not (SessionStatus.Active or SessionStatus.Paused))
        {
            if (targetStatus == SessionStatus.Completed && session.Status is SessionStatus.Completed or SessionStatus.EndedEarly)
            {
                var existingRec = await _recommendationService.GetRecommendationAsync(userId, ct);
                return ServiceResult<CompletedSessionSummaryDto>.Ok(BuildSummary(session, existingRec));
            }

            return ServiceResult<CompletedSessionSummaryDto>.Fail("This session has already ended.");
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (session.Status == SessionStatus.Paused && session.PausedAtUtc.HasValue)
        {
            var pausedDelta = Math.Max(0, (int)Math.Floor((nowUtc - session.PausedAtUtc.Value).TotalSeconds));
            session.AccumulatedPausedSeconds += pausedDelta;
            session.PausedAtUtc = null;
        }

        var plannedSeconds = session.PlannedDurationMinutes * 60;
        var (elapsed, _) = ComputeElapsedAndRemaining(session, nowUtc);

        // Guard against premature Focus completion (e.g., completing after 10s of a 25m focus session).
        var effectiveStatus = targetStatus;
        if (targetStatus == SessionStatus.Completed
            && session.Phase == SessionPhase.Focus
            && elapsed < Math.Max(0, plannedSeconds - 5))
        {
            effectiveStatus = SessionStatus.EndedEarly;
        }

        var scheduledEndUtc = session.StartedAtUtc.AddSeconds(plannedSeconds + session.AccumulatedPausedSeconds);
        var effectiveEndedUtc = effectiveStatus == SessionStatus.Completed && nowUtc > scheduledEndUtc
            ? scheduledEndUtc
            : nowUtc;

        session.Status = effectiveStatus;
        session.ActualFocusedSeconds = Math.Clamp(elapsed, 0, plannedSeconds);
        session.EndedAtUtc = effectiveEndedUtc;

        await db.SaveChangesAsync(ct);

        var nextRec = await _recommendationService.GetRecommendationAsync(userId, ct);
        return ServiceResult<CompletedSessionSummaryDto>.Ok(BuildSummary(session, nextRec));
    }

    private static async Task ReconcileExpiredSessionsAsync(
        FocalDbContext db,
        string userId,
        DateTime nowUtc,
        bool reconcileExpiredFocus,
        CancellationToken ct)
    {
        var active = await db.FocusSessions.FirstOrDefaultAsync(
            s => s.UserId == userId && (s.Status == SessionStatus.Active || s.Status == SessionStatus.Paused),
            ct);

        if (active is null)
        {
            return;
        }

        if (active.Status == SessionStatus.Paused && active.PausedAtUtc.HasValue)
        {
            if (nowUtc - active.PausedAtUtc.Value >= StalePausedThreshold)
            {
                active.Status = SessionStatus.Abandoned;
                active.EndedAtUtc = active.PausedAtUtc.Value;
                await db.SaveChangesAsync(ct);
            }
            return;
        }

        if (active.Status == SessionStatus.Active)
        {
            var plannedSeconds = Math.Max(0, active.PlannedDurationMinutes * 60);
            var (_, remaining) = ComputeElapsedAndRemaining(active, nowUtc);
            if (remaining <= 0 && (active.Phase != SessionPhase.Focus || reconcileExpiredFocus))
            {
                active.Status = SessionStatus.Completed;
                active.ActualFocusedSeconds = plannedSeconds;
                active.EndedAtUtc = active.StartedAtUtc.AddSeconds(plannedSeconds + active.AccumulatedPausedSeconds);
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static CompletedSessionSummaryDto BuildSummary(
        FocusSession session,
        Domain.Adaptive.AdaptiveRecommendationResult nextRec) => new()
    {
        SessionId = session.Id,
        Phase = session.Phase,
        Status = session.Status,
        PlannedDurationMinutes = session.PlannedDurationMinutes,
        ActualFocusedSeconds = session.ActualFocusedSeconds,
        RecommendedNextBreakPhase = nextRec.RecommendedBreakPhase,
        RecommendedNextBreakMinutes = nextRec.RecommendedBreakMinutes,
        NextFocusSummary = nextRec.Reason
    };

    public static (int ElapsedSeconds, int RemainingSeconds) ComputeElapsedAndRemaining(FocusSession session, DateTime utcNow)
    {
        var plannedSeconds = Math.Max(0, session.PlannedDurationMinutes * 60);
        var referenceUtc = session.Status == SessionStatus.Paused && session.PausedAtUtc.HasValue
            ? session.PausedAtUtc.Value
            : utcNow;

        var rawElapsed = (int)Math.Floor((referenceUtc - session.StartedAtUtc).TotalSeconds) - session.AccumulatedPausedSeconds;
        var elapsed = Math.Clamp(rawElapsed, 0, plannedSeconds);
        var remaining = Math.Max(0, plannedSeconds - elapsed);
        return (elapsed, remaining);
    }

    private static ActiveSessionDto MapActive(FocusSession session, DateTime utcNow)
    {
        var plannedSeconds = Math.Max(1, session.PlannedDurationMinutes * 60);
        var (elapsed, remaining) = ComputeElapsedAndRemaining(session, utcNow);
        var progress = Math.Clamp((int)Math.Round((double)elapsed / plannedSeconds * 100), 0, 100);

        return new ActiveSessionDto
        {
            Id = session.Id,
            StudyTaskId = session.StudyTaskId,
            TaskTitle = session.StudyTask?.Title,
            SubjectName = session.Subject?.Name ?? session.StudyTask?.Subject?.Name,
            ObjectiveText = session.ObjectiveText,
            Status = session.Status,
            Phase = session.Phase,
            RecommendedDurationMinutes = session.RecommendedDurationMinutes,
            PlannedDurationMinutes = session.PlannedDurationMinutes,
            WasManualOverride = session.WasManualOverride,
            RecommendationReason = session.RecommendationReason,
            StartedAtUtc = session.StartedAtUtc,
            PausedAtUtc = session.PausedAtUtc,
            AccumulatedPausedSeconds = session.AccumulatedPausedSeconds,
            ElapsedSeconds = elapsed,
            RemainingSeconds = remaining,
            ProgressPercent = progress
        };
    }
}
