using Car.Domain.Attachments;
using Car.Domain.Audit;
using Car.Domain.Cars;
using Car.Domain.Identity;
using Car.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Car.Infrastructure.Persistence;

public sealed class CarDbContext(DbContextOptions<CarDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserRoleGrant> UserRoles => Set<UserRoleGrant>();
    public DbSet<CorrectiveActionRequest> Cars => Set<CorrectiveActionRequest>();
    public DbSet<CarHistoryEntry> CarHistory => Set<CarHistoryEntry>();
    public DbSet<CarAttachment> Attachments => Set<CarAttachment>();
    public DbSet<NotificationOutboxEntry> NotificationOutbox => Set<NotificationOutboxEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>("CarNumberSequence").StartsAt(21).IncrementsBy(1);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            entity.HasMany(x => x.Roles).WithOne(x => x.User).HasForeignKey(x => x.UserId);
        });

        modelBuilder.Entity<UserRoleGrant>(entity =>
        {
            entity.ToTable("UserRoles");
            entity.HasKey(x => new { x.UserId, x.Role });
            entity.Property(x => x.Role).HasMaxLength(50);
        });

        modelBuilder.Entity<CorrectiveActionRequest>(entity =>
        {
            entity.ToTable("Cars");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Number).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Title).HasMaxLength(CarLimits.Title).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(CarLimits.Description).IsRequired();
            entity.Property(x => x.Plant).HasMaxLength(CarLimits.Plant).IsRequired();
            entity.Property(x => x.Line).HasMaxLength(CarLimits.Line);
            entity.Property(x => x.PartNumber).HasMaxLength(CarLimits.PartNumber);
            entity.Property(x => x.ContainmentAction).HasMaxLength(CarLimits.LongText);
            entity.Property(x => x.RootCause).HasMaxLength(CarLimits.LongText);
            entity.Property(x => x.CorrectiveActionPlan).HasMaxLength(CarLimits.LongText);
            entity.Property(x => x.VerificationNotes).HasMaxLength(CarLimits.LongText);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.DueDate);
            entity.HasIndex(x => x.OwnerId);
            entity.HasIndex(x => x.Plant);
        });

        modelBuilder.Entity<CarHistoryEntry>(entity =>
        {
            entity.ToTable("CarHistory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(50).IsRequired();
            entity.Property(x => x.FromStatus).HasMaxLength(40);
            entity.Property(x => x.ToStatus).HasMaxLength(40);
            entity.Property(x => x.Field).HasMaxLength(80);
            entity.Property(x => x.OldValue).HasMaxLength(4000);
            entity.Property(x => x.NewValue).HasMaxLength(4000);
            entity.Property(x => x.Comment).HasMaxLength(CarLimits.Comment);
            entity.HasIndex(x => x.CarId);
        });

        modelBuilder.Entity<CarAttachment>(entity =>
        {
            entity.ToTable("CarAttachments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.StoredName).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.CarId);
        });

        modelBuilder.Entity<NotificationOutboxEntry>(entity =>
        {
            entity.ToTable("NotificationOutbox");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Recipient).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PayloadJson).IsRequired();
            entity.Property(x => x.DedupKey).HasMaxLength(300).IsRequired();
            entity.HasIndex(x => x.DedupKey).IsUnique();
            entity.HasIndex(x => x.SentAt);
        });
    }
}
