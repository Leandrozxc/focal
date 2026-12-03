namespace Focal.Web.Domain.Entities;

public class Subject
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ColorToken { get; set; } = "lavender";
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }
    public ICollection<StudyTask> Tasks { get; set; } = new List<StudyTask>();
    public ICollection<FocusSession> FocusSessions { get; set; } = new List<FocusSession>();
}
