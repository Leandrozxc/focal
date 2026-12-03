using Focal.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Focal.Web.Data.Configurations;

public sealed class FocusSessionConfiguration : IEntityTypeConfiguration<FocusSession>
{
    public void Configure(EntityTypeBuilder<FocusSession> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.UserId).IsRequired().HasMaxLength(450);
        builder.Property(s => s.ObjectiveText).HasMaxLength(140);
        builder.Property(s => s.RecommendationReason).IsRequired().HasMaxLength(300);

        builder.HasIndex(s => new { s.UserId, s.StartedAtUtc });

        // Enforce at most one Active (0) or Paused (1) session per user at the database level.
        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_FocusSessions_SingleActivePerUser")
            .IsUnique()
            .HasFilter("\"Status\" IN (0, 1)");

        builder.HasOne(s => s.User)
            .WithMany(u => u.FocusSessions)
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.StudyTask)
            .WithMany(t => t.FocusSessions)
            .HasForeignKey(s => s.StudyTaskId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(s => s.Subject)
            .WithMany(sub => sub.FocusSessions)
            .HasForeignKey(s => s.SubjectId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
