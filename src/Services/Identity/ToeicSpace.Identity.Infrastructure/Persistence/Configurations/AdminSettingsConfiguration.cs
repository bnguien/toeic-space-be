using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Identity.Domain.Entities;

namespace ToeicSpace.Identity.Infrastructure.Persistence.Configurations;

public sealed class AdminSettingsConfiguration :
    IEntityTypeConfiguration<SystemSettings>, IEntityTypeConfiguration<TeacherApplication>
{
    public void Configure(EntityTypeBuilder<SystemSettings> b)
    {
        b.ToTable("SystemSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TeacherInstructions).HasMaxLength(500);
        b.Property(x => x.Version).IsConcurrencyToken();
    }

    public void Configure(EntityTypeBuilder<TeacherApplication> b)
    {
        b.ToTable("TeacherApplications");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Statement).HasMaxLength(1500);
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.Property(x => x.Status).HasMaxLength(16).IsConcurrencyToken();
        b.HasIndex(x => new { x.Status, x.SubmittedAt, x.Id });
        b.HasIndex(x => new { x.UserId, x.SubmittedAt });
    }
}
