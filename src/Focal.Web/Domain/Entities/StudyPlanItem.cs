namespace Focal.Web.Domain.Entities;

public class StudyPlanItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;

    public int? SubjectId { get; set; }
    public int? StudyTaskId { get; set; }

    public DateOnly PlannedDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? IntentionNote { get; set; }
    public string? ScheduledTimeLabel { get; set; }
    public int? PlannedMinutes { get; set; }
    public bool IsCompleted { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }
    public Subject? Subject { get; set; }
    public StudyTask? StudyTask { get; set; }
}
