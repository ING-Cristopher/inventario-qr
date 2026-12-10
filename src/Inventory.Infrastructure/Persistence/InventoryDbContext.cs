using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Persistence;

public class InventoryDbContext(DbContextOptions<InventoryDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IApplicationDbContext
{
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Warranty> Warranties => Set<Warranty>();
    public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(150).IsRequired();
            e.Property(u => u.Department).HasMaxLength(120);
        });

        builder.Entity<Location>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.Name).HasMaxLength(150).IsRequired();
            e.Property(l => l.Code).HasMaxLength(40).IsRequired();
            e.Property(l => l.Description).HasMaxLength(500);
            e.HasIndex(l => l.Code).IsUnique();
            e.HasOne(l => l.Parent)
                .WithMany(l => l.Children)
                .HasForeignKey(l => l.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AssetCategory>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).HasMaxLength(120).IsRequired();
            e.Property(c => c.Description).HasMaxLength(500);
            e.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<Asset>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.PublicCode).HasMaxLength(20).IsRequired();
            e.Property(a => a.InternalTag).HasMaxLength(50).IsRequired();
            e.Property(a => a.Name).HasMaxLength(200).IsRequired();
            e.Property(a => a.Brand).HasMaxLength(100);
            e.Property(a => a.Model).HasMaxLength(100);
            e.Property(a => a.SerialNumber).HasMaxLength(120);
            e.Property(a => a.PurchaseCost).HasPrecision(14, 2);
            e.Property(a => a.Supplier).HasMaxLength(150);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(a => a.Department).HasMaxLength(120);
            e.Property(a => a.Notes).HasMaxLength(2000);
            e.Property<uint>("RowVersion").IsRowVersion();

            e.HasIndex(a => a.PublicCode).IsUnique();
            e.HasIndex(a => a.InternalTag).IsUnique();
            e.HasIndex(a => a.Status);

            e.HasOne(a => a.Category)
                .WithMany(c => c.Assets)
                .HasForeignKey(a => a.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(a => a.Location)
                .WithMany(l => l.Assets)
                .HasForeignKey(a => a.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Assignment>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.AssigneeName).HasMaxLength(150).IsRequired();
            e.Property(a => a.Department).HasMaxLength(120);
            e.Property(a => a.Notes).HasMaxLength(1000);
            e.Property(a => a.ReturnNotes).HasMaxLength(1000);

            e.HasOne(a => a.Asset)
                .WithMany(x => x.Assignments)
                .HasForeignKey(a => a.AssetId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(a => a.AssigneeUserId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(a => a.DeliveredByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Índice único parcial de PostgreSQL: impide doble asignación activa por activo
            e.HasIndex(a => a.AssetId)
                .HasDatabaseName("ux_assignments_active_asset")
                .IsUnique()
                .HasFilter("returned_at IS NULL");
        });

        builder.Entity<Warranty>(e =>
        {
            e.HasKey(w => w.Id);
            e.Property(w => w.Provider).HasMaxLength(150).IsRequired();
            e.Property(w => w.Terms).HasMaxLength(1500);
            e.HasIndex(w => w.EndDate);

            e.HasOne(w => w.Asset)
                .WithMany(a => a.Warranties)
                .HasForeignKey(w => w.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MaintenancePlan>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Title).HasMaxLength(200).IsRequired();
            e.Property(p => p.Description).HasMaxLength(1500);
            e.HasIndex(p => new { p.IsActive, p.NextDueDate });

            e.HasOne(p => p.Asset)
                .WithMany(a => a.MaintenancePlans)
                .HasForeignKey(p => p.AssetId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(p => p.ResponsibleUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<MaintenanceRecord>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(r => r.Description).HasMaxLength(2000).IsRequired();
            e.Property(r => r.Cost).HasPrecision(14, 2);
            e.Property(r => r.PartsUsed).HasMaxLength(1000);

            e.HasOne(r => r.Asset)
                .WithMany(a => a.MaintenanceRecords)
                .HasForeignKey(r => r.AssetId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.MaintenancePlan)
                .WithMany(p => p.Records)
                .HasForeignKey(r => r.MaintenancePlanId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(r => r.TechnicianUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Attachment>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.FileName).HasMaxLength(255).IsRequired();
            e.Property(a => a.ContentType).HasMaxLength(100).IsRequired();
            e.Property(a => a.StorageKey).HasMaxLength(150).IsRequired();
            e.HasIndex(a => a.StorageKey).IsUnique();

            e.HasOne(a => a.Asset)
                .WithMany(x => x.Attachments)
                .HasForeignKey(a => a.AssetId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(a => a.MaintenanceRecord)
                .WithMany(r => r.Attachments)
                .HasForeignKey(a => a.MaintenanceRecordId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(a => a.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Notification>(e =>
        {
            e.HasKey(n => n.Id);
            e.Property(n => n.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(n => n.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(n => n.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(n => n.Title).HasMaxLength(250).IsRequired();
            e.Property(n => n.Message).HasMaxLength(2000).IsRequired();
            e.Property(n => n.DeduplicationKey).HasMaxLength(200).IsRequired();
            e.Property(n => n.ErrorMessage).HasMaxLength(1000);

            e.HasIndex(n => n.DeduplicationKey)
                .HasDatabaseName("ux_notifications_dedup")
                .IsUnique();
            e.HasIndex(n => new { n.UserId, n.ReadAt });

            e.HasOne(n => n.Asset)
                .WithMany()
                .HasForeignKey(n => n.AssetId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.Action).HasMaxLength(100).IsRequired();
            e.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
            e.Property(a => a.EntityId).HasMaxLength(100).IsRequired();
            e.Property(a => a.UserEmail).HasMaxLength(256);
            e.Property(a => a.IpAddress).HasMaxLength(64);
            e.Property(a => a.ChangesJson).HasColumnType("jsonb").IsRequired();

            e.HasIndex(a => a.AssetId);
            e.HasIndex(a => a.CreatedAt);
        });

        builder.Entity<RefreshToken>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(r => r.ReplacedByTokenHash).HasMaxLength(128);
            e.Property(r => r.CreatedByIp).HasMaxLength(64);
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.HasIndex(r => r.UserId);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
