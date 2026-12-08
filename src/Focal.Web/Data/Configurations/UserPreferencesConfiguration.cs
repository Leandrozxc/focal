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
        builder.Property(p => p.TimeZoneId).IsRequired().HasMaxLength(80).HasDefaultValue("UTC");
        builder.Property(p => p.CompletionSound).IsRequired().HasMaxLength(40).HasDefaultValue("WarmPiano");
        builder.Property(p => p.AmbientSpace).IsRequired().HasMaxLength(32).HasDefaultValue("None");
        builder.Property(p => p.PreSessionRitualItems).IsRequired().HasMaxLength(500).HasDefaultValue("Clear workspace\nPut phone out of reach\nReview study objective");
        builder.Property(p => p.PostSessionRitualItems).IsRequired().HasMaxLength(500).HasDefaultValue("Stretch and rest eyes\nRecord key learning takeaways");

        builder.HasIndex(p => p.UserId).IsUnique();

        builder.HasOne(p => p.User)
            .WithOne(u => u.Preferences)
            .HasForeignKey<UserPreferences>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
