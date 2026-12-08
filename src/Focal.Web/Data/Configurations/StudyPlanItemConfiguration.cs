using Focal.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Focal.Web.Data.Configurations;

public sealed class StudyPlanItemConfiguration : IEntityTypeConfiguration<StudyPlanItem>
{
    public void Configure(EntityTypeBuilder<StudyPlanItem> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired().HasMaxLength(450);
        builder.Property(p => p.Title).IsRequired().HasMaxLength(140);
        builder.Property(p => p.IntentionNote).HasMaxLength(300);
        builder.Property(p => p.ScheduledTimeLabel).HasMaxLength(30);

        builder.HasIndex(p => new { p.UserId, p.PlannedDate, p.IsCompleted });

        builder.HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Subject)
            .WithMany()
            .HasForeignKey(p => p.SubjectId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(p => p.StudyTask)
            .WithMany()
            .HasForeignKey(p => p.StudyTaskId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
