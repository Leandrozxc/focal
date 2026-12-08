using Focal.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Focal.Web.Data.Configurations;

public sealed class UserPreferencesConfiguration : IEntityTypeConfiguration<UserPreferences>
{
    public void Configure(EntityTypeBuilder<UserPreferences> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired().HasMaxLength(450);
        builder.Property(p => p.PreferredName).HasMaxLength(60);
        builder.Property(p => p.PrimaryStudyPurpose).IsRequired().HasMaxLength(80);
        builder.Property(p => p.StudyScheduleNote).HasMaxLength(160);
        builder.Property(p => p.CompletionSound).IsRequired().HasMaxLength(40).HasDefaultValue("WarmPiano");

        builder.HasIndex(p => p.UserId).IsUnique();

        builder.HasOne(p => p.User)
            .WithOne(u => u.Preferences)
            .HasForeignKey<UserPreferences>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
