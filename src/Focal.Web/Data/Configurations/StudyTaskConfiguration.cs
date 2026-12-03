using Focal.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Focal.Web.Data.Configurations;

public sealed class StudyTaskConfiguration : IEntityTypeConfiguration<StudyTask>
{
    public void Configure(EntityTypeBuilder<StudyTask> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.UserId).IsRequired().HasMaxLength(450);
        builder.Property(t => t.Title).IsRequired().HasMaxLength(140);
        builder.Property(t => t.Notes).HasMaxLength(500);

        builder.HasIndex(t => new { t.UserId, t.IsCompleted, t.DueDateUtc });

        builder.HasOne(t => t.User)
            .WithMany(u => u.StudyTasks)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(t => t.Subject)
            .WithMany(s => s.Tasks)
            .HasForeignKey(t => t.SubjectId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
