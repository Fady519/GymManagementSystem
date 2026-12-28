using FluentValidation;
using GymManagementAPI.Infrastructure;
using GymManagementAPI.Infrastructure.Demo;
using GymManagementAPI.Infrastructure.Exports;
using GymManagementAPI.Infrastructure.Payments;
using GymManagementAPI.Hubs;
using Microsoft.Extensions.Options;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.Options;
using GymManagementBLL.Validators.Plans;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.SeedData;
using GymManagementDAL.Entities.Identity;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Serialization;

namespace GymManagementAPI.Extensions
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>DbContext, repositories and unit of work.</summary>
        public static IServiceCollection AddPersistence(this IServiceCollection services)
        {
            // The connection string is resolved lazily from IConfiguration so that
            // integration tests can override it.
            //
            // Pooled DbContexts (GymDbContext has no injected services, so reusing instances is safe): less allocation
            // per request. Database:RetryCount (default 5) retries transient SQL errors of the remote host with back-off,
            // Database:CommandTimeoutSeconds (default 30) stops a runaway query.
            services.AddDbContextPool<GymDbContext>((sp, options) =>
            {
                var configuration = sp.GetRequiredService<IConfiguration>();
                var connectionString = configuration.GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException(
                        "Connection string 'DefaultConnection' is not configured. " +
                        "Set it with: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<value>\"");

                var retries = configuration.GetValue("Database:RetryCount", 5);
                var timeout = configuration.GetValue("Database:CommandTimeoutSeconds", 30);

                GymDbContext.ApplyDefaults(options);
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.CommandTimeout(timeout);
                    if (retries > 0)
                        sql.ExecutionStrategy(dependencies =>
                            new TransactionAwareRetryingExecutionStrategy(dependencies, retries, TimeSpan.FromSeconds(10)));
                });
            });
            services.AddScoped<IUnitOfWork, UnitOfWork>();

            return services;
        }

        /// <summary>Business services and their validators.</summary>
        public static IServiceCollection AddBusinessServices(this IServiceCollection services)
        {
            services.AddSingleton<IClock, SystemClock>();

            services.AddScoped<IPlanService, PlanService>();
            services.AddScoped<ITokenService, TokenService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<ITrainerService, TrainerService>();
            services.AddScoped<IMemberService, MemberService>();
            services.AddScoped<ISessionService, SessionService>();
            services.AddScoped<IBookingService, BookingService>();
            services.AddScoped<IMembershipService, MembershipService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<IExpenseService, ExpenseService>();
            services.AddScoped<IAppEmailService, AppEmailService>();
            services.AddScoped<ICheckInService, CheckInService>();
            services.AddScoped<IAnalyticsService, AnalyticsService>();
            services.AddScoped<IGymSettingsService, GymSettingsService>();
            services.AddScoped<IPublicSiteService, PublicSiteService>();
            services.AddScoped<IAccountService, AccountService>();
            services.AddScoped<MemberRecipients>();
            services.AddScoped<IDocumentService, DocumentService>();
            services.AddScoped<IVisitService, VisitService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<IMembershipReminderService, MembershipReminderService>();
            services.AddScoped<IPaymentRequestService, PaymentRequestService>();
            services.AddScoped<INotificationService, NotificationService>();

            // The page language of the current request (X-UI-Language), for people with no language of their own yet.
            services.AddHttpContextAccessor();
            services.AddScoped<IRequestLanguage, HttpRequestLanguage>();

            // Audit log of sensitive staff actions: rows are added to the same unit of work as the action.
            services.AddScoped<IAuditActorAccessor, HttpAuditActorAccessor>();
            services.AddScoped<IAuditTrail, AuditTrail>();
            services.AddScoped<IAuditLogService, AuditLogService>();

            // Online payments ("Payments:Gateway:Provider"): None (default, off), Fake (demo) or Paymob.
            services.AddOptions<PaymentGatewayOptions>().BindConfiguration(PaymentGatewayOptions.SectionName);
            services.AddOptions<PaymobOptions>().BindConfiguration(PaymobOptions.SectionName);
            services.AddHttpClient<PaymobPaymentGateway>(client => client.Timeout = TimeSpan.FromSeconds(20));
            services.AddScoped<IPaymentGateway>(sp =>
                sp.GetRequiredService<IOptions<PaymentGatewayOptions>>().Value.Provider.ToLowerInvariant() switch
                {
                    "fake" => ActivatorUtilities.CreateInstance<FakePaymentGateway>(sp),
                    "paymob" => sp.GetRequiredService<PaymobPaymentGateway>(),
                    _ => new DisabledPaymentGateway(),
                });

            // Daily membership expiry reminders ("Reminders" section).
            services.AddOptions<ReminderOptions>()
                .BindConfiguration(ReminderOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddHostedService<MembershipReminderHostedService>();

            // The public demo only ("DemoMode"): read-only demo logins, and the demo kept complete and current.
            services.AddOptions<DemoModeOptions>().BindConfiguration(DemoModeOptions.SectionName);
            services.AddHostedService<DemoMaintenanceHostedService>();
            services.AddScoped<ExportService>();

            // The gym's time zone ("Gym" section): what "today" means for check-ins, reports and emails.
            // An unknown time zone id stops the app at startup instead of giving wrong reports later.
            services.AddOptions<GymOptions>()
                .BindConfiguration(GymOptions.SectionName)
                .ValidateDataAnnotations()
                .Validate(o => GymTimeZone.Find(o.TimeZoneId) is not null, "Gym:TimeZoneId is not a known time zone.")
                .ValidateOnStart();
            services.AddSingleton<GymTimeZone>();

            // Excel / CSV limits ("Exports").
            services.AddOptions<ExportOptions>()
                .BindConfiguration(ExportOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // Emails: the "post office" (SMTP via MailKit) + link settings for the email content.
            services.AddSingleton<IEmailSender, SmtpEmailSender>();

            services.AddOptions<SmtpOptions>()
                .BindConfiguration(SmtpOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<EmailOptions>()
                .BindConfiguration(EmailOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // Session, booking and freeze rules are gym settings in the database (editable in the dashboard).
            // They are cached in memory and the cache is cleared whenever an admin saves the settings.
            services.AddSingleton<IGymSettingsCache, GymSettingsCache>();

            // The default "expiring soon" window ("MembershipRules").
            services.AddOptions<MembershipRulesOptions>()
                .BindConfiguration(MembershipRulesOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // Uploaded files go to a local folder; the path is read lazily so tests can change it.
            services.AddSingleton<IFileStorage>(sp => new LocalFileStorage(LocalFileStorage.ResolveRootPath(
                sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IWebHostEnvironment>())));
            services.AddSingleton<IPrivateFileStorage>(sp => new LocalPrivateFileStorage(LocalFileStorage.ResolvePrivateRootPath(
                sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IWebHostEnvironment>())));

            services.AddValidatorsFromAssemblyContaining<CreatePlanRequestValidator>();

            return services;
        }

        public const string HubCorsPolicy = "hub";

        /// <summary>Controllers, error handling, Swagger and health checks.</summary>
        public static IServiceCollection AddApiServices(this IServiceCollection services)
        {
            services
                .AddControllers(options =>
                {
                    // FluentValidation is the single source of validation rules.
                    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                    options.Filters.Add<ValidationFilter>();
                })
                .AddJsonOptions(options =>
                    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            services.AddProblemDetails(options =>
                options.CustomizeProblemDetails = context =>
                {
                    context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
                    context.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);

                    // Empty 401/403/429 responses (from the JWT handler, [Authorize] or the rate limiter)
                    // also get a machine-readable code, like every other error of this API.
                    var code = context.ProblemDetails.Status switch
                    {
                        StatusCodes.Status401Unauthorized => "Auth.Unauthenticated",
                        StatusCodes.Status403Forbidden => "Auth.Forbidden",
                        StatusCodes.Status429TooManyRequests => "RateLimit.Exceeded",
                        _ => null
                    };
                    if (code is not null)
                        context.ProblemDetails.Extensions.TryAdd("code", code);
                });

            services.AddExceptionHandler<GlobalExceptionHandler>();

            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "Gym Management API",
                    Version = "v1",
                    Description = "REST API for managing a gym: plans, members, trainers, sessions, bookings, memberships and payments, "
                        + "QR check-in, analytics and Excel/CSV exports, plus member and trainer portals. "
                        + "Errors use RFC 9457 Problem Details with a machine-readable \"code\"."
                });

                var xmlFile = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
                if (File.Exists(xmlFile))
                    options.IncludeXmlComments(xmlFile);

                // Adds the "Authorize" button: paste the accessToken from /api/auth/login.
                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Paste the accessToken returned by POST /api/auth/login (without the word Bearer).",
                });

                // The lock icon and the 401/403/429 responses are added per endpoint (not globally),
                // so anonymous endpoints like login don't look protected.
                options.OperationFilter<AuthResponsesOperationFilter>();

                // Uses the C# nullable annotations in the schemas: "string" is non-null, "string?" is nullable.
                // The frontend generates its TypeScript types from openapi.json, so this keeps them exact.
                options.SupportNonNullableReferenceTypes();
            });

            // Live staff notifications (SignalR). Keep-alives keep proxies / mobile networks from dropping idle connections.
            services.AddSignalR(options =>
            {
                options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
            });
            services.AddSingleton<IStaffNotifier, StaffNotifier>();

            // CORS only for the hub: the website connects to it straight on the API host (not through the Vercel proxy).
            // Allowed: Email:FrontendBaseUrl + Security:AllowedOrigins. No other endpoint gets CORS.
            services.AddCors();
            services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
                .Configure<IServiceProvider>((options, sp) => options.AddPolicy(HubCorsPolicy, policy => policy
                    .SetIsOriginAllowed(origin => TrustedOrigins.IsTrusted(origin, sp))
                    .AllowAnyHeader()
                    .WithMethods("GET", "POST")
                    .AllowCredentials()));

            services.AddHealthChecks()
                .AddDbContextCheck<GymDbContext>("database");

            return services;
        }

        /// <summary>Applies pending EF Core migrations and seeds reference data, roles and the first SuperAdmin.</summary>
        public static async Task MigrateAndSeedAsync(this WebApplication app)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();

            await db.Database.MigrateAsync();

            var config = app.Configuration;

            // The sample plans and programs (SeedData/*.json) suit a demo. A real gym enters its own, so its server
            // sets Database:SeedReferenceData = false.
            if (config.GetValue("Database:SeedReferenceData", defaultValue: true))
                await GymDbContextSeeding.SeedAsync(db);
            var message = await IdentitySeeding.SeedAsync(
                scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>(),
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
                config["SuperAdmin:Email"],
                config["SuperAdmin:Password"],
                config["SuperAdmin:FullName"] ?? "Super Admin");

            app.Logger.LogInformation("Identity seeding: {Result}", message);
        }

        /// <summary>
        /// One-off command: dotnet run --project GymManagementAPI -- --seed-demo
        /// Brings the database up to date, then adds ~3 months of demo data (see DemoDataSeeding).
        /// </summary>
        public static async Task SeedDemoDataAsync(this WebApplication app)
        {
            await app.MigrateAndSeedAsync();

            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;

            var message = await DemoDataSeeding.SeedAsync(
                services.GetRequiredService<GymDbContext>(),
                services.GetRequiredService<UserManager<ApplicationUser>>(),
                app.Configuration["DemoData:Password"],
                services.GetRequiredService<GymTimeZone>().Zone,
                services.GetRequiredService<IClock>().UtcNow);

            app.Logger.LogInformation("Demo data: {Result}", message);
        }

        /// <summary>
        /// One-off command: dotnet run --project GymManagementAPI -- --seed-demo-extras
        /// (another database: add --ConnectionStrings:DefaultConnection="..." or set ConnectionStrings__DefaultConnection).
        /// Brings the database up to date, then tops up the demo data so every list has ~5+ rows (see DemoDataExtrasSeeding).
        /// Additive and idempotent: a second run adds nothing.
        /// </summary>
        public static async Task SeedDemoDataExtrasAsync(this WebApplication app)
        {
            // Say which database is about to be changed (server + name only, never the full connection string).
            await using (var probe = app.Services.CreateAsyncScope())
            {
                var connection = probe.ServiceProvider.GetRequiredService<GymDbContext>().Database.GetDbConnection();
                app.Logger.LogInformation("Demo data extras: target database {Database} on {Server}", connection.Database, connection.DataSource);
            }

            await app.MigrateAndSeedAsync();

            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;

            var message = await DemoDataExtrasSeeding.SeedAsync(
                services.GetRequiredService<GymDbContext>(),
                services.GetRequiredService<GymTimeZone>().Zone,
                services.GetRequiredService<IClock>().UtcNow);

            app.Logger.LogInformation("Demo data extras: {Result}", message);
        }

        /// <summary>
        /// One-off command for the PUBLIC DEMO only: dotnet run --project GymManagementAPI -- --reset-demo
        /// Refused (exit code 1) unless DemoMode:Enabled is true, so it can never run against a gym's real database.
        /// Removes every person, all the activity and every account except the site's owner (DemoShowcase.ResetAsync),
        /// then seeds the demo again: base data, extras and the showcase (owner login, expenses, part payments).
        /// </summary>
        public static async Task<int> ResetDemoAsync(this WebApplication app)
        {
            if (!app.Configuration.GetValue<bool>("DemoMode:Enabled"))
            {
                app.Logger.LogError("Reset refused: this is not the public demo (DemoMode:Enabled is not true). Nothing was changed.");
                return 1;
            }
            var password = app.Configuration["DemoData:Password"];
            if (string.IsNullOrWhiteSpace(password))
            {
                app.Logger.LogError("Reset refused: set DemoData:Password (the public demo password). Nothing was changed.");
                return 1;
            }

            await using (var probe = app.Services.CreateAsyncScope())
            {
                var connection = probe.ServiceProvider.GetRequiredService<GymDbContext>().Database.GetDbConnection();
                app.Logger.LogInformation("Demo reset: target database {Database} on {Server}", connection.Database, connection.DataSource);
            }

            await app.MigrateAndSeedAsync();

            async Task<string> InScope(Func<IServiceProvider, Task<string>> work)
            {
                await using var scope = app.Services.CreateAsyncScope();
                return await work(scope.ServiceProvider);
            }

            static GymDbContext Db(IServiceProvider s) => s.GetRequiredService<GymDbContext>();
            static UserManager<ApplicationUser> Users(IServiceProvider s) => s.GetRequiredService<UserManager<ApplicationUser>>();
            static TimeZoneInfo Zone(IServiceProvider s) => s.GetRequiredService<GymTimeZone>().Zone;
            static DateTime Now(IServiceProvider s) => s.GetRequiredService<IClock>().UtcNow;

            foreach (var step in new Func<IServiceProvider, Task<string>>[]
            {
                s => DemoShowcase.ResetAsync(Db(s), Users(s)),
                s => DemoDataSeeding.SeedAsync(Db(s), Users(s), password, Zone(s), Now(s)),
                s => DemoDataExtrasSeeding.SeedAsync(Db(s), Zone(s), Now(s)),
                s => DemoShowcase.EnsureAsync(Db(s), Users(s), password, Zone(s), Now(s)),
            })
                app.Logger.LogInformation("{Result}", await InScope(step));

            app.Logger.LogInformation("Demo reset done.");
            return 0;
        }
    }
}
