using Focal.Web.Domain.Adaptive;
using Focal.Web.Domain.Enums;

namespace Focal.Tests.Domain;

public sealed class AdaptiveFocusEngineTests
{
    private static AdaptiveEngineInput BuildInput(
        IReadOnlyList<HistoricalSessionSignal>? history = null,
        int preferred = 25,
        int min = 15,
        int max = 60,
        int shortBreak = 5,
        int longBreak = 15,
        int beforeLong = 4,
        bool enabled = true,
        AdaptationSensitivity sensitivity = AdaptationSensitivity.Balanced,
        int completedToday = 0) => new(
        PreferredFocusMinutes: preferred,
        MinFocusMinutes: min,
        MaxFocusMinutes: max,
        PreferredBreakMinutes: shortBreak,
        LongBreakMinutes: longBreak,
        SessionsBeforeLongBreak: beforeLong,
        AdaptationEnabled: enabled,
        Sensitivity: sensitivity,
        CompletedFocusCountToday: completedToday,
        RecentSessionsNewestFirst: history ?? Array.Empty<HistoricalSessionSignal>());

    [Fact]
    public void ColdStart_ReturnsBaselinePreferredDuration()
    {
        var result = AdaptiveFocusEngine.Recommend(BuildInput(preferred: 30));

        Assert.Equal(30, result.RecommendedFocusMinutes);
        Assert.Equal(SessionPhase.ShortBreak, result.RecommendedBreakPhase);
        Assert.Contains("baseline", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AdaptationDisabled_AlwaysReturnsPreferredDuration()
    {
        var strongHistory = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer),
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: strongHistory, preferred: 25, enabled: false));

        Assert.Equal(25, result.RecommendedFocusMinutes);
        Assert.Contains("paused", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SingleStrongSession_HoldsSteadyToPreventWhiplash()
    {
        var oneSession = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: oneSession));

        Assert.Equal(25, result.RecommendedFocusMinutes);
    }

    [Theory]
    [InlineData(AdaptationSensitivity.Gentle, 28)]
    [InlineData(AdaptationSensitivity.Balanced, 30)]
    [InlineData(AdaptationSensitivity.Responsive, 33)]
    public void ConsecutiveStrongSessions_StepUpBySensitivity(AdaptationSensitivity sensitivity, int expectedMinutes)
    {
        var history = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 5, 3, InterruptionLevel.None, DurationPreference.Longer),
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 4, 3, InterruptionLevel.None, DurationPreference.JustRight)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: history, sensitivity: sensitivity));

        Assert.Equal(expectedMinutes, result.RecommendedFocusMinutes);
        Assert.True(result.TrendScore >= 0.35);
    }

    [Fact]
    public void StepUp_RespectsMaximumFocusBound()
    {
        var history = new[]
        {
            new HistoricalSessionSignal(58, 3480, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer),
            new HistoricalSessionSignal(58, 3480, SessionStatus.Completed, 5, 2, InterruptionLevel.None, DurationPreference.Longer)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: history, max: 60));

        Assert.Equal(60, result.RecommendedFocusMinutes);
    }

    [Fact]
    public void ConsecutiveStrugglingSessions_StepDownRespectingMinimumBound()
    {
        var struggles = new[]
        {
            new HistoricalSessionSignal(25, 600, SessionStatus.EndedEarly, 2, 5, InterruptionLevel.Many, DurationPreference.Shorter),
            new HistoricalSessionSignal(25, 700, SessionStatus.EndedEarly, 2, 4, InterruptionLevel.Few, DurationPreference.Shorter)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: struggles, min: 15));
        Assert.Equal(20, result.RecommendedFocusMinutes);

        // At minimum bound, should not drop below MinFocusMinutes
        var atMin = new[]
        {
            new HistoricalSessionSignal(15, 300, SessionStatus.EndedEarly, 1, 5, InterruptionLevel.Many, DurationPreference.Shorter),
            new HistoricalSessionSignal(15, 300, SessionStatus.EndedEarly, 1, 5, InterruptionLevel.Many, DurationPreference.Shorter)
        };
        var floored = AdaptiveFocusEngine.Recommend(BuildInput(history: atMin, min: 15));
        Assert.Equal(15, floored.RecommendedFocusMinutes);
    }

    [Fact]
    public void ExplicitShorterPreference_GentlyTrimsDuration()
    {
        var history = new[]
        {
            new HistoricalSessionSignal(30, 1800, SessionStatus.Completed, 3, 4, InterruptionLevel.Few, DurationPreference.Shorter),
            new HistoricalSessionSignal(30, 1800, SessionStatus.Completed, 4, 3, InterruptionLevel.None, DurationPreference.JustRight)
        };

        var result = AdaptiveFocusEngine.Recommend(BuildInput(history: history, sensitivity: AdaptationSensitivity.Balanced));

        // Balanced step is 5 -> gentle trim is ceil(5/2) = 3 -> 30 - 3 = 27
        Assert.Equal(27, result.RecommendedFocusMinutes);
    }

    [Fact]
    public void BreakRecommendation_SuggestsLongBreakOnCycle_AndExtraRecoveryAfterHardSession()
    {
        var longBreakResult = AdaptiveFocusEngine.Recommend(BuildInput(completedToday: 4, beforeLong: 4, longBreak: 18));
        Assert.Equal(SessionPhase.LongBreak, longBreakResult.RecommendedBreakPhase);
        Assert.Equal(18, longBreakResult.RecommendedBreakMinutes);

        var hardSession = new[]
        {
            new HistoricalSessionSignal(25, 1500, SessionStatus.Completed, 4, 5, InterruptionLevel.None, DurationPreference.JustRight)
        };
        var recoveryResult = AdaptiveFocusEngine.Recommend(BuildInput(history: hardSession, shortBreak: 5, longBreak: 15, completedToday: 1));
        Assert.Equal(SessionPhase.ShortBreak, recoveryResult.RecommendedBreakPhase);
        Assert.Equal(7, recoveryResult.RecommendedBreakMinutes);
    }
}
