using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Notification.Domain.Entities;

namespace ToeicSpace.Notification.Infrastructure.Persistence.Configurations;

public sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        builder.ToTable("DeviceTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        // FCM tokens are case-sensitive; the database default collation is not.
        builder.Property(x => x.Token).HasMaxLength(512).IsRequired()
            .HasCharSet("ascii").UseCollation("ascii_bin");
        builder.Property(x => x.UpdatedAt).HasPrecision(6);

        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasIndex(x => x.UserId);
    }
}
