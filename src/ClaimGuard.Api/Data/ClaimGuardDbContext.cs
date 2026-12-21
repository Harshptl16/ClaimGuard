using ClaimGuard.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Data;

public class ClaimGuardDbContext(DbContextOptions<ClaimGuardDbContext> options) : DbContext(options)
{
    public const int DescriptionMaxLength = 2000;
    public const int NoteMaxLength = 2000;

    public DbSet<Policyholder> Policyholders => Set<Policyholder>();

    public DbSet<Policy> Policies => Set<Policy>();

    public DbSet<Claim> Claims => Set<Claim>();

    public DbSet<ClaimNote> ClaimNotes => Set<ClaimNote>();

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public DbSet<UserAccount> Users => Set<UserAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Policyholder>(entity =>
        {
            entity.Property(p => p.FullName).HasMaxLength(200);
            entity.Property(p => p.Email).HasMaxLength(320);
            entity.HasIndex(p => p.Email).IsUnique();
        });

        modelBuilder.Entity<Policy>(entity =>
        {
            entity.Property(p => p.PolicyNumber).HasMaxLength(20);
            entity.HasIndex(p => p.PolicyNumber).IsUnique();
            entity.Property(p => p.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(p => p.CoverageLimit).HasPrecision(12, 2);
            entity.HasOne(p => p.Policyholder)
                .WithMany(h => h.Policies)
                .HasForeignKey(p => p.PolicyholderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("ck_policy_dates", "\"EndDate\" >= \"StartDate\""));
        });

        modelBuilder.Entity<Claim>(entity =>
        {
            entity.Property(c => c.ClaimNumber).HasMaxLength(30);
            entity.HasIndex(c => c.ClaimNumber).IsUnique();
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.AmountClaimed).HasPrecision(12, 2);
            entity.Property(c => c.Description).HasMaxLength(DescriptionMaxLength);
            entity.Property(c => c.Version).IsRowVersion();

            // Serves the adjuster queue: filter by status, oldest first.
            entity.HasIndex(c => new { c.Status, c.SubmittedAt });

            entity.HasOne(c => c.Policy)
                .WithMany(p => p.Claims)
                .HasForeignKey(c => c.PolicyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("ck_claim_amount_positive", "\"AmountClaimed\" > 0"));
        });

        modelBuilder.Entity<ClaimNote>(entity =>
        {
            entity.Property(n => n.Author).HasMaxLength(100);
            entity.Property(n => n.Text).HasMaxLength(NoteMaxLength);
            entity.HasIndex(n => new { n.ClaimId, n.CreatedAt });
            entity.HasOne(n => n.Claim)
                .WithMany(c => c.Notes)
                .HasForeignKey(n => n.ClaimId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.Property(u => u.Email).HasMaxLength(320);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.PasswordHash).HasMaxLength(500);
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            entity.HasOne(u => u.Policyholder)
                .WithMany()
                .HasForeignKey(u => u.PolicyholderId)
                .OnDelete(DeleteBehavior.Restrict);

            // A customer account must belong to a policyholder; staff accounts must not.
            entity.ToTable("Users", t => t.HasCheckConstraint(
                "ck_user_policyholder_matches_role",
                "(\"Role\" = 'Customer' AND \"PolicyholderId\" IS NOT NULL) OR (\"Role\" <> 'Customer' AND \"PolicyholderId\" IS NULL)"));
        });

        modelBuilder.Entity<AuditLogEntry>(entity =>
        {
            entity.ToTable("AuditLog");
            entity.Property(a => a.Actor).HasMaxLength(100);
            entity.Property(a => a.Action).HasMaxLength(50);
            entity.Property(a => a.EntityType).HasMaxLength(50);
            entity.Property(a => a.Details).HasMaxLength(500);
            entity.HasIndex(a => new { a.EntityType, a.EntityId });
        });
    }
}
