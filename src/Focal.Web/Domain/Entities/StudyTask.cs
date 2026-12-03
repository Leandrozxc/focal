using Focal.Web.Domain.Enums;

namespace Focal.Web.Domain.Entities;

public class StudyTask
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int? SubjectId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDateUtc { get; set; }

    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }
    public Subject? Subject { get; set; }
    public ICollection<FocusSession> FocusSessions { get; set; } = new List<FocusSession>();
}
