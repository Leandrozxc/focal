using Focal.Tests.TestHelpers;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Focal.Web.Services;

namespace Focal.Tests.Services;

public sealed class QualityAssuranceTests
{
    [Fact]
    public async Task CrossUserSessionIsolation_BlocksUnauthorizedMutationsAndHistoryAccess()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var userA = await factory.SeedUserAsync("isoA@focal.test");
        var userB = await factory.SeedUserAsync("isoB@focal.test");
        var clock = new FakeTimeProvider();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessions = new FocusSessionService(factory, recommender, clock);
        var reflections = new ReflectionService(factory);
        var history = new HistoryService(factory);

        var started = await sessions.StartFocusSessionAsync(userA.Id, new StartFocusSessionRequest { ObjectiveText = "Private study" });
        Assert.True(started.Succeeded);
        var sessionId = started.Value!.Id;

        // User B must not see or mutate User A's session
        Assert.Null(await sessions.GetActiveSessionAsync(userB.Id));
        Assert.False((await sessions.PauseSessionAsync(userB.Id, sessionId)).Succeeded);
        Assert.False((await sessions.CompleteSessionAsync(userB.Id, sessionId)).Succeeded);
        Assert.False((await sessions.EndSessionEarlyAsync(userB.Id, sessionId)).Succeeded);
        Assert.False((await reflections.SubmitReflectionAsync(userB.Id, sessionId, new ReflectionRequest())).Succeeded);

        // Complete User A's session and verify User B's history remains empty
        clock.Advance(TimeSpan.FromMinutes(25));
        Assert.True((await sessions.CompleteSessionAsync(userA.Id, sessionId)).Succeeded);

        Assert.Single(await history.GetHistoryAsync(userA.Id));
        Assert.Empty(await history.GetHistoryAsync(userB.Id));
    }

    [Fact]
    public async Task OverdueSessionRecovery_CapsFocusedSecondsAtPlannedDuration()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("overdue@focal.test");
        var clock = new FakeTimeProvider();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessions = new FocusSessionService(factory, recommender, clock);

        var started = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        Assert.True(started.Succeeded);

        // Simulate user closing browser for 60 minutes during a 25-minute session
        clock.Advance(TimeSpan.FromMinutes(60));

        var recovered = await sessions.GetActiveSessionAsync(user.Id);
        Assert.NotNull(recovered);
        Assert.True(recovered!.IsTimeElapsed);
        Assert.Equal(0, recovered.RemainingSeconds);
        Assert.Equal(1500, recovered.ElapsedSeconds);

        var completed = await sessions.CompleteSessionAsync(user.Id, started.Value!.Id);
        Assert.True(completed.Succeeded);
        Assert.Equal(1500, completed.Value!.ActualFocusedSeconds);
    }

    [Fact]
    public async Task EarlyExitWhilePaused_ExcludesPausedSecondsAndSupportsReflectionUpsert()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("early@focal.test");
        var clock = new FakeTimeProvider();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessions = new FocusSessionService(factory, recommender, clock);
        var reflections = new ReflectionService(factory);

        var started = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        var sessionId = started.Value!.Id;

        clock.Advance(TimeSpan.FromMinutes(8));
        Assert.True((await sessions.PauseSessionAsync(user.Id, sessionId)).Succeeded);

        // Stay paused for 10 minutes, then end early
        clock.Advance(TimeSpan.FromMinutes(10));
        var ended = await sessions.EndSessionEarlyAsync(user.Id, sessionId);
        Assert.True(ended.Succeeded);
        Assert.Equal(SessionStatus.EndedEarly, ended.Value!.Status);
        Assert.Equal(480, ended.Value.ActualFocusedSeconds);

        // Reflection validation & upsert check
        var invalidRating = await reflections.SubmitReflectionAsync(user.Id, sessionId, new ReflectionRequest { FocusRating = 6 });
        Assert.False(invalidRating.Succeeded);

        var first = await reflections.SubmitReflectionAsync(user.Id, sessionId, new ReflectionRequest { FocusRating = 2, Notes = "Initial" });
        Assert.True(first.Succeeded);

        var updated = await reflections.SubmitReflectionAsync(user.Id, sessionId, new ReflectionRequest { FocusRating = 3, Notes = "Updated" });
        Assert.True(updated.Succeeded);
        Assert.Equal(3, updated.Value!.FocusRating);
        Assert.Equal("Updated", updated.Value.Notes);
    }

    [Fact]
    public async Task InputValidation_RejectsInvalidBoundsAndEmptyNames()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("validate@focal.test");

        var prefs = new UserPreferencesService(factory);
        var subjects = new SubjectService(factory);
        var tasks = new TaskService(factory);

        Assert.False((await subjects.CreateSubjectAsync(user.Id, new CreateSubjectRequest { Name = "   " })).Succeeded);
        Assert.False((await tasks.CreateTaskAsync(user.Id, new CreateTaskRequest { Title = "   " })).Succeeded);

        var badBreak = await prefs.UpdatePreferencesAsync(user.Id, new UpdatePreferencesRequest
        {
            PreferredFocusMinutes = 25,
            MinFocusMinutes = 15,
            MaxFocusMinutes = 60,
            PreferredBreakMinutes = 15,
            LongBreakMinutes = 10
        });
        Assert.False(badBreak.Succeeded);
    }
}
