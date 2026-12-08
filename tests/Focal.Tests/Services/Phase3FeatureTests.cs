using Focal.Tests.TestHelpers;
using Focal.Web.Domain.Enums;
using Focal.Web.Models;
using Focal.Web.Services;

namespace Focal.Tests.Services;

public sealed class Phase3FeatureTests
{
    [Fact]
    public async Task StudyPlanService_CreatesListsTogglesDeletes_AndEnforcesUserIsolation()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var userA = await factory.SeedUserAsync("planA@focal.test");
        var userB = await factory.SeedUserAsync("planB@focal.test");

        var subjects = new SubjectService(factory);
        var planService = new StudyPlanService(factory);

        var sub = await subjects.CreateSubjectAsync(userA.Id, new CreateSubjectRequest { Name = "Operating Systems" });
        var today = new DateOnly(2026, 12, 8);

        var created = await planService.CreatePlanItemAsync(userA.Id, new CreateStudyPlanItemRequest
        {
            Title = "Read virtual memory chapter",
            PlannedDate = today,
            ScheduledTimeLabel = "7:00 PM",
            PlannedMinutes = 35,
            SubjectId = sub.Value!.Id,
            IntentionNote = "Summarize paging vs segmentation"
        });

        Assert.True(created.Succeeded);
        Assert.Equal("Operating Systems", created.Value!.SubjectName);

        // User B must not see or mutate User A's plan item
        Assert.Empty(await planService.GetPlanItemsAsync(userB.Id, today, today.AddDays(7)));
        Assert.False((await planService.ToggleCompletedAsync(userB.Id, created.Value.Id)).Succeeded);
        Assert.False((await planService.DeletePlanItemAsync(userB.Id, created.Value.Id)).Succeeded);

        // User A toggles and deletes cleanly
        var toggled = await planService.ToggleCompletedAsync(userA.Id, created.Value.Id);
        Assert.True(toggled.Succeeded);
        Assert.True(toggled.Value!.IsCompleted);

        var deleted = await planService.DeletePlanItemAsync(userA.Id, created.Value.Id);
        Assert.True(deleted.Succeeded);
        Assert.Empty(await planService.GetPlanItemsAsync(userA.Id, today, today.AddDays(7)));
    }

    [Fact]
    public async Task SessionJournalAndAmbientRitualPreferences_PersistAcrossSessions()
    {
        await using var factory = await SqliteTestDbFactory.CreateAsync();
        var user = await factory.SeedUserAsync("journal@focal.test");
        var clock = new FakeTimeProvider();
        var tz = new UserTimeZoneService();

        var prefs = new UserPreferencesService(factory);
        await prefs.GetPreferencesAsync(user.Id);
        var updatedPrefs = await prefs.UpdatePreferencesAsync(user.Id, new UpdatePreferencesRequest
        {
            PreferredFocusMinutes = 25,
            PreferredBreakMinutes = 5,
            LongBreakMinutes = 15,
            MinFocusMinutes = 15,
            MaxFocusMinutes = 60,
            AmbientSpace = "RainyAfternoon",
            EnableAmbientSound = true,
            EnableAmbientVisuals = true,
            EnablePreSessionRitual = true,
            PreSessionRitualItems = "Clear desk\nSilence phone",
            EnablePostSessionRitual = true,
            PostSessionRitualItems = "Write takeaways"
        });

        Assert.True(updatedPrefs.Succeeded);
        Assert.Equal("RainyAfternoon", updatedPrefs.Value!.AmbientSpace);
        Assert.True(updatedPrefs.Value.EnablePreSessionRitual);

        var recommender = new AdaptiveRecommendationService(factory, prefs, clock, tz);
        var sessions = new FocusSessionService(factory, recommender, clock);
        var reflections = new ReflectionService(factory);
        var history = new HistoryService(factory);

        var start = await sessions.StartFocusSessionAsync(user.Id, new StartFocusSessionRequest { ObjectiveText = "Calculus" });
        clock.Advance(TimeSpan.FromMinutes(25));
        await sessions.CompleteSessionAsync(user.Id, start.Value!.Id);

        var saved = await reflections.SubmitReflectionAsync(user.Id, start.Value.Id, new ReflectionRequest
        {
            FocusRating = 4,
            DifficultyRating = 4,
            InterruptionLevel = InterruptionLevel.None,
            DurationPreference = DurationPreference.JustRight,
            KeyTakeaways = "Integration by parts pattern clicked.",
            DifficultConcepts = "Trigonometric substitution bounds.",
            TopicsToRevisit = "Improper integrals."
        });

        Assert.True(saved.Succeeded);

        var items = await history.GetHistoryAsync(user.Id);
        Assert.Single(items);
        Assert.Equal("Integration by parts pattern clicked.", items[0].Reflection!.KeyTakeaways);
        Assert.Equal("Trigonometric substitution bounds.", items[0].Reflection!.DifficultConcepts);
        Assert.Equal("Improper integrals.", items[0].Reflection!.TopicsToRevisit);
    }
}
