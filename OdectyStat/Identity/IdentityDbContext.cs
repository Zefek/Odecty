using Microsoft.EntityFrameworkCore;

namespace OdectyStat1.Identity;

public class IdentityDbContext : DbContext
{
    public const string Schema = "identity";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public IdentityDbContext(DbContextOptions<IdentityDbContext> options) : base(options)
    {
    }

    public DbSet<Account> Accounts { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(64);
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.PreviousPasswordHash).HasColumnName("previous_password_hash");
            entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(true);
            entity.Property(e => e.Roles).HasColumnName("roles").HasDefaultValueSql("'{}'");
            entity.Property(e => e.LastSeenAt).HasColumnName("last_seen_at");

            entity.HasIndex(e => e.Name, "ix_accounts_name").IsUnique();
        });
    }
}
