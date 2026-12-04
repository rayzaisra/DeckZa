using Microsoft.EntityFrameworkCore;

using DeckZa.Domain.Entities;

namespace DeckZa.Infrastructure.Data;

public class AuditLogDbContext : DbContext
{
    public AuditLogDbContext(DbContextOptions<AuditLogDbContext> options)
        : base(options)
    {
    }

    public DbSet<tb_audit_trail> tb_audit_trail => Set<tb_audit_trail>();
    public DbSet<tb_audit_trail_detail> tb_audit_trail_detail => Set<tb_audit_trail_detail>();
    public DbSet<tb_log> tb_log => Set<tb_log>();
    public DbSet<tb_log_activity> tb_log_activity => Set<tb_log_activity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<tb_audit_trail>().HasKey(e => e.id);
        modelBuilder.Entity<tb_audit_trail_detail>()
            .HasKey(e => new { e.tb_audit_trail_id, e.column_name });
        modelBuilder.Entity<tb_log>().HasKey(e => e.id);

        // TASK3-009 §0: index pendukung deteksi penyalahgunaan (panel Abuse Watch).
        modelBuilder.Entity<tb_log_activity>(entity =>
        {
            entity.HasIndex(e => new { e.ip_address, e.created_date });
            entity.HasIndex(e => new { e.path, e.created_date });
        });
    }
}
