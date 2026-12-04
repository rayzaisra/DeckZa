using System.Text;

using AspNetCoreRateLimit;

using Hangfire;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

using QuestPDF.Infrastructure;

using Serilog;

using DeckZa.Api.Hubs;
using DeckZa.Api.Services;
using DeckZa.Application.Interfaces;
using DeckZa.Application.Interfaces.Queries;
using DeckZa.Application.Interfaces.Repositories;
using DeckZa.Application.Services;
using DeckZa.Infrastructure;
using DeckZa.Infrastructure.Data;
using DeckZa.Infrastructure.Identity;
using DeckZa.Infrastructure.Options;
using DeckZa.Infrastructure.Queries;
using DeckZa.Infrastructure.Repositories.Auth;
using DeckZa.Infrastructure.Repositories.Management;
using DeckZa.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);
var seedOnly = args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase);
QuestPDF.Settings.License = LicenseType.Community;

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "DeckZa API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Description = "Enter JWT with Bearer prefix",
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
    });
});

var defaultConnection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
var auditConnection = builder.Configuration.GetConnectionString("AuditLogConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:AuditLogConnection is not configured.");

builder.Services.AddDbContext<DeckZaDbContext>(options => options.UseSqlServer(defaultConnection));
builder.Services.AddDbContext<AuditLogDbContext>(options => options.UseSqlServer(auditConnection));

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IUmUserAppRepository, UmUserAppRepository>();
builder.Services.AddScoped<IUmUserGroupRepository, UmUserGroupRepository>();
builder.Services.AddScoped<IUmUserAppFlagRepository, UmUserAppFlagRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IMenuManagementService, MenuManagementService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<IGroupManagementService, GroupManagementService>();
builder.Services.AddScoped<IRoleManagementService, RoleManagementService>();
builder.Services.AddScoped<IGroupQueryService, GroupQueryService>();
builder.Services.AddScoped<IRoleQueryService, RoleQueryService>();
builder.Services.AddScoped<IUserQueryService, UserQueryService>();
builder.Services.AddScoped<IMenuQueryService, MenuQueryService>();
builder.Services.AddScoped<IScreenMenuQueryService, ScreenMenuQueryService>();
builder.Services.AddScoped<IApprovalQueryService, ApprovalQueryService>();
builder.Services.AddScoped<INotificationQueryService, NotificationQueryService>();
builder.Services.AddScoped<IEmailProviderQueryService, EmailProviderQueryService>();
builder.Services.AddScoped<IRfDefaultValueRepository, RfDefaultValueRepository>();
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<ITaskHistoryRepository, TaskHistoryRepository>();
builder.Services.AddScoped<ITaskQueryService, TaskQueryService>();
builder.Services.AddScoped<ITaskReferenceQueryService, TaskReferenceQueryService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<ITaskImportService, TaskImportService>();
builder.Services.AddScoped<IReportQueryService, ReportQueryService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IParameterStagingService, ParameterStagingService>();
builder.Services.AddScoped<IApprovalService, ApprovalService>();
builder.Services.AddScoped<IParameterEngineService, ParameterEngineService>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IDynamicEngineService, DynamicEngineService>();
builder.Services.AddScoped<IScreenMenuEditorService, ScreenMenuEditorService>();
builder.Services.AddScoped<IUserSessionNotifier, UserSessionNotifier>();
builder.Services.AddScoped<IErrorLogService, ErrorLogService>();
builder.Services.AddScoped<IBillingSettingsService, BillingSettingsService>();
builder.Services.AddScoped<IPlanService, PlanService>();
builder.Services.AddScoped<IPlanQueryService, PlanQueryService>();
builder.Services.AddScoped<IMasterDataService, MasterDataService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IInvoiceRenderer, InvoicePdfRenderer>();
builder.Services.Configure<ApiActivityLogOptions>(
    builder.Configuration.GetSection(ApiActivityLogOptions.SectionName));
builder.Services.AddSingleton<ApiActivityLogQueue>();
builder.Services.AddSingleton<IApiActivityLogQueue>(
    services => services.GetRequiredService<ApiActivityLogQueue>());
builder.Services.AddHostedService<ApiActivityLogWriter>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.Configure<GoogleAuthOptions>(builder.Configuration.GetSection(GoogleAuthOptions.SectionName));
builder.Services.AddHttpClient();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();
builder.Services.AddScoped<IEmailProviderService, EmailProviderService>();
builder.Services.AddScoped<IDashboardWidgetService, DashboardWidgetService>();
builder.Services.AddScoped<EmailOutboxProcessor>();
builder.Services.AddScoped<INotificationPusher, SignalRNotificationPusher>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IEmailDispatchService, EmailDispatchService>();
builder.Services.AddScoped<IExportJobRepository, ExportJobRepository>();
builder.Services.AddScoped<IExportJobTrackingService, ExportJobTrackingService>();
builder.Services.AddScoped<IActivityRetentionService, ActivityRetentionService>();
builder.Services.AddScoped<IEntitlementAuditLogger, EntitlementAuditLogger>();
    builder.Services.AddScoped<IUserAuditQueryService, UserAuditQueryService>();
    builder.Services.AddScoped<IAbuseWatchQueryService, AbuseWatchQueryService>();
builder.Services.AddScoped<ApiActivityCleanupJob>();
builder.Services.AddScoped<ExportCleanupJob>();
builder.Services.AddScoped<IEntitlementEnforcementService, EntitlementEnforcementService>();
builder.Services.AddScoped<SubscriptionExpiryJob>();
builder.Services.AddScoped<SubscriptionReminderJob>();
builder.Services.AddScoped<PdfExportJob>();
builder.Services.AddScoped<ManagementExportJob>();
builder.Services.AddScoped<ReportExportJob>();
builder.Services.AddScoped<IDropDownService, DropDownQueryService>();
builder.Services.AddScoped<IJWTService, JwtTokenService>();
builder.Services.AddScoped<IPasswordHasherService, PasswordHasherService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret is not configured.");
var jwtSecretBytes = Encoding.UTF8.GetByteCount(jwtSecret);
if (jwtSecretBytes < 64)
{
    throw new InvalidOperationException(
        $"Jwt:Secret must be at least 64 bytes (512 bits) for HS512; configured value is {jwtSecretBytes} bytes. "
        + "Generate a new secret with at least 64 random bytes.");
}

var jwtKey = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKey),
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
builder.Services.Configure<IpRateLimitOptions>(builder.Configuration.GetSection("IpRateLimiting"));
builder.Services.Configure<ClientRateLimitOptions>(builder.Configuration.GetSection("ClientRateLimiting"));
builder.Services.AddInMemoryRateLimiting();
// TASK3-008 §4b: middleware ClientUserIdMiddleware menimpa X-ClientId dengan user_id
// sehingga client rate limit berlaku per user, bukan per IP.
builder.Services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();

builder.Services.AddHangfire(config => config.UseSqlServerStorage(defaultConnection));
builder.Services.AddHangfireServer();

// TASK3-012: validasi fail-fast idle timeout.
var idleTimeoutMinutes = builder.Configuration.GetValue<int?>("Jwt:IdleTimeoutMinutes") ?? 0;
if (idleTimeoutMinutes <= 0)
{
    throw new InvalidOperationException(
        "Jwt:IdleTimeoutMinutes must be configured with a value greater than 0.");
}

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();

// TASK3-012 (S5a): production tidak boleh fail-open — gagal cepat saat startup.
if (!builder.Environment.IsDevelopment() && allowedOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins must be configured in production.");
}
builder.Services.AddCors(options =>
{
    options.AddPolicy("AppClient", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy
                .SetIsOriginAllowed(origin =>
                {
                    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                    {
                        return false;
                    }

                    return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                        || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                        || uri.Host.Equals("::1", StringComparison.OrdinalIgnoreCase);
                })
                .AllowCredentials()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowCredentials().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            // TASK3-012 (S5a): production tidak fail-open ke AllowAnyOrigin.
            throw new InvalidOperationException(
                "Cors:AllowedOrigins must be configured in production; refusing to allow any origin.");
        }
    });
});

var app = builder.Build();

EnsureWritableTempPath(app.Environment);

if (app.Environment.IsDevelopment() || seedOnly)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<DeckZaDbContext>();
    var auditDb = services.GetRequiredService<AuditLogDbContext>();

    await db.Database.MigrateAsync();
    await auditDb.Database.MigrateAsync();
    await SynonymSeeder.EnsureAsync(db, auditConnection);

    var seedEnabled = bool.TryParse(builder.Configuration["Seed:Enabled"], out var enabled) && enabled;
    if (seedEnabled)
    {
        var passwordHasher = services.GetRequiredService<IPasswordHasherService>();
        await DbInitializer.SeedAsync(
            db,
            passwordHasher,
            builder.Configuration["Seed:AdminUser"] ?? "admin",
            builder.Configuration["Seed:AdminPassword"] ?? "ChangeMe#12345",
            builder.Configuration["Seed:AdminName"] ?? "Administrator",
            builder.Configuration["Seed:AdminEmail"] ?? "admin@example.com");
    }

    if (seedOnly)
    {
        return;
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseHttpsRedirection();
app.UseRouting();
app.UseCors("AppClient");
app.UseAuthentication();
app.UseMiddleware<ApiActivityMiddleware>();
app.UseMiddleware<ClientUserIdMiddleware>();
app.UseIpRateLimiting();
app.UseClientRateLimiting();
app.UseMiddleware<ActiveSessionMiddleware>();
app.UseAuthorization();
app.UseWebSockets();

if (app.Environment.IsDevelopment())
{
    app.UseHangfireDashboard();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapHub<UserHub>("/userHub");
app.MapControllers();
var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
recurringJobs.AddOrUpdate<EmailOutboxProcessor>(
    "email-outbox",
    job => job.ProcessPendingAsync(),
    "*/1 * * * *");
recurringJobs.AddOrUpdate<ExportCleanupJob>(
    "export-cleanup",
    job => job.CleanupExpiredAsync(),
    "0 3 * * *");

// TASK3-005: penegakan expiry & pengingat perpanjangan (harian).
recurringJobs.AddOrUpdate<SubscriptionExpiryJob>(
    "subscription-expiry",
    job => job.ExpireAsync(),
    "0 1 * * *");
recurringJobs.AddOrUpdate<SubscriptionReminderJob>(
    "subscription-reminder",
    job => job.RemindAsync(),
    "0 2 * * *");

// TASK3-009 §0: retensi tb_log_activity (ABUSE_RTND hari).
recurringJobs.AddOrUpdate<ApiActivityCleanupJob>(
    "api-activity-cleanup",
    job => job.CleanupAsync(),
    "0 15 2 * * *");
app.Run();
static void EnsureWritableTempPath(IWebHostEnvironment environment)
{
    try
    {
        var probe = Path.GetTempFileName();
        File.Delete(probe);
        return;
    }
    catch
    {
        // The default system temp is not writable (restricted environment).
        // OpenXML (used by ClosedXML) requires a writable temp directory.
        var fallback = Path.Combine(environment.ContentRootPath, "tmp");
        Directory.CreateDirectory(fallback);
        Environment.SetEnvironmentVariable("TMP", fallback);
        Environment.SetEnvironmentVariable("TEMP", fallback);
        Environment.SetEnvironmentVariable("TMPDIR", fallback);
    }
}

public partial class Program
{
}
