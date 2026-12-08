using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IUserPreferencesService
{
    Task<ServiceResult<UserPreferencesDto>> GetPreferencesAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<UserPreferencesDto>> UpdatePreferencesAsync(string userId, UpdatePreferencesRequest request, CancellationToken ct = default);
    Task<ServiceResult<UserPreferencesDto>> CompleteOnboardingAsync(string userId, UpdatePreferencesRequest? request, bool skipped, CancellationToken ct = default);
    Task SyncTimeZoneAsync(string userId, string timeZoneId, CancellationToken ct = default);
    InitialConfigRecommendation RecommendInitialConfiguration(string studyPurpose);
}

public sealed class UserPreferencesService : IUserPreferencesService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public UserPreferencesService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<ServiceResult<UserPreferencesDto>> GetPreferencesAsync(string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ServiceResult<UserPreferencesDto>.Fail("User identity is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult<UserPreferencesDto>.Fail("User account not found.");
        }

        var prefs = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new UserPreferences
            {
                UserId = userId,
                PreferredName = user.DisplayName ?? string.Empty
            };
            db.UserPreferences.Add(prefs);
            await db.SaveChangesAsync(ct);
        }

        return ServiceResult<UserPreferencesDto>.Ok(MapToDto(prefs, user.HasCompletedOnboarding));
    }

    public async Task<ServiceResult<UserPreferencesDto>> UpdatePreferencesAsync(
        string userId,
        UpdatePreferencesRequest request,
        CancellationToken ct = default)
    {
        var validationError = ValidateBounds(request);
        if (validationError is not null)
        {
            return ServiceResult<UserPreferencesDto>.Fail(validationError);
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult<UserPreferencesDto>.Fail("User account not found.");
        }

        var prefs = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new UserPreferences { UserId = userId };
            db.UserPreferences.Add(prefs);
        }

        ApplyRequest(prefs, request);
        if (!string.IsNullOrWhiteSpace(request.PreferredName))
        {
            user.DisplayName = request.PreferredName.Trim();
        }

        await db.SaveChangesAsync(ct);
        return ServiceResult<UserPreferencesDto>.Ok(MapToDto(prefs, user.HasCompletedOnboarding));
    }

    public async Task<ServiceResult<UserPreferencesDto>> CompleteOnboardingAsync(
        string userId,
        UpdatePreferencesRequest? request,
        bool skipped,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult<UserPreferencesDto>.Fail("User account not found.");
        }

        var prefs = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new UserPreferences { UserId = userId };
            db.UserPreferences.Add(prefs);
        }

        if (!skipped && request is not null)
        {
            var validationError = ValidateBounds(request);
            if (validationError is not null)
            {
                return ServiceResult<UserPreferencesDto>.Fail(validationError);
            }

            ApplyRequest(prefs, request);
            if (!string.IsNullOrWhiteSpace(request.PreferredName))
            {
                user.DisplayName = request.PreferredName.Trim();
            }
        }

        user.HasCompletedOnboarding = true;
        prefs.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return ServiceResult<UserPreferencesDto>.Ok(MapToDto(prefs, user.HasCompletedOnboarding));
    }

    public async Task SyncTimeZoneAsync(string userId, string timeZoneId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(timeZoneId)) return;

        var trimmed = timeZoneId.Trim();
        if (trimmed.Length > 80) return;

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(trimmed);
        }
        catch
        {
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var prefs = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null || string.Equals(prefs.TimeZoneId, trimmed, StringComparison.Ordinal))
        {
            return;
        }

        prefs.TimeZoneId = trimmed;
        prefs.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public InitialConfigRecommendation RecommendInitialConfiguration(string studyPurpose) => studyPurpose switch
    {
        "Coding & Problem Solving" => new InitialConfigRecommendation(
            35, 7, 20, 20, 75,
            "Longer 35-minute intervals give enough ramp-up time for complex problem solving without losing momentum."),
        "Writing & Assignments" => new InitialConfigRecommendation(
            30, 6, 18, 15, 65,
            "30-minute blocks support sustained drafting and editing with steady short breaks."),
        "Exam Preparation" => new InitialConfigRecommendation(
            30, 5, 15, 15, 60,
            "Structured 30-minute recall blocks with brisk 5-minute breaks help retention."),
        "Reading & Research" => new InitialConfigRecommendation(
            25, 5, 15, 15, 55,
            "25-minute reading blocks keep comprehension sharp and reduce mental fatigue."),
        _ => new InitialConfigRecommendation(
            25, 5, 15, 15, 60,
            "A balanced 25-minute starting rhythm that adapts smoothly after your first few sessions.")
    };

    private static string? ValidateBounds(UpdatePreferencesRequest request)
    {
        if (request.MinFocusMinutes > request.MaxFocusMinutes)
        {
            return "Minimum focus duration cannot exceed maximum focus duration.";
        }

        if (request.PreferredFocusMinutes < request.MinFocusMinutes || request.PreferredFocusMinutes > request.MaxFocusMinutes)
        {
            return "Preferred focus duration must stay within your minimum and maximum bounds.";
        }

        if (request.LongBreakMinutes < request.PreferredBreakMinutes)
        {
            return "Long break duration should be at least as long as your short break.";
        }

        return null;
    }

    private static void ApplyRequest(UserPreferences prefs, UpdatePreferencesRequest request)
    {
        prefs.PreferredName = request.PreferredName.Trim();
        prefs.PrimaryStudyPurpose = request.PrimaryStudyPurpose.Trim();
        prefs.PreferredFocusMinutes = request.PreferredFocusMinutes;
        prefs.PreferredBreakMinutes = request.PreferredBreakMinutes;
        prefs.LongBreakMinutes = request.LongBreakMinutes;
        prefs.SessionsBeforeLongBreak = request.SessionsBeforeLongBreak;
        prefs.MinFocusMinutes = request.MinFocusMinutes;
        prefs.MaxFocusMinutes = request.MaxFocusMinutes;
        prefs.AdaptationEnabled = request.AdaptationEnabled;
        prefs.AdaptationSensitivity = request.AdaptationSensitivity;
        prefs.StudyScheduleNote = string.IsNullOrWhiteSpace(request.StudyScheduleNote) ? null : request.StudyScheduleNote.Trim();
        if (!string.IsNullOrWhiteSpace(request.TimeZoneId))
        {
            prefs.TimeZoneId = request.TimeZoneId.Trim();
        }
        prefs.ThemeMode = request.ThemeMode;
        prefs.EnableBrowserNotifications = request.EnableBrowserNotifications;
        prefs.EnableSoundCues = request.EnableSoundCues;
        prefs.CompletionSound = string.IsNullOrWhiteSpace(request.CompletionSound) ? "WarmPiano" : request.CompletionSound.Trim();
        prefs.EnableStretchReminders = request.EnableStretchReminders;
        prefs.EnableHydrationReminders = request.EnableHydrationReminders;
        prefs.AmbientSpace = string.IsNullOrWhiteSpace(request.AmbientSpace) ? "None" : request.AmbientSpace.Trim();
        prefs.EnableAmbientSound = request.EnableAmbientSound;
        prefs.EnableAmbientVisuals = request.EnableAmbientVisuals;
        prefs.EnablePreSessionRitual = request.EnablePreSessionRitual;
        prefs.PreSessionRitualItems = request.PreSessionRitualItems?.Trim() ?? string.Empty;
        prefs.EnablePostSessionRitual = request.EnablePostSessionRitual;
        prefs.PostSessionRitualItems = request.PostSessionRitualItems?.Trim() ?? string.Empty;
        prefs.UpdatedAtUtc = DateTime.UtcNow;
    }

    private static UserPreferencesDto MapToDto(UserPreferences prefs, bool hasCompletedOnboarding) => new()
    {
        PreferredName = prefs.PreferredName,
        PrimaryStudyPurpose = prefs.PrimaryStudyPurpose,
        PreferredFocusMinutes = prefs.PreferredFocusMinutes,
        PreferredBreakMinutes = prefs.PreferredBreakMinutes,
        LongBreakMinutes = prefs.LongBreakMinutes,
        SessionsBeforeLongBreak = prefs.SessionsBeforeLongBreak,
        MinFocusMinutes = prefs.MinFocusMinutes,
        MaxFocusMinutes = prefs.MaxFocusMinutes,
        AdaptationEnabled = prefs.AdaptationEnabled,
        AdaptationSensitivity = prefs.AdaptationSensitivity,
        StudyScheduleNote = prefs.StudyScheduleNote,
        TimeZoneId = prefs.TimeZoneId,
        ThemeMode = prefs.ThemeMode,
        EnableBrowserNotifications = prefs.EnableBrowserNotifications,
        EnableSoundCues = prefs.EnableSoundCues,
        CompletionSound = prefs.CompletionSound,
        EnableStretchReminders = prefs.EnableStretchReminders,
        EnableHydrationReminders = prefs.EnableHydrationReminders,
        AmbientSpace = prefs.AmbientSpace,
        EnableAmbientSound = prefs.EnableAmbientSound,
        EnableAmbientVisuals = prefs.EnableAmbientVisuals,
        EnablePreSessionRitual = prefs.EnablePreSessionRitual,
        PreSessionRitualItems = prefs.PreSessionRitualItems,
        EnablePostSessionRitual = prefs.EnablePostSessionRitual,
        PostSessionRitualItems = prefs.PostSessionRitualItems,
        HasCompletedOnboarding = hasCompletedOnboarding
    };
}
