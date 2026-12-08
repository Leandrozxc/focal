using System.ComponentModel.DataAnnotations;

namespace Focal.Web.Models;

public sealed class StudyPlanItemDto
{
    public int Id { get; set; }
    public DateOnly PlannedDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? IntentionNote { get; set; }
    public string? ScheduledTimeLabel { get; set; }
    public int? PlannedMinutes { get; set; }
    public int? SubjectId { get; set; }
    public string? SubjectName { get; set; }
    public int? StudyTaskId { get; set; }
    public string? TaskTitle { get; set; }
    public bool IsCompleted { get; set; }
}

public sealed class CreateStudyPlanItemRequest
{
    [Required(ErrorMessage = "Activity title is required."), StringLength(140, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    public DateOnly PlannedDate { get; set; }

    [StringLength(300)]
    public string? IntentionNote { get; set; }

    [StringLength(30)]
    public string? ScheduledTimeLabel { get; set; }

    [Range(5, 120)]
    public int? PlannedMinutes { get; set; }

    public int? SubjectId { get; set; }
    public int? StudyTaskId { get; set; }
}
