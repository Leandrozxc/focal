using Focal.Tests.TestHelpers;
using Focal.Web.Domain.Adaptive;
using Focal.Web.Domain.Enums;
using Focal.Web.Endpoints;
using Focal.Web.Models;
using Focal.Web.Services;

namespace Focal.Tests.Services;

public sealed class ReliabilityRegressionTests
{
    [Fact]
    public void AdaptiveEngine_ManualOverride_DoesNotHijackBaselineAnchor()
    {
        var history = new[]
        {
            // User did a quick 15-min manual override when their recommended rhythm was 35 min
            new HistoricalSessionSignal(15, 900, SessionStatus.Completed, 4, 3, InterruptionLevel.None, DurationPreference.JustRight, WasManualOverride: true, RecommendedDurationMinutes: 35),
            new HistoricalSessionSignal(35, 2100, SessionStatus.Completed, 4, 3, InterruptionLevel.None, DurationPreference.JustRight, WasManualOverride: false, RecommendedDurationMinutes: 35)
        };

        var input = new AdaptiveEngineInput(35, 15, 60, 5, 15, 4, true, AdaptationSensitivity.Balanced, 2, history);
        var result = AdaptiveFocusEngine.Recommend(input);

        Assert.True(result.RecommendedFocusMinutes >= 35, $"Expected >= 35 min anchor, got {result.RecommendedFocusMinutes}");
    }

    [Fact]
    public void AdaptiveEngine_UnreflectedCompletions_HoldSteadyInsteadOfAutoSteppingUp()
    {
        var history = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, null, null, null, null),
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, null, null, null, null)
        };

        var input = new AdaptiveEngineInput(25, 15, 60, 5, 15, 4, true, AdaptationSensitivity.Balanced, 2, history);
        var result = AdaptiveFocusEngine.Recommend(input);

        Assert.Equal(25, result.RecommendedFocusMinutes);
    }

    [Fact]
    public void AdaptiveEngine_HighCompletionEndedEarly_IsNotCountedAsStruggle()
    {
        var history = new[]
        {
            // Ended at 90% of 40 min with strong focus (5/5) — should NOT trigger struggle reduction
            new HistoricalSessionSignal(40, 2160, SessionStatus.EndedEarly, 5, 3, InterruptionLevel.None, DurationPreference.JustRight),
            new HistoricalSessionSignal(40, 2160, SessionStatus.EndedEarly, 5, 3, InterruptionLevel.None, DurationPreference.JustRight)
        };

        var input = new AdaptiveEngineInput(40, 15, 60, 5, 15, 4, true, AdaptationSensitivity.Balanced, 0, history);
        var result = AdaptiveFocusEngine.Recommend(input);

        Assert.Equal(40, result.RecommendedFocusMinutes);
    }

    [Fact]
    public void AdaptiveEngine_LowFocusCompletedSession_BreaksStepUpStreak()
    {
        var history = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer),
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 2, 4, InterruptionLevel.Few, DurationPreference.JustRight)
        };

        var input = new AdaptiveEngineInput(25, 15, 60, 5, 15, 4, true, AdaptationSensitivity.Balanced, 2, history);
        var result = AdaptiveFocusEngine.Recommend(input);

        Assert.Equal(25, result.RecommendedFocusMinutes);
    }

    [Fact]
    public async Task ExpiredBreakAndFocusSessions_ReconcileAutomaticallyWithoutBlockingNewSessions()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("reconcile@focal.test");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        var tz = new UserTimeZoneService();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock, tz);
        var sessions = new FocusSessionService(factory, recommender, clock);

        // Start a 25-min focus session at 09:00
        var first = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        Assert.True(first.Succeeded);

        // User closes browser and returns 4 hours later (13:00)
        clock.Advance(TimeSpan.FromHours(4));

        // Starting a new focus session must auto-reconcile the expired one instead of blocking
        var second = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest { ObjectiveText = "Afternoon study" });
        Assert.True(second.Succeeded, second.ErrorMessage);

        // Verify the expired session was stamped with its actual completion time (09:25), not 13:00
        var history = await new HistoryService(factory).GetHistoryAsync(user.Id);
        Assert.Single(history);
        Assert.Equal(SessionStatus.Completed, history[0].Status);
        Assert.Equal(new DateTime(2026, 12, 8, 9, 25, 0, DateTimeKind.Utc), history[0].EndedAtUtc);
    }

    [Fact]
    public async Task CompleteSessionAsync_IsIdempotentAcrossTabs_AndGuardsPrematureFocusCompletion()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("idempotent@focal.test");
        var clock = new FakeTimeProvider();
        var tz = new UserTimeZoneService();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock, tz);
        var sessions = new FocusSessionService(factory, recommender, clock);

        // Premature completion (10s elapsed of 25m) must downgrade to EndedEarly
        var prematureStart = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        clock.Advance(TimeSpan.FromSeconds(10));
        var prematureDone = await sessions.CompleteSessionAsync(user.Id, prematureStart.Value!.Id);
        Assert.True(prematureDone.Succeeded);
        Assert.Equal(SessionStatus.EndedEarly, prematureDone.Value!.Status);

        // Normal completion called twice (simulating two open tabs) must succeed idempotently
        var start = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        clock.Advance(TimeSpan.FromMinutes(25));

        var tab1 = await sessions.CompleteSessionAsync(user.Id, start.Value!.Id);
        var tab2 = await sessions.CompleteSessionAsync(user.Id, start.Value.Id);

        Assert.True(tab1.Succeeded);
        Assert.True(tab2.Succeeded);
        Assert.Equal(SessionStatus.Completed, tab2.Value!.Status);
        Assert.Equal(tab1.Value!.SessionId, tab2.Value.SessionId);
    }

    [Fact]
    public async Task AdaptiveRecommendation_UsesUserLocalTimeZoneForDailyBreakCycle()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("tz@focal.test");
        // 2026-12-08 23:30 UTC == 2026-12-09 07:30 Asia/Manila (UTC+8)
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 23, 30, 0, TimeSpan.Zero));
        var tz = new UserTimeZoneService();

        var prefs = new UserPreferencesService(factory);
        await prefs.GetPreferencesAsync(user.Id);
        await prefs.SyncTimeZoneAsync(user.Id, "Asia/Manila");
        await prefs.UpdatePreferencesAsync(user.Id, new UpdatePreferencesRequest
        {
            PreferredFocusMinutes = 25,
            PreferredBreakMinutes = 5,
            LongBreakMinutes = 15,
            SessionsBeforeLongBreak = 2,
            MinFocusMinutes = 15,
            MaxFocusMinutes = 60,
            TimeZoneId = "Asia/Manila"
        });

        var recommender = new AdaptiveRecommendationService(factory, prefs, clock, tz);
        var sessions = new FocusSessionService(factory, recommender, clock);

        // Session 1 at 07:30 local (23:30 UTC Dec 8)
        var s1 = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        clock.Advance(TimeSpan.FromMinutes(25));
        await sessions.CompleteSessionAsync(user.Id, s1.Value!.Id);

        // Advance 20 min -> 08:15 local (00:15 UTC Dec 9 — crosses UTC midnight, STILL Dec 9 locally!)
        clock.Advance(TimeSpan.FromMinutes(20));

        // Session 2 at 08:15 local -> should be session #2 of local day -> LongBreak!
        var s2 = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        clock.Advance(TimeSpan.FromMinutes(25));
        var s2Done = await sessions.CompleteSessionAsync(user.Id, s2.Value!.Id);

        Assert.True(s2Done.Succeeded);
        Assert.Equal(SessionPhase.LongBreak, s2Done.Value!.RecommendedNextBreakPhase);
    }

    [Theory]
    [InlineData("/tasks", true)]
    [InlineData("/focus/active", true)]
    [InlineData("/", true)]
    [InlineData("//evil.com", false)]
    [InlineData("/\\evil.com", false)]
    [InlineData("https://evil.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AccountEndpoints_IsSafeLocalUrl_BlocksOpenRedirects(string? candidate, bool expected)
    {
        Assert.Equal(expected, AccountEndpoints.IsSafeLocalUrl(candidate));
    }

    [Fact]
    public void DatabaseConnectionHelper_DetectsAndNormalizesSupabasePostgresUri()
    {
        Assert.False(Focal.Web.Data.DatabaseConnectionHelper.IsPostgresConnection("Data Source=focal.db"));

        var supabaseUri = "postgresql://postgres.projref:p%40ssword123@aws-0-ap-southeast-1.pooler.supabase.com:5432/postgres";
        Assert.True(Focal.Web.Data.DatabaseConnectionHelper.IsPostgresConnection(supabaseUri));

        var normalized = Focal.Web.Data.DatabaseConnectionHelper.NormalizePostgresConnectionString(supabaseUri);
        Assert.Contains("Host=aws-0-ap-southeast-1.pooler.supabase.com", normalized);
        Assert.Contains("Port=5432", normalized);
        Assert.Contains("Username=postgres.projref", normalized);
        Assert.Contains("Password=p@ssword123", normalized);
        Assert.Contains("SSL Mode=Require", normalized);
    }
}
