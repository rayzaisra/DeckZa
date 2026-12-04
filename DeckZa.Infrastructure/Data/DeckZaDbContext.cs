using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using DeckZa.Application.Interfaces;
using DeckZa.Domain.Entities;

namespace DeckZa.Infrastructure.Data;

public class DeckZaDbContext : DbContext
{
    private readonly AuditLogDbContext? _audit;
    private readonly ICurrentUserService? _currentUser;

    public DeckZaDbContext(
        DbContextOptions<DeckZaDbContext> options,
        AuditLogDbContext? audit = null,
        ICurrentUserService? currentUser = null)
        : base(options)
    {
        _audit = audit;
        _currentUser = currentUser;
    }

    public DbSet<enum_approval_type> enum_approval_type => Set<enum_approval_type>();
    public DbSet<enum_gender> enum_gender => Set<enum_gender>();
    public DbSet<enum_menu_icon> enum_menu_icon => Set<enum_menu_icon>();
    public DbSet<enum_menu_parent_level> enum_menu_parent_level => Set<enum_menu_parent_level>();
    public DbSet<enum_status_approval> enum_status_approval => Set<enum_status_approval>();
    public DbSet<enum_track_list> enum_track_list => Set<enum_track_list>();

    public DbSet<tb_parameter_system> tb_parameter_system => Set<tb_parameter_system>();
    public DbSet<tb_parameter_system_detail> tb_parameter_system_detail => Set<tb_parameter_system_detail>();
    public DbSet<tb_parameter_sytem_temporary> tb_parameter_sytem_temporary => Set<tb_parameter_sytem_temporary>();
    public DbSet<tb_parameter_sytem_temporary_detail> tb_parameter_sytem_temporary_detail => Set<tb_parameter_sytem_temporary_detail>();

    public DbSet<temp_user_app_pending> temp_user_app_pending => Set<temp_user_app_pending>();
    public DbSet<temp_group_app_pending> temp_group_app_pending => Set<temp_group_app_pending>();
    public DbSet<temp_reset_password> temp_reset_password => Set<temp_reset_password>();

    public DbSet<um_user_app> um_user_app => Set<um_user_app>();
    public DbSet<um_user_group> um_user_group => Set<um_user_group>();
    public DbSet<um_group_app> um_group_app => Set<um_group_app>();
    public DbSet<um_user_app_flag> um_user_app_flag => Set<um_user_app_flag>();
    public DbSet<um_user_app_session> um_user_app_session => Set<um_user_app_session>();
    public DbSet<um_user_refresh_token> um_user_refresh_token => Set<um_user_refresh_token>();
    public DbSet<um_user_audit_trail> um_user_audit_trail => Set<um_user_audit_trail>();
    public DbSet<um_user_audit_trail_detail> um_user_audit_trail_detail => Set<um_user_audit_trail_detail>();

    public DbSet<um_menu> um_menu => Set<um_menu>();
    public DbSet<um_group_menu> um_group_menu => Set<um_group_menu>();

    public DbSet<tb_screen_menu> tb_screen_menu => Set<tb_screen_menu>();
    public DbSet<tb_screen_menu_child> tb_screen_menu_child => Set<tb_screen_menu_child>();
    public DbSet<tb_screen_menu_import_excel_process> tb_screen_menu_import_excel_process => Set<tb_screen_menu_import_excel_process>();
    public DbSet<tb_report_set> tb_report_set => Set<tb_report_set>();

    public DbSet<tb_notification> tb_notification => Set<tb_notification>();
    public DbSet<rf_notification_type> rf_notification_type => Set<rf_notification_type>();

    public DbSet<rf_default_value> rf_default_value => Set<rf_default_value>();
    public DbSet<rf_files_upload_type> rf_files_upload_type => Set<rf_files_upload_type>();
    public DbSet<rf_group_access_report_set> rf_group_access_report_set => Set<rf_group_access_report_set>();
    public DbSet<rf_message> rf_message => Set<rf_message>();

    public DbSet<proc_seq> proc_seq => Set<proc_seq>();
    public DbSet<rf_application> rf_application => Set<rf_application>();
    public DbSet<rf_status> rf_status => Set<rf_status>();
    public DbSet<rf_task_type> rf_task_type => Set<rf_task_type>();
    public DbSet<rf_task_priority> rf_task_priority => Set<rf_task_priority>();
    public DbSet<tb_task> tb_task => Set<tb_task>();
    public DbSet<tb_import_batch> tb_import_batch => Set<tb_import_batch>();
    public DbSet<tb_task_history> tb_task_history => Set<tb_task_history>();
    public DbSet<rf_email_provider> rf_email_provider => Set<rf_email_provider>();
    public DbSet<rf_email_template> rf_email_template => Set<rf_email_template>();
    public DbSet<tb_email_outbox> tb_email_outbox => Set<tb_email_outbox>();
    public DbSet<tb_password_reset_token> tb_password_reset_token => Set<tb_password_reset_token>();

    public DbSet<rf_plan> rf_plan => Set<rf_plan>();
    public DbSet<rf_plan_feature> rf_plan_feature => Set<rf_plan_feature>();
    public DbSet<tb_payment_request> tb_payment_request => Set<tb_payment_request>();
    public DbSet<tb_payment_invoice> tb_payment_invoice => Set<tb_payment_invoice>();
    public DbSet<tb_export_job> tb_export_job => Set<tb_export_job>();
    public DbSet<tb_user_entitlement> tb_user_entitlement => Set<tb_user_entitlement>();

    public override int SaveChanges()
    {
        var auditRecords = CaptureAuditRecords();
        var result = base.SaveChanges();
        WriteAuditRecordsAsync(auditRecords).GetAwaiter().GetResult();
        return result;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var auditRecords = CaptureAuditRecords();
        var result = await base.SaveChangesAsync(cancellationToken);
        await WriteAuditRecordsAsync(auditRecords, cancellationToken);
        return result;
    }

    private List<AuditRecord> CaptureAuditRecords()
    {
        var records = new List<AuditRecord>();
        if (_audit == null)
        {
            return records;
        }

        var actor = _currentUser?.UserId ?? "system";
        var now = DateTime.Now;

        foreach (var entry in ChangeTracker.Entries()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var headerId = Guid.NewGuid();
            var header = new tb_audit_trail
            {
                id = headerId,
                entity = entry.Metadata.ClrType.Name,
                table_name = entry.Metadata.GetTableName() ?? entry.Metadata.ClrType.Name,
                created_by = actor,
                created_date = now,
            };

            var details = new List<tb_audit_trail_detail>();
            switch (entry.State)
            {
                case EntityState.Added:
                    header.type = "insert";
                    AddDetails(details, headerId, entry, includeBefore: false);
                    break;

                case EntityState.Modified:
                    header.type = "update";
                    AddModifiedDetails(details, headerId, entry);
                    break;

                case EntityState.Deleted:
                    header.type = "delete";
                    AddDetails(details, headerId, entry, includeBefore: true);
                    break;
            }

            if (details.Count > 0)
            {
                records.Add(new AuditRecord(header, details));
            }
        }

        return records;
    }

    private static void AddDetails(
        List<tb_audit_trail_detail> details,
        Guid headerId,
        EntityEntry entry,
        bool includeBefore)
    {
        foreach (var property in entry.Properties)
        {
            if (IsSensitiveAuditColumn(property.Metadata.Name))
            {
                continue;
            }

            details.Add(new tb_audit_trail_detail
            {
                tb_audit_trail_id = headerId,
                column_name = property.Metadata.Name,
                value = includeBefore ? null : property.CurrentValue?.ToString(),
                value_before = includeBefore ? property.OriginalValue?.ToString() : null,
            });
        }
    }

    private static void AddModifiedDetails(
        List<tb_audit_trail_detail> details,
        Guid headerId,
        EntityEntry entry)
    {
        foreach (var property in entry.Properties.Where(p => p.IsModified))
        {
            if (IsSensitiveAuditColumn(property.Metadata.Name))
            {
                continue;
            }

            if (Equals(property.OriginalValue, property.CurrentValue))
            {
                continue;
            }

            details.Add(new tb_audit_trail_detail
            {
                tb_audit_trail_id = headerId,
                column_name = property.Metadata.Name,
                value = property.CurrentValue?.ToString(),
                value_before = property.OriginalValue?.ToString(),
            });
        }
    }

    private static bool IsSensitiveAuditColumn(string columnName)
        => columnName.Contains("password", StringComparison.OrdinalIgnoreCase)
           || columnName.Contains("token", StringComparison.OrdinalIgnoreCase)
           || columnName.Contains("refresh", StringComparison.OrdinalIgnoreCase)
           || columnName.Contains("secret", StringComparison.OrdinalIgnoreCase)
           || columnName.Contains("config", StringComparison.OrdinalIgnoreCase)
           || columnName.Equals("body_html", StringComparison.OrdinalIgnoreCase)
           || columnName.Equals("body_text", StringComparison.OrdinalIgnoreCase)
           || columnName.Equals("long_text", StringComparison.OrdinalIgnoreCase);

    private async Task WriteAuditRecordsAsync(
        List<AuditRecord> records,
        CancellationToken cancellationToken = default)
    {
        if (_audit == null || records.Count == 0)
        {
            return;
        }

        try
        {
            foreach (var record in records)
            {
                await _audit.tb_audit_trail.AddAsync(record.Header, cancellationToken);
                await _audit.tb_audit_trail_detail.AddRangeAsync(record.Details, cancellationToken);
            }

            await _audit.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Audit persistence must never make a successful business save fail.
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureEnums(modelBuilder);
        ConfigureParameters(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigureMenus(modelBuilder);
        ConfigureScreensAndReports(modelBuilder);
        ConfigureNotifications(modelBuilder);
        ConfigureReferences(modelBuilder);
        ConfigureEmailAndReset(modelBuilder);
        ConfigureDeckZaTasks(modelBuilder);
        ConfigureGuestPlanAndBilling(modelBuilder);
        ConfigureUserEntitlement(modelBuilder);
        modelBuilder.Entity<proc_seq>().HasKey(e => e.id);
    }

    private static void ConfigureEnums(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<enum_approval_type>().HasKey(e => e.approval_type_code);
        modelBuilder.Entity<enum_gender>().HasKey(e => e.gender_code);
        modelBuilder.Entity<enum_menu_icon>().HasKey(e => e.menu_icon_code);
        modelBuilder.Entity<enum_menu_parent_level>().HasKey(e => e.parent_level_code);
        modelBuilder.Entity<enum_status_approval>().HasKey(e => e.status_code);
        modelBuilder.Entity<enum_status_approval>().Property(e => e.status_code).ValueGeneratedNever();
        modelBuilder.Entity<enum_track_list>().HasKey(e => e.tr_code);
    }

    private static void ConfigureParameters(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<tb_parameter_system>().HasKey(e => e.table_name);

        modelBuilder.Entity<tb_parameter_system_detail>()
            .HasKey(e => new { e.table_name, e.field_name, e.order_seq });

        modelBuilder.Entity<tb_parameter_sytem_temporary>().HasKey(e => e.id);

        modelBuilder.Entity<tb_parameter_sytem_temporary_detail>()
            .HasKey(e => new { e.tb_parameter_sytem_temporary_id, e.column_name });

        modelBuilder.Entity<tb_parameter_system_detail>()
            .HasOne<tb_parameter_system>()
            .WithMany()
            .HasForeignKey(e => e.table_name)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<tb_parameter_sytem_temporary_detail>()
            .HasOne<tb_parameter_sytem_temporary>()
            .WithMany()
            .HasForeignKey(e => e.tb_parameter_sytem_temporary_id)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<um_user_app>().HasKey(e => e.user_id);

        // TASK3-009 §1: satu email = satu akun (filtered, NULL email dikecualikan).
        modelBuilder.Entity<um_user_app>()
            .HasIndex(e => e.email)
            .IsUnique()
            .HasFilter("[email] IS NOT NULL AND [is_deleted] = 0");
        modelBuilder.Entity<um_user_app>()
            .HasIndex(e => new { e.external_provider, e.external_provider_id })
            .IsUnique()
            .HasFilter("[external_provider_id] IS NOT NULL");
        modelBuilder.Entity<um_user_group>().HasKey(e => e.user_id);
        modelBuilder.Entity<um_group_app>().HasKey(e => e.group_id);
        modelBuilder.Entity<um_user_app_flag>().HasKey(e => e.user_id);
        modelBuilder.Entity<um_user_app_session>().HasKey(e => e.user_id);
        modelBuilder.Entity<um_user_refresh_token>().HasKey(e => e.id);
        modelBuilder.Entity<um_user_audit_trail>().HasKey(e => e.id);

        modelBuilder.Entity<um_user_audit_trail_detail>()
            .HasKey(e => new { e.um_user_audit_trail_id, e.column_name });

        modelBuilder.Entity<temp_user_app_pending>().HasKey(e => e.id);
        modelBuilder.Entity<temp_group_app_pending>().HasKey(e => e.id);
        modelBuilder.Entity<temp_reset_password>().HasKey(e => e.user_id);

        modelBuilder.Entity<um_user_app_flag>()
            .HasOne<um_user_app>()
            .WithOne()
            .HasForeignKey<um_user_app_flag>(e => e.user_id)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<um_user_refresh_token>()
            .HasOne<um_user_app>()
            .WithMany()
            .HasForeignKey(e => e.user_id)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureMenus(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<um_menu>().HasKey(e => e.id);
        modelBuilder.Entity<um_menu>().HasIndex(e => e.menu_unique).IsUnique();
        modelBuilder.Entity<um_group_menu>().HasKey(e => e.id);

        modelBuilder.Entity<um_group_menu>()
            .HasOne<um_menu>()
            .WithMany()
            .HasForeignKey(e => e.menu_id)
            .HasPrincipalKey(e => e.id)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureScreensAndReports(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<tb_screen_menu>().HasKey(e => e.id);
        modelBuilder.Entity<tb_screen_menu_child>().HasKey(e => e.screen_menu_child_id);
        modelBuilder.Entity<tb_screen_menu_import_excel_process>().HasKey(e => e.screen_menu_import_excel_process_id);
        modelBuilder.Entity<tb_report_set>().HasKey(e => e.id);

        modelBuilder.Entity<tb_screen_menu>()
            .HasOne<tb_screen_menu_child>()
            .WithMany()
            .HasForeignKey(e => e.screen_menu_child_id)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<tb_screen_menu>()
            .HasOne<tb_screen_menu_import_excel_process>()
            .WithMany()
            .HasForeignKey(e => e.screen_menu_import_excel_process_id)
            .OnDelete(DeleteBehavior.SetNull);
    }

    private static void ConfigureNotifications(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<tb_notification>().HasKey(e => e.id);
        modelBuilder.Entity<rf_notification_type>().HasKey(e => e.id);

        modelBuilder.Entity<tb_notification>()
            .HasOne<rf_notification_type>()
            .WithMany()
            .HasForeignKey(e => e.notification_type_id)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<tb_notification>()
            .HasIndex(e => new { e.receiver_user_id, e.is_seen, e.createdDate });
        modelBuilder.Entity<tb_notification>()
            .HasIndex(e => new { e.receiver_user_id, e.createdDate });
    }

    private static void ConfigureEmailAndReset(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<rf_email_provider>().HasKey(e => e.id);
        modelBuilder.Entity<rf_email_provider>().HasIndex(e => e.priority);
        modelBuilder.Entity<rf_email_template>().HasKey(e => e.template_key);
        modelBuilder.Entity<tb_email_outbox>().HasKey(e => e.id);
        modelBuilder.Entity<tb_email_outbox>().HasIndex(e => new { e.status, e.next_attempt_at });
        modelBuilder.Entity<tb_password_reset_token>().HasKey(e => e.id);
        modelBuilder.Entity<tb_password_reset_token>().HasIndex(e => e.token_hash).IsUnique();
        modelBuilder.Entity<tb_password_reset_token>().HasIndex(e => e.user_id);

        modelBuilder.Entity<tb_export_job>().HasKey(e => e.job_id);
        modelBuilder.Entity<tb_export_job>().HasIndex(e => e.user_id);
        modelBuilder.Entity<tb_export_job>().HasIndex(e => e.file_name);
        modelBuilder.Entity<tb_export_job>().HasIndex(e => e.expires_at);
    }

    private static void ConfigureReferences(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<rf_default_value>().HasKey(e => e.def_code);
        modelBuilder.Entity<rf_files_upload_type>().HasKey(e => e.files_upload_type_code);
        modelBuilder.Entity<rf_group_access_report_set>().HasKey(e => e.id);
        modelBuilder.Entity<rf_message>().HasKey(e => e.message_code);
    }

    private static void ConfigureDeckZaTasks(ModelBuilder modelBuilder)
    {
        ConfigureDeckZaAuditColumns<rf_application>(modelBuilder);
        ConfigureDeckZaAuditColumns<rf_status>(modelBuilder);
        ConfigureDeckZaAuditColumns<rf_task_type>(modelBuilder);
        ConfigureDeckZaAuditColumns<rf_task_priority>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_import_batch>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_task>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_task_history>(modelBuilder);

        modelBuilder.Entity<rf_application>().HasKey(e => e.application_id);
        modelBuilder.Entity<rf_application>().HasIndex(e => new { e.owner_user_id, e.description }).IsUnique().HasFilter("[is_deleted] = 0");
        modelBuilder.Entity<rf_application>().HasIndex(e => e.owner_user_id);
        modelBuilder.Entity<rf_application>().Property(e => e.application_id).ValueGeneratedNever();
        modelBuilder.Entity<rf_application>().Property(e => e.order_seq).HasDefaultValue(0);
        modelBuilder.Entity<rf_application>().Property(e => e.owner_user_id).HasDefaultValue(string.Empty);

        modelBuilder.Entity<rf_status>().HasKey(e => e.status_id);
        modelBuilder.Entity<rf_status>().HasIndex(e => new { e.owner_user_id, e.description }).IsUnique().HasFilter("[is_deleted] = 0");
        modelBuilder.Entity<rf_status>().HasIndex(e => e.owner_user_id);
        modelBuilder.Entity<rf_status>().Property(e => e.status_id).ValueGeneratedNever();
        modelBuilder.Entity<rf_status>().Property(e => e.order_seq).HasDefaultValue(0);
        modelBuilder.Entity<rf_status>().Property(e => e.owner_user_id).HasDefaultValue(string.Empty);
        modelBuilder.Entity<rf_status>().Property(e => e.is_initial_status).HasDefaultValue(false);
        modelBuilder.Entity<rf_status>().Property(e => e.is_completed_status).HasDefaultValue(false);

        modelBuilder.Entity<rf_task_type>().HasKey(e => e.task_type_id);
        modelBuilder.Entity<rf_task_type>().HasIndex(e => new { e.owner_user_id, e.description }).IsUnique().HasFilter("[is_deleted] = 0");
        modelBuilder.Entity<rf_task_type>().HasIndex(e => e.owner_user_id);
        modelBuilder.Entity<rf_task_type>().Property(e => e.task_type_id).ValueGeneratedNever();
        modelBuilder.Entity<rf_task_type>().Property(e => e.order_seq).HasDefaultValue(0);
        modelBuilder.Entity<rf_task_type>().Property(e => e.owner_user_id).HasDefaultValue(string.Empty);

        modelBuilder.Entity<rf_task_priority>().HasKey(e => e.task_priority_id);
        modelBuilder.Entity<rf_task_priority>().HasIndex(e => new { e.owner_user_id, e.description }).IsUnique().HasFilter("[is_deleted] = 0");
        modelBuilder.Entity<rf_task_priority>().HasIndex(e => e.owner_user_id);
        modelBuilder.Entity<rf_task_priority>().Property(e => e.task_priority_id).ValueGeneratedNever();
        modelBuilder.Entity<rf_task_priority>().Property(e => e.order_seq).HasDefaultValue(0);
        modelBuilder.Entity<rf_task_priority>().Property(e => e.owner_user_id).HasDefaultValue(string.Empty);

        modelBuilder.Entity<tb_import_batch>().HasKey(e => e.import_batch_id);
        modelBuilder.Entity<tb_import_batch>()
            .HasIndex(e => new { e.file_hash, e.import_by })
            .IsUnique();
        modelBuilder.Entity<tb_import_batch>().HasIndex(e => e.import_by);

        modelBuilder.Entity<tb_task>().HasKey(e => e.id);

        modelBuilder.Entity<tb_task>()
            .HasOne<rf_application>()
            .WithMany()
            .HasForeignKey(e => e.application_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task>()
            .HasOne<rf_status>()
            .WithMany()
            .HasForeignKey(e => e.status_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task>()
            .HasOne<rf_task_type>()
            .WithMany()
            .HasForeignKey(e => e.task_type_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task>()
            .HasOne<rf_task_priority>()
            .WithMany()
            .HasForeignKey(e => e.task_priority_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task>()
            .HasOne<tb_import_batch>()
            .WithMany()
            .HasForeignKey(e => e.import_batch_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task>().HasIndex(e => new { e.createdBy, e.isActive, e.isDeleted });
        modelBuilder.Entity<tb_task>().HasIndex(e => e.request_date);
        modelBuilder.Entity<tb_task>().HasIndex(e => e.status_id);
        modelBuilder.Entity<tb_task>().HasIndex(e => e.application_id);
        modelBuilder.Entity<tb_task>().HasIndex(e => e.task_type_id);
        modelBuilder.Entity<tb_task>().HasIndex(e => e.task_priority_id);
        modelBuilder.Entity<tb_task>().HasIndex(e => e.import_batch_id);

        modelBuilder.Entity<tb_task_history>().HasKey(e => e.id);
        modelBuilder.Entity<tb_task_history>()
            .HasOne<tb_task>()
            .WithMany()
            .HasForeignKey(e => e.task_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task_history>()
            .HasOne<rf_status>()
            .WithMany()
            .HasForeignKey(e => e.from_status_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task_history>()
            .HasOne<rf_status>()
            .WithMany()
            .HasForeignKey(e => e.to_status_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task_history>()
            .HasOne<rf_task_priority>()
            .WithMany()
            .HasForeignKey(e => e.from_priority_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task_history>()
            .HasOne<rf_task_priority>()
            .WithMany()
            .HasForeignKey(e => e.to_priority_id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<tb_task_history>().HasIndex(e => new { e.task_id, e.createdDate });
        modelBuilder.Entity<tb_task_history>().Property(e => e.order_seq).HasDefaultValue(0);
    }

    private static void ConfigureGuestPlanAndBilling(ModelBuilder modelBuilder)
    {
        ConfigureDeckZaAuditColumns<rf_plan>(modelBuilder);
        ConfigureDeckZaAuditColumns<rf_plan_feature>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_payment_request>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_payment_invoice>(modelBuilder);
        ConfigureDeckZaAuditColumns<tb_export_job>(modelBuilder);

        modelBuilder.Entity<rf_plan>().HasKey(e => e.id);
        modelBuilder.Entity<rf_plan>().Property(e => e.id).ValueGeneratedNever();
        modelBuilder.Entity<rf_plan>().Property(e => e.order_seq).HasDefaultValue(0);
        modelBuilder.Entity<rf_plan>().Property(e => e.billing_interval_count).HasDefaultValue(1);

        modelBuilder.Entity<rf_plan_feature>().HasKey(e => e.id);
        modelBuilder.Entity<rf_plan_feature>().Property(e => e.order_seq).HasDefaultValue(0);

        modelBuilder.Entity<rf_plan_feature>()
            .HasOne<rf_plan>()
            .WithMany()
            .HasForeignKey(e => e.plan_id)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<tb_payment_request>().HasKey(e => e.id);
        modelBuilder.Entity<tb_payment_request>().HasIndex(e => e.request_no).IsUnique();
        modelBuilder.Entity<tb_payment_request>().HasIndex(e => e.user_id);

        modelBuilder.Entity<tb_payment_invoice>().HasKey(e => e.id);
        modelBuilder.Entity<tb_payment_invoice>().HasIndex(e => e.invoice_no).IsUnique();
        modelBuilder.Entity<tb_payment_invoice>().HasIndex(e => e.payment_request_id).IsUnique();
        modelBuilder.Entity<tb_payment_invoice>().HasIndex(e => e.user_id);

        modelBuilder.Entity<tb_payment_invoice>()
            .HasOne<tb_payment_request>()
            .WithMany()
            .HasForeignKey(e => e.payment_request_id)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureUserEntitlement(ModelBuilder modelBuilder)
    {
        ConfigureDeckZaAuditColumns<tb_user_entitlement>(modelBuilder);

        modelBuilder.Entity<tb_user_entitlement>().HasKey(e => e.id);
        modelBuilder.Entity<tb_user_entitlement>().Property(e => e.is_revoked).HasDefaultValue(false);

        modelBuilder.Entity<tb_user_entitlement>().HasIndex(e => new { e.user_id, e.plan_id, e.isDeleted });
        modelBuilder.Entity<tb_user_entitlement>().HasIndex(e => e.expires_at);

        // TASK3-003 (D1): guard approve ganda - satu payment_request_id hanya boleh
        // menerbitkan satu entitlement. Filtered agar baris ADMIN_GRANT/MIGRATION
        // dengan payment_request_id NULL tidak saling tabrak.
        modelBuilder.Entity<tb_user_entitlement>()
            .HasIndex(e => e.payment_request_id)
            .IsUnique()
            .HasFilter("[payment_request_id] IS NOT NULL");
        modelBuilder.Entity<tb_user_entitlement>()
            .HasOne<rf_plan>()
            .WithMany()
            .HasForeignKey(e => e.plan_id)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureDeckZaAuditColumns<TEntity>(ModelBuilder modelBuilder)
        where TEntity : BaseEntity
    {
        var entity = modelBuilder.Entity<TEntity>();

        entity.Property(e => e.createdBy).HasColumnName("created_by").HasColumnType("varchar(50)").HasMaxLength(50);
        entity.Property(e => e.modifiedBy).HasColumnName("modified_by").HasColumnType("varchar(50)").HasMaxLength(50);
        entity.Property(e => e.deletedBy).HasColumnName("deleted_by").HasColumnType("varchar(50)").HasMaxLength(50);
        entity.Property(e => e.approvedBy).HasColumnName("approved_by").HasColumnType("varchar(50)").HasMaxLength(50);
        entity.Property(e => e.approvalTypeId).HasColumnName("approval_type_id").HasColumnType("varchar(2)").HasMaxLength(2);

        entity.Property(e => e.createdDate).HasColumnType("datetime");
        entity.Property(e => e.modifiedDate).HasColumnType("datetime");
        entity.Property(e => e.deletedDate).HasColumnType("datetime");
        entity.Property(e => e.approvedDate).HasColumnType("datetime");
    }

    private sealed record AuditRecord(tb_audit_trail Header, List<tb_audit_trail_detail> Details);
}
