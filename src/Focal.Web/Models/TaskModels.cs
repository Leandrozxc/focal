using System.ComponentModel.DataAnnotations;
using Focal.Web.Domain.Enums;

namespace Focal.Web.Models;

public sealed class SubjectDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorToken { get; set; } = "lavender";
}

public sealed class CreateSubjectRequest
{
    [Required, StringLength(60, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(24)]
    public string ColorToken { get; set; } = "lavender";
}

public sealed class StudyTaskDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public int? SubjectId { get; set; }
    public string? SubjectName { get; set; }
    public TaskPriority Priority { get; set; }
    public DateTime? DueDateUtc { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class CreateTaskRequest
{
    [Required(ErrorMessage = "Task title is required."), StringLength(140, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; set; }

    public int? SubjectId { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDateUtc { get; set; }
}

public sealed class UpdateTaskRequest
{
    [Required(ErrorMessage = "Task title is required."), StringLength(140, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; set; }

    public int? SubjectId { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDateUtc { get; set; }
}
