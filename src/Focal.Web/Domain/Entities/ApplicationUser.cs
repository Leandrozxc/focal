using Microsoft.AspNetCore.Identity;

namespace Focal.Web.Domain.Entities;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public bool HasCompletedOnboarding { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public UserPreferences? Preferences { get; set; }
    public ICollection<Subject> Subjects { get; set; } = new List<Subject>();
    public ICollection<StudyTask> StudyTasks { get; set; } = new List<StudyTask>();
    public ICollection<FocusSession> FocusSessions { get; set; } = new List<FocusSession>();
}
