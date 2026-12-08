using Focal.Web.Data;
using Focal.Web.Domain.Adaptive;
using Focal.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IAdaptiveRecommendationService
{
    Task<AdaptiveRecommendationResult> GetRecommendationAsync(string userId, CancellationToken ct = default);
}

public sealed class AdaptiveRecommendationService : IAdaptiveRecommendationService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;
    private readonly IUserPreferencesService _preferencesService;
    private readonly TimeProvider _timeProvider;
    private readonly IUserTimeZoneService _timeZoneService;

    public AdaptiveRecommendationService(
        IDbContextFactory<FocalDbContext> dbFactory,
        IUserPreferencesService preferencesService,
        TimeProvider timeProvider,
        IUserTimeZoneService? timeZoneService = null)
    {
        _dbFactory = dbFactory;
        _preferencesService = preferencesService;
        _timeProvider = timeProvider;
        _timeZoneService = timeZoneService ?? new UserTimeZoneService();
    }

    public async Task<AdaptiveRecommendationResult> GetRecommendationAsync(string userId, CancellationToken ct = default)
    {
        var prefsRes = await _preferencesService.GetPreferencesAsync(userId, ct);
        var prefs = prefsRes.Value ?? new Models.UserPreferencesDto();

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var recentSessions = await db.FocusSessions
            .AsNoTracking()
            .Include(s => s.Reflection)
            .Where(s => s.UserId == userId
                        && s.Phase == SessionPhase.Focus
                        && (s.Status == SessionStatus.Completed
                            || s.Status == SessionStatus.EndedEarly
                            || s.Status == SessionStatus.Abandoned))
            .OrderByDescending(s => s.StartedAtUtc)
            .Take(5)
            .Select(s => new HistoricalSessionSignal(
                s.PlannedDurationMinutes,
                s.ActualFocusedSeconds,
                s.Status,
                s.Reflection != null ? s.Reflection.FocusRating : null,
                s.Reflection != null ? s.Reflection.DifficultyRating : null,
                s.Reflection != null ? s.Reflection.InterruptionLevel : null,
                s.Reflection != null ? s.Reflection.DurationPreference : null,
                s.WasManualOverride,
                s.RecommendedDurationMinutes))
            .ToListAsync(ct);

        var todayStartUtc = _timeZoneService.GetLocalDateStartUtc(_timeProvider.GetUtcNow().UtcDateTime, prefs.TimeZoneId);
        var completedToday = await db.FocusSessions
            .AsNoTracking()
            .CountAsync(s => s.UserId == userId
                             && s.Phase == SessionPhase.Focus
                             && s.Status == SessionStatus.Completed
                             && s.StartedAtUtc >= todayStartUtc, ct);

        var input = new AdaptiveEngineInput(
            PreferredFocusMinutes: prefs.PreferredFocusMinutes,
            MinFocusMinutes: prefs.MinFocusMinutes,
            MaxFocusMinutes: prefs.MaxFocusMinutes,
            PreferredBreakMinutes: prefs.PreferredBreakMinutes,
            LongBreakMinutes: prefs.LongBreakMinutes,
            SessionsBeforeLongBreak: prefs.SessionsBeforeLongBreak,
            AdaptationEnabled: prefs.AdaptationEnabled,
            Sensitivity: prefs.AdaptationSensitivity,
            CompletedFocusCountToday: completedToday,
            RecentSessionsNewestFirst: recentSessions);

        return AdaptiveFocusEngine.Recommend(input);
    }
}
