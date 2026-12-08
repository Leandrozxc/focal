using Focal.Tests.TestHelpers;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Focal.Web.Services;

namespace Focal.Tests.Services;

public sealed class FocusSessionServiceTests
{
    [Fact]
    public async Task SessionLifecycle_TracksAccurateTimestampsAcrossPauseResumeAndRecovery()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("timer@focal.test");
        var clock = new FakeTimeProvider();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessionService = new FocusSessionService(factory, recommender, clock);

        // Start 25-minute focus session
        var startRes = await sessionService.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest
        {
            ObjectiveText = "Solve practice problems"
        });
        Assert.True(startRes.Succeeded);
        var sessionId = startRes.Value!.Id;
        Assert.Equal(25, startRes.Value.PlannedDurationMinutes);
        Assert.Equal(1500, startRes.Value.RemainingSeconds);

        // Second concurrent session must be rejected
        var duplicate = await sessionService.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
        Assert.False(duplicate.Succeeded);

        // Advance 10 minutes -> 600s elapsed, 900s remaining
        clock.Advance(TimeSpan.FromMinutes(10));
        var recovered = await sessionService.GetActiveSessionAsync(user.Id);
        Assert.NotNull(recovered);
        Assert.Equal(600, recovered!.ElapsedSeconds);
        Assert.Equal(900, recovered.RemainingSeconds);

        // Pause for 5 minutes -> elapsed must stay frozen at 600s
        var paused = await sessionService.PauseSessionAsync(user.Id, sessionId);
        Assert.True(paused.Succeeded);
        clock.Advance(TimeSpan.FromMinutes(5));

        var recoveredWhilePaused = await sessionService.GetActiveSessionAsync(user.Id);
        Assert.Equal(SessionStatus.Paused, recoveredWhilePaused!.Status);
        Assert.Equal(600, recoveredWhilePaused.ElapsedSeconds);
        Assert.Equal(900, recoveredWhilePaused.RemainingSeconds);

        // Resume and advance 15 minutes -> full 25 minutes elapsed, 0 remaining
        var resumed = await sessionService.ResumeSessionAsync(user.Id, sessionId);
        Assert.True(resumed.Succeeded);
        Assert.Equal(300, resumed.Value!.AccumulatedPausedSeconds);

        clock.Advance(TimeSpan.FromMinutes(15));
        var atCompletion = await sessionService.GetActiveSessionAsync(user.Id);
        Assert.True(atCompletion!.IsTimeElapsed);
        Assert.Equal(1500, atCompletion.ElapsedSeconds);
        Assert.Equal(0, atCompletion.RemainingSeconds);

        // Complete session -> no active session remains, break is recommended
        var completed = await sessionService.CompleteSessionAsync(user.Id, sessionId);
        Assert.True(completed.Succeeded);
        Assert.Equal(1500, completed.Value!.ActualFocusedSeconds);
        Assert.Equal(SessionPhase.ShortBreak, completed.Value.RecommendedNextBreakPhase);
        Assert.Null(await sessionService.GetActiveSessionAsync(user.Id));

        // Transition to break session succeeds
        var breakRes = await sessionService.StartBreakSessionAsync(
            user.Id,
            completed.Value.RecommendedNextBreakPhase,
            completed.Value.RecommendedNextBreakMinutes);
        Assert.True(breakRes.Succeeded);
        Assert.Equal(SessionPhase.ShortBreak, breakRes.Value!.Phase);
    }

    [Fact]
    public async Task AdaptiveRecommendationService_AdaptsAfterTwoStrongPersistedSessions()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("adapt@focal.test");
        var clock = new FakeTimeProvider();

        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessionService = new FocusSessionService(factory, recommender, clock);
        var reflectionService = new ReflectionService(factory);

        for (var i = 0; i < 2; i++)
        {
            var start = await sessionService.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest());
            Assert.True(start.Succeeded);
            clock.Advance(TimeSpan.FromMinutes(25));
            var done = await sessionService.CompleteSessionAsync(user.Id, start.Value!.Id);
            Assert.True(done.Succeeded);

            await reflectionService.SubmitReflectionAsync(user.Id, start.Value.Id, new ReflectionRequest
            {
                FocusRating = 5,
                DifficultyRating = 3,
                InterruptionLevel = InterruptionLevel.None,
                DurationPreference = DurationPreference.Longer
            });

            clock.Advance(TimeSpan.FromMinutes(5));
        }

        var nextRec = await recommender.GetRecommendationAsync(user.Id);
        Assert.Equal(30, nextRec.RecommendedFocusMinutes);
        Assert.Contains("30", nextRec.Reason);
    }

    [Fact]
    public async Task StartFocusFromTask_InheritsTaskTitleAndSubject()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("taskfocus@focal.test");
        var clock = new FakeTimeProvider();

        var subjectService = new SubjectService(factory);
        var taskService = new TaskService(factory);
        var prefs = new UserPreferencesService(factory);
        var recommender = new AdaptiveRecommendationService(factory, prefs, clock);
        var sessionService = new FocusSessionService(factory, recommender, clock);

        var subject = await subjectService.CreateSubjectAsync(user.Id, new CreateSubjectRequest { Name = "Linear Algebra" });
        var task = await taskService.CreateTaskAsync(user.Id, new CreateTaskRequest
        {
            Title = "Eigenvalues problem set",
            SubjectId = subject.Value!.Id,
            Priority = TaskPriority.High
        });

        var start = await sessionService.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest
        {
            StudyTaskId = task.Value!.Id
        });

        Assert.True(start.Succeeded);
        Assert.Equal(task.Value.Id, start.Value!.StudyTaskId);
        Assert.Equal("Eigenvalues problem set", start.Value.ObjectiveText);
        Assert.Equal("Linear Algebra", start.Value.SubjectName);
    }
}
