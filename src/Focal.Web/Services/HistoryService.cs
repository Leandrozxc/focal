using Focal.Web.Data;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IHistoryService
{
    Task<IReadOnlyList<SessionHistoryItemDto>> GetHistoryAsync(string userId, int take = 50, CancellationToken ct = default);
}

public sealed class HistoryService : IHistoryService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public HistoryService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<SessionHistoryItemDto>> GetHistoryAsync(
        string userId,
        int take = 50,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var clampedTake = Math.Clamp(take, 1, 200);

        return await db.FocusSessions
            .AsNoTracking()
            .Include(s => s.StudyTask)
            .Include(s => s.Subject)
            .Include(s => s.Reflection)
            .Where(s => s.UserId == userId
                        && s.Phase == SessionPhase.Focus
                        && s.Status != SessionStatus.Active
                        && s.Status != SessionStatus.Paused)
            .OrderByDescending(s => s.StartedAtUtc)
            .Take(clampedTake)
            .Select(s => new SessionHistoryItemDto
            {
                Id = s.Id,
                ObjectiveText = s.ObjectiveText,
                TaskTitle = s.StudyTask != null ? s.StudyTask.Title : null,
                SubjectName = s.Subject != null ? s.Subject.Name : (s.StudyTask != null && s.StudyTask.Subject != null ? s.StudyTask.Subject.Name : null),
                Status = s.Status,
                Phase = s.Phase,
                RecommendedDurationMinutes = s.RecommendedDurationMinutes,
                PlannedDurationMinutes = s.PlannedDurationMinutes,
                ActualFocusedSeconds = s.ActualFocusedSeconds,
                WasManualOverride = s.WasManualOverride,
                RecommendationReason = s.RecommendationReason,
                StartedAtUtc = s.StartedAtUtc,
                EndedAtUtc = s.EndedAtUtc,
                Reflection = s.Reflection == null ? null : new ReflectionDto
                {
                    Id = s.Reflection.Id,
                    FocusRating = s.Reflection.FocusRating,
                    DifficultyRating = s.Reflection.DifficultyRating,
                    InterruptionLevel = s.Reflection.InterruptionLevel,
                    DurationPreference = s.Reflection.DurationPreference,
                    Notes = s.Reflection.Notes,
                    KeyTakeaways = s.Reflection.KeyTakeaways,
                    DifficultConcepts = s.Reflection.DifficultConcepts,
                    TopicsToRevisit = s.Reflection.TopicsToRevisit,
                    CreatedAtUtc = s.Reflection.CreatedAtUtc
                }
            })
            .ToListAsync(ct);
    }
}
