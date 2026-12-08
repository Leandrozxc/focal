using Focal.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Focal.Web.Data.Configurations;

public sealed class SessionReflectionConfiguration : IEntityTypeConfiguration<SessionReflection>
{
    public void Configure(EntityTypeBuilder<SessionReflection> builder)
    {
        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired().HasMaxLength(450);
        builder.Property(r => r.Notes).HasMaxLength(500);
        builder.Property(r => r.KeyTakeaways).HasMaxLength(500);
        builder.Property(r => r.DifficultConcepts).HasMaxLength(500);
        builder.Property(r => r.TopicsToRevisit).HasMaxLength(500);

        builder.HasIndex(r => r.FocusSessionId).IsUnique();

        builder.HasOne(r => r.FocusSession)
            .WithOne(s => s.Reflection)
            .HasForeignKey<SessionReflection>(r => r.FocusSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
