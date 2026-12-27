using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Identity.Domain.Entities;

namespace ToeicSpace.Identity.Infrastructure.Persistence.Configurations;

public sealed class SystemSettingsConfiguration : IEntityTypeConfiguration<SystemSettings>
{
    public void Configure(EntityTypeBuilder<SystemSettings> b)
    {
        b.ToTable("SystemSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TeacherInstructions).HasMaxLength(500);
        b.Property(x => x.Version).IsConcurrencyToken();
    }
}
