using Focal.Tests.TestHelpers;
using Focal.Web.Domain.Entities;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Focal.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace Focal.Tests.Services;

public sealed class PersistenceTests
{
    [Fact]
    public async Task UserPreferences_CreatesDefaults_ValidatesBounds_AndPersistsUpdates()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync();
        var service = new UserPreferencesService(factory);

        var initial = await service.GetPreferencesAsync(user.Id);
        Assert.True(initial.Succeeded);
        Assert.Equal(25, initial.Value!.PreferredFocusMinutes);
        Assert.False(initial.Value.HasCompletedOnboarding);

        // Invalid bounds should be rejected
        var invalid = await service.UpdatePreferencesAsync(user.Id, new UpdatePreferencesRequest
        {
            PreferredFocusMinutes = 70,
            MinFocusMinutes = 15,
            MaxFocusMinutes = 60,
            PreferredBreakMinutes = 5,
            LongBreakMinutes = 15
        });
        Assert.False(invalid.Succeeded);

        // Valid onboarding completion should persist
        var completed = await service.CompleteOnboardingAsync(user.Id, new UpdatePreferencesRequest
        {
            PreferredName = "Alex",
            PrimaryStudyPurpose = "Exam Preparation",
            PreferredFocusMinutes = 30,
            PreferredBreakMinutes = 5,
            LongBreakMinutes = 15,
            MinFocusMinutes = 15,
            MaxFocusMinutes = 60,
            ThemeMode = ThemeMode.Light
        }, skipped: false);

        Assert.True(completed.Succeeded);
        Assert.True(completed.Value!.HasCompletedOnboarding);
        Assert.Equal("Alex", completed.Value.PreferredName);
        Assert.Equal(30, completed.Value.PreferredFocusMinutes);
        Assert.Equal(ThemeMode.Light, completed.Value.ThemeMode);
    }

    [Fact]
    public async Task Onboarding_SkipMarksCompletedWithDefaults_AndPurposePresetsAdapt()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("skip@focal.test");
        var service = new UserPreferencesService(factory);

        var codingPreset = service.RecommendInitialConfiguration("Coding & Problem Solving");
        Assert.Equal(35, codingPreset.FocusMinutes);
        Assert.Equal(7, codingPreset.BreakMinutes);

        var skipped = await service.CompleteOnboardingAsync(user.Id, null, skipped: true);
        Assert.True(skipped.Succeeded);
        Assert.True(skipped.Value!.HasCompletedOnboarding);
        Assert.Equal(25, skipped.Value.PreferredFocusMinutes);
    }

    [Fact]
    public async Task TasksAndSubjects_EnforceUserIsolation_AndPreserveTasksWhenSubjectDeleted()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var userA = await factory.SeedUserAsync("a@focal.test");
        var userB = await factory.SeedUserAsync("b@focal.test");

        var subjectService = new SubjectService(factory);
        var taskService = new TaskService(factory);

        var subjectRes = await subjectService.CreateSubjectAsync(userA.Id, new CreateSubjectRequest { Name = "Algorithms" });
        Assert.True(subjectRes.Succeeded);

        // User B cannot attach User A's subject
        var crossTenantTask = await taskService.CreateTaskAsync(userB.Id, new CreateTaskRequest
        {
            Title = "Unauthorized link",
            SubjectId = subjectRes.Value!.Id
        });
        Assert.False(crossTenantTask.Succeeded);

        // User A creates task linked to subject
        var taskRes = await taskService.CreateTaskAsync(userA.Id, new CreateTaskRequest
        {
            Title = "Implement Dijkstra",
            SubjectId = subjectRes.Value.Id,
            Priority = TaskPriority.High
        });
        Assert.True(taskRes.Succeeded);
        Assert.Equal("Algorithms", taskRes.Value!.SubjectName);

        // User B cannot see or delete User A's task
        Assert.Empty(await taskService.GetTasksAsync(userB.Id));
        var unauthorizedDelete = await taskService.DeleteTaskAsync(userB.Id, taskRes.Value.Id);
        Assert.False(unauthorizedDelete.Succeeded);

        // Deleting subject keeps the task with null SubjectId (DeleteBehavior.SetNull)
        var deleteSub = await subjectService.DeleteSubjectAsync(userA.Id, subjectRes.Value.Id);
        Assert.True(deleteSub.Succeeded);

        var remaining = await taskService.GetTaskByIdAsync(userA.Id, taskRes.Value.Id);
        Assert.NotNull(remaining);
        Assert.Null(remaining!.SubjectId);
    }

    [Fact]
    public async Task FocusSession_PartialUniqueIndex_PreventsMultipleActiveSessionsPerUser()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var userA = await factory.SeedUserAsync("activeA@focal.test");
        var userB = await factory.SeedUserAsync("activeB@focal.test");

        await using var db = factory.CreateDbContext();

        db.FocusSessions.Add(new FocusSession
        {
            UserId = userA.Id,
            Status = SessionStatus.Active,
            Phase = SessionPhase.Focus,
            RecommendedDurationMinutes = 25,
            PlannedDurationMinutes = 25,
            RecommendationReason = "Baseline"
        });
        await db.SaveChangesAsync();

        // Different user can have their own active session
        db.FocusSessions.Add(new FocusSession
        {
            UserId = userB.Id,
            Status = SessionStatus.Active,
            Phase = SessionPhase.Focus,
            RecommendedDurationMinutes = 25,
            PlannedDurationMinutes = 25,
            RecommendationReason = "Baseline"
        });
        await db.SaveChangesAsync();

        // Same user cannot have a second active/paused session
        db.FocusSessions.Add(new FocusSession
        {
            UserId = userA.Id,
            Status = SessionStatus.Paused,
            Phase = SessionPhase.Focus,
            RecommendedDurationMinutes = 25,
            PlannedDurationMinutes = 25,
            RecommendationReason = "Duplicate"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ReflectionAndHistory_PersistAndReturnChronologicalRecords()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("history@focal.test");

        int sessionId;
        await using (var db = factory.CreateDbContext())
        {
            var session = new FocusSession
            {
                UserId = user.Id,
                ObjectiveText = "Read Chapter 3",
                Status = SessionStatus.Completed,
                Phase = SessionPhase.Focus,
                RecommendedDurationMinutes = 25,
                PlannedDurationMinutes = 25,
                ActualFocusedSeconds = 1500,
                RecommendationReason = "Baseline rhythm",
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-30),
                EndedAtUtc = DateTime.UtcNow.AddMinutes(-5)
            };
            db.FocusSessions.Add(session);
            await db.SaveChangesAsync();
            sessionId = session.Id;
        }

        var reflectionService = new ReflectionService(factory);
        var reflectRes = await reflectionService.SubmitReflectionAsync(user.Id, sessionId, new ReflectionRequest
        {
            FocusRating = 5,
            DifficultyRating = 3,
            InterruptionLevel = InterruptionLevel.None,
            DurationPreference = DurationPreference.Longer,
            Notes = "Felt locked in."
        });
        Assert.True(reflectRes.Succeeded);

        var historyService = new HistoryService(factory);
        var history = await historyService.GetHistoryAsync(user.Id);
        Assert.Single(history);
        Assert.Equal("Read Chapter 3", history[0].ObjectiveText);
        Assert.NotNull(history[0].Reflection);
        Assert.Equal(5, history[0].Reflection!.FocusRating);
    }
}
