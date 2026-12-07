using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Core.Entities;

namespace ShopSphere.Data.Configurations;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(t => t.ReplacedByTokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(t => t.RevokedReason).HasMaxLength(30).IsUnicode(false);

        // Lookup on every refresh; uniqueness also guards against (astronomically unlikely) hash collisions.
        builder.HasIndex(t => t.TokenHash).IsUnique();
        // Family-wide revocation on logout / reuse detection.
        builder.HasIndex(t => t.FamilyId);

        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
