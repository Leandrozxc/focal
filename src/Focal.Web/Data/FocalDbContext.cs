using Focal.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Data;

public class FocalDbContext : IdentityDbContext<ApplicationUser>
{
    public FocalDbContext(DbContextOptions<FocalDbContext> options) : base(options)
    {
    }

    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<StudyTask> StudyTasks => Set<StudyTask>();
    public DbSet<StudyPlanItem> StudyPlanItems => Set<StudyPlanItem>();
    public DbSet<FocusSession> FocusSessions => Set<FocusSession>();
    public DbSet<SessionReflection> SessionReflections => Set<SessionReflection>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(FocalDbContext).Assembly);
    }
}
