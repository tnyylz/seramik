using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Audit;
using Seramik.Domain.Modules.Identity;
using Seramik.Infrastructure.Identity;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.AvatarStorageKey).HasMaxLength(500);

        // Not: ApplicationUser üzerinde global query filter OLMAMALIDIR.
        // Silinmiş kullanıcının girişi SignInManager/kilitleme ile engellenir.
        // Admin sipariş/yorum sorgularında anonimleştirilmiş kullanıcı görünür kalmalıdır.
    }
}

public class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.HasKey(cr => cr.Id);
        builder.Property(cr => cr.ConsentType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(cr => cr.ConsentVersion).HasMaxLength(20).IsRequired();
        builder.Property(cr => cr.IpAddress).HasMaxLength(50);
        builder.Property(cr => cr.UserAgent).HasMaxLength(500);

        builder.HasIndex(cr => new { cr.UserId, cr.ConsentType });
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(al => al.Id);
        builder.Property(al => al.ActorEmail).HasMaxLength(256);
        builder.Property(al => al.Action).HasMaxLength(100).IsRequired();
        builder.Property(al => al.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(al => al.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(al => al.OldValues).HasColumnType("jsonb");
        builder.Property(al => al.NewValues).HasColumnType("jsonb");
        builder.Property(al => al.IpAddress).HasMaxLength(50);
        builder.Property(al => al.UserAgent).HasMaxLength(500);

        builder.HasIndex(al => new { al.EntityType, al.EntityId });
        builder.HasIndex(al => al.ActorId);
        builder.HasIndex(al => al.CreatedAt);
    }
}

public class SiteSettingConfiguration : IEntityTypeConfiguration<SiteSetting>
{
    public void Configure(EntityTypeBuilder<SiteSetting> builder)
    {
        builder.HasKey(ss => ss.Id);
        builder.Property(ss => ss.Key).HasMaxLength(150).IsRequired();
        builder.Property(ss => ss.Value).HasColumnType("text").IsRequired();
        builder.Property(ss => ss.Description).HasMaxLength(500);

        builder.HasIndex(ss => ss.Key).IsUnique();
    }
}
