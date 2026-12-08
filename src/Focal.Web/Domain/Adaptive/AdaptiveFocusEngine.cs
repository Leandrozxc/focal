using Focal.Web.Domain.Enums;

namespace Focal.Web.Domain.Adaptive;

public sealed record HistoricalSessionSignal(
    int PlannedDurationMinutes,
    int ActualFocusedSeconds,
    SessionStatus Status,
    int? FocusRating,
    int? DifficultyRating,
    InterruptionLevel? InterruptionLevel,
    DurationPreference? DurationPreference,
    bool WasManualOverride = false,
    int? RecommendedDurationMinutes = null);

public sealed record AdaptiveEngineInput(
    int PreferredFocusMinutes,
    int MinFocusMinutes,
    int MaxFocusMinutes,
    int PreferredBreakMinutes,
    int LongBreakMinutes,
    int SessionsBeforeLongBreak,
    bool AdaptationEnabled,
    AdaptationSensitivity Sensitivity,
    int CompletedFocusCountToday,
    IReadOnlyList<HistoricalSessionSignal> RecentSessionsNewestFirst);

public sealed record AdaptiveRecommendationResult(
    int RecommendedFocusMinutes,
    int RecommendedBreakMinutes,
    SessionPhase RecommendedBreakPhase,
    string Reason,
    double TrendScore);

/// <summary>
/// Transparent, deterministic, rule-based adaptive focus recommendation engine.
/// Evaluates recent completion outcomes, focus/difficulty ratings, interruptions,
/// and explicit user duration feedback while respecting user-defined bounds,
/// preserving adaptive anchors across one-off manual overrides, and preventing
/// abrupt single-session whiplash.
/// </summary>
public static class AdaptiveFocusEngine
{
    private static readonly double[] RecencyWeights = [0.40, 0.30, 0.15, 0.10, 0.05];

    public static AdaptiveRecommendationResult Recommend(AdaptiveEngineInput input)
    {
        var minFocus = Math.Clamp(input.MinFocusMinutes, 10, 60);
        var maxFocus = Math.Clamp(Math.Max(minFocus, input.MaxFocusMinutes), minFocus, 90);
        var baseline = Math.Clamp(input.PreferredFocusMinutes, minFocus, maxFocus);
        var sessionsBeforeLong = Math.Clamp(input.SessionsBeforeLongBreak, 2, 8);

        var (breakPhase, breakMinutes) = ComputeBreakRecommendation(
            input,
            baseline,
            sessionsBeforeLong);

        if (!input.AdaptationEnabled)
        {
            return new AdaptiveRecommendationResult(
                baseline,
                breakMinutes,
                breakPhase,
                $"Adaptive mode is paused — using your preferred {baseline}-minute duration.",
                0.0);
        }

        var history = input.RecentSessionsNewestFirst.Take(5).ToList();
        if (history.Count == 0)
        {
            return new AdaptiveRecommendationResult(
                baseline,
                breakMinutes,
                breakPhase,
                $"Starting with your baseline {baseline}-minute focus rhythm.",
                0.0);
        }

        double weightedSum = 0;
        double weightTotal = 0;

        for (var i = 0; i < history.Count; i++)
        {
            var score = ScoreSession(history[i]);
            var w = RecencyWeights[i];
            weightedSum += score * w;
            weightTotal += w;
        }

        var trend = weightTotal > 0 ? Math.Round(weightedSum / weightTotal, 3) : 0.0;
        var latest = history[0];
        var anchor = ResolveAnchorMinutes(history, baseline, minFocus, maxFocus);
        var step = GetStepMinutes(input.Sensitivity);

        var consecutiveStrongCompleted = CountConsecutiveStrongCompleted(history);
        var consecutiveStruggles = CountConsecutiveStruggles(history);

        var latestAskedShorter = latest.DurationPreference == DurationPreference.Shorter;
        var latestManyInterruptions = latest.InterruptionLevel == InterruptionLevel.Many;

        int target;
        string reason;

        if (consecutiveStrongCompleted >= 2
            && trend >= 0.35
            && !latestAskedShorter
            && !latestManyInterruptions)
        {
            target = Math.Clamp(anchor + step, minFocus, maxFocus);
            reason = target > anchor
                ? $"Increased to {target} min after {consecutiveStrongCompleted} strong, steady sessions."
                : $"Holding at your {maxFocus}-minute maximum after consistent strong sessions.";
        }
        else if (trend <= -0.30 || consecutiveStruggles >= 2)
        {
            target = Math.Clamp(anchor - step, minFocus, maxFocus);
            reason = target < anchor
                ? $"Reduced to {target} min to rebuild momentum after recent difficulty or interruptions."
                : $"Holding at your {minFocus}-minute minimum while you rebuild focus rhythm.";
        }
        else if (latestAskedShorter && (latest.FocusRating is null || latest.FocusRating <= 3))
        {
            var gentleTrim = (int)Math.Ceiling(step / 2.0);
            target = Math.Clamp(anchor - gentleTrim, minFocus, maxFocus);
            reason = target < anchor
                ? $"Gently trimmed to {target} min based on your preference for a shorter session."
                : $"Holding at your {minFocus}-minute minimum.";
        }
        else
        {
            target = anchor;
            reason = history.Count == 1
                ? $"Holding steady at {target} min while gathering another session before adapting."
                : $"Holding steady at {target} min to maintain a sustainable rhythm.";
        }

        (breakPhase, breakMinutes) = ComputeBreakRecommendation(input, target, sessionsBeforeLong);

        return new AdaptiveRecommendationResult(
            target,
            breakMinutes,
            breakPhase,
            reason,
            trend);
    }

    public static double ScoreSession(HistoricalSessionSignal session)
    {
        var plannedSeconds = Math.Max(60, session.PlannedDurationMinutes * 60);
        var completionRatio = Math.Clamp((double)Math.Max(0, session.ActualFocusedSeconds) / plannedSeconds, 0.0, 1.0);
        var hasReflection = session.FocusRating.HasValue
                            || session.DifficultyRating.HasValue
                            || session.InterruptionLevel.HasValue
                            || session.DurationPreference.HasValue;

        double score = session.Status switch
        {
            // Unreflected completions earn a steady +0.25 (below step-up threshold) so skipping reflection never blindly escalates duration.
            SessionStatus.Completed when !hasReflection => 0.25 * completionRatio,
            SessionStatus.Completed => 0.40 * completionRatio,
            SessionStatus.EndedEarly when completionRatio >= 0.75 => 0.00,
            SessionStatus.EndedEarly => -0.50,
            _ => -0.50
        };

        if (session.FocusRating.HasValue)
        {
            var focus = Math.Clamp(session.FocusRating.Value, 1, 5);
            score += (focus - 3) * 0.20;
        }

        if (session.DifficultyRating.HasValue)
        {
            score += Math.Clamp(session.DifficultyRating.Value, 1, 5) switch
            {
                5 => -0.15,
                4 => -0.05,
                3 => 0.05,
                _ => 0.10
            };
        }

        if (session.InterruptionLevel.HasValue)
        {
            score += session.InterruptionLevel.Value switch
            {
                InterruptionLevel.None => 0.15,
                InterruptionLevel.Few => -0.10,
                InterruptionLevel.Many => -0.30,
                _ => 0.0
            };
        }

        if (session.DurationPreference.HasValue)
        {
            score += session.DurationPreference.Value switch
            {
                DurationPreference.Longer => 0.25,
                DurationPreference.Shorter => -0.25,
                _ => 0.0
            };
        }

        return Math.Clamp(Math.Round(score, 3), -1.0, 1.0);
    }

    private static int ResolveAnchorMinutes(
        IReadOnlyList<HistoricalSessionSignal> history,
        int baseline,
        int minFocus,
        int maxFocus)
    {
        var latest = history[0];
        if (latest.WasManualOverride)
        {
            if (latest.RecommendedDurationMinutes.HasValue)
            {
                return Math.Clamp(latest.RecommendedDurationMinutes.Value, minFocus, maxFocus);
            }

            var nonOverride = history.FirstOrDefault(h => !h.WasManualOverride);
            if (nonOverride is not null)
            {
                return Math.Clamp(nonOverride.PlannedDurationMinutes, minFocus, maxFocus);
            }

            return baseline;
        }

        return Math.Clamp(latest.PlannedDurationMinutes, minFocus, maxFocus);
    }

    private static int GetStepMinutes(AdaptationSensitivity sensitivity) => sensitivity switch
    {
        AdaptationSensitivity.Gentle => 3,
        AdaptationSensitivity.Responsive => 8,
        _ => 5
    };

    private static bool IsStruggle(HistoricalSessionSignal item)
    {
        var plannedSeconds = Math.Max(60, item.PlannedDurationMinutes * 60);
        var completionRatio = (double)Math.Max(0, item.ActualFocusedSeconds) / plannedSeconds;

        if (item.Status == SessionStatus.Abandoned)
        {
            return true;
        }

        // Ending early is only a struggle when < 75% completed (or paired with poor focus / many interruptions).
        if (item.Status == SessionStatus.EndedEarly && completionRatio < 0.75)
        {
            return true;
        }

        if (item.FocusRating.HasValue && item.FocusRating.Value <= 2)
        {
            return true;
        }

        if (item.InterruptionLevel == InterruptionLevel.Many)
        {
            return true;
        }

        if (item.DifficultyRating == 5 && item.DurationPreference == DurationPreference.Shorter)
        {
            return true;
        }

        return false;
    }

    private static int CountConsecutiveStrongCompleted(IReadOnlyList<HistoricalSessionSignal> history)
    {
        var count = 0;
        foreach (var item in history)
        {
            if (item.Status == SessionStatus.Completed && !IsStruggle(item))
            {
                count++;
            }
            else
            {
                break;
            }
        }
        return count;
    }

    private static int CountConsecutiveStruggles(IReadOnlyList<HistoricalSessionSignal> history)
    {
        var count = 0;
        foreach (var item in history)
        {
            if (IsStruggle(item))
            {
                count++;
            }
            else
            {
                break;
            }
        }
        return count;
    }

    private static (SessionPhase Phase, int Minutes) ComputeBreakRecommendation(
        AdaptiveEngineInput input,
        int recommendedFocusMinutes,
        int sessionsBeforeLong)
    {
        var shortBreakBase = Math.Clamp(input.PreferredBreakMinutes, 3, 25);
        var longBreak = Math.Clamp(Math.Max(shortBreakBase, input.LongBreakMinutes), 10, 45);

        if (input.CompletedFocusCountToday > 0 && input.CompletedFocusCountToday % sessionsBeforeLong == 0)
        {
            return (SessionPhase.LongBreak, longBreak);
        }

        var latest = input.RecentSessionsNewestFirst.FirstOrDefault();
        var needsExtraRecovery = (latest?.DifficultyRating >= 4) || recommendedFocusMinutes >= 45;
        var bonus = needsExtraRecovery ? 2 : 0;
        var shortBreak = Math.Clamp(shortBreakBase + bonus, 3, Math.Max(3, longBreak - 2));

        return (SessionPhase.ShortBreak, shortBreak);
    }
}
