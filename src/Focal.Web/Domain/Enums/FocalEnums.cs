namespace Focal.Web.Domain.Enums;

public enum SessionStatus
{
    Active = 0,
    Paused = 1,
    Completed = 2,
    EndedEarly = 3,
    Abandoned = 4
}

public enum SessionPhase
{
    Focus = 0,
    ShortBreak = 1,
    LongBreak = 2
}

public enum TaskPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum InterruptionLevel
{
    None = 0,
    Few = 1,
    Many = 2
}

public enum DurationPreference
{
    Shorter = 0,
    JustRight = 1,
    Longer = 2
}

public enum AdaptationSensitivity
{
    Gentle = 0,
    Balanced = 1,
    Responsive = 2
}

public enum ThemeMode
{
    Dark = 0,
    Light = 1,
    System = 2
}
