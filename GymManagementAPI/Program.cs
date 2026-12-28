using GymManagementAPI.Extensions;
using GymManagementAPI.Hubs;
using GymManagementAPI.Infrastructure;
using GymManagementAPI.Infrastructure.Demo;
using GymManagementAPI.Infrastructure.Import;
using GymManagementBLL.Options;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Serilog;

// The one-off command flags have no value, so they are kept out of the configuration: otherwise
// "--seed-demo-extras --ConnectionStrings:DefaultConnection=..." would read the next argument as the flag's value
// and silently use the default database.
string[] oneOffCommands = ["--seed-demo", "--seed-demo-extras", "--migrate", "--reset-demo"];
// The member import takes a file path (and options): see ImportCommand.
var (importCommand, configArgs) = ImportCommand.Parse(args);
var builder = WebApplication.CreateBuilder(configArgs.Where(a => !oneOffCommands.Contains(a)).ToArray());

// Don't tell attackers which web server we run ("Server: Kestrel").
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// Logging: Serilog reads its sinks/levels from the "Serilog" section of appsettings.
builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services
    .AddPersistence()
    .AddBusinessServices()
    .AddAuth()
    .AddApiServices()
    .AddPerformance();

// Several instances behind a load balancer (Redis backplane, shared output cache, settings sync); off by default.
builder.Services.AddScaleOut(builder.Configuration);

var app = builder.Build();

// Production refuses to start with a sample JWT key or a fake payment gateway (listed in one error).
ProductionSafetyChecks.Validate(app.Configuration, app.Environment);

// One-off command (doesn't start the web server): dotnet run --project GymManagementAPI -- --seed-demo
if (args.Contains("--seed-demo"))
{
    await app.SeedDemoDataAsync();
    return;
}

// One-off command: brings the database up to date (migrations + reference data + roles + the first SuperAdmin), then
// exits. For a host that doesn't migrate at start-up (Database:MigrateOnStartup = false): run it from a PC with the
// host's settings before deploying a version with new migrations. dotnet run --project GymManagementAPI -- --migrate
if (args.Contains("--migrate"))
{
    await app.MigrateAndSeedAsync();
    app.Logger.LogInformation("Database is up to date.");
    return;
}

// One-off command: tops up an existing demo database so every list has ~5+ rows (additive, safe to re-run).
// dotnet run --project GymManagementAPI -- --seed-demo-extras [--ConnectionStrings:DefaultConnection="..."]
if (args.Contains("--seed-demo-extras"))
{
    await app.SeedDemoDataExtrasAsync();
    return;
}

// One-off command, ONLY for the public demo (refused unless DemoMode:Enabled is true): deletes every person, the
// activity and every account except the site's owner, then seeds fresh demo data (base + extras + showcase).
// dotnet run --project GymManagementAPI -- --reset-demo [--ConnectionStrings:DefaultConnection="..."]
if (args.Contains("--reset-demo"))
{
    Environment.ExitCode = await app.ResetDemoAsync();
    return;
}

// One-off command: import the gym's members from Excel / CSV (dry run unless --commit). See ImportCommand.
if (importCommand is not null)
{
    Environment.ExitCode = await app.RunImportCommandAsync(importCommand);
    return;
}

// ---- HTTP pipeline (order matters) ----

// In production the browser talks to the Next.js server (Vercel), and Next.js forwards /api to us.
// So every request arrives from Vercel's IP, and the per-IP login rate limit would be shared by ALL
// visitors. The proxy sends the real client IP in X-Forwarded-For (and "https" in X-Forwarded-Proto);
// reading them must be FIRST, so the rate limiter, the logs and HTTPS redirection see the real values.
// It is off by default: without a proxy in front, anybody could fake these headers.
if (app.Configuration.GetValue<bool>("ReverseProxy:TrustForwardedHeaders"))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1,   // only the last hop (the address the proxy added)
    };
    // By default only localhost proxies are trusted; Vercel's IPs are not fixed, so trust any.
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseResponseCompressionExceptSecrets();   // Brotli / gzip JSON (not the auth endpoints: tokens)

// "Hosting:HttpsRedirection" = false is for a host that has no HTTPS certificate yet:
// redirecting to https there would break every request.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    if (app.Configuration.GetValue("Hosting:HttpsRedirection", defaultValue: true))
        app.UseHttpsRedirection();
}

// Swagger (API documentation + test page): "Swagger:Enabled" switches it on or off.
// Default: on everywhere except Production, so a client's live API doesn't publish its documentation.
// It only describes the endpoints; calling them still needs a valid token.
if (app.Configuration.GetValue<bool?>("Swagger:Enabled") ?? !app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "Gym Management API");
}

// Uploaded photos: /uploads/members/{guid}.jpg is read straight from the uploads folder.
// Only the image types the API itself writes are served (anything else in the folder is a 404), never as a
// page: SecurityHeadersMiddleware adds "nosniff" + a CSP without scripts, and the sandbox below makes even an
// opened image a dead end. Payment proofs are NOT here: they live in a private folder served by an endpoint.
var uploadsPath = LocalFileStorage.ResolveRootPath(app.Configuration, app.Environment);
Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = LocalFileStorage.RequestPath,
    ContentTypeProvider = LocalFileStorage.ImageContentTypes(),
    ServeUnknownFileTypes = false,
    OnPrepareResponse = context =>
    {
        var headers = context.Context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        // File names are random and never reused (a replaced photo / logo gets a new name), so browsers and CDNs
        // may keep them for good.
        headers.CacheControl = "public, max-age=2592000, immutable";
    },
});

app.UseCors();             // only the hub has a CORS policy (RequireCors below); everything else stays same-origin
app.UseAuthentication();   // who are you? (reads the JWT)
app.UseMiddleware<DemoReadOnlyMiddleware>();             // the public demo: demo logins can look, not change
app.UseMiddleware<PasswordChangeRequiredMiddleware>();   // temporary password => only "change it" is allowed
app.UseAuthorization();    // are you allowed? (roles / policies)
app.UseRateLimiter();
app.UseOutputCache();      // public landing-page data, see PublicCache

app.MapControllers();
app.MapHub<NotificationsHub>(NotificationsHub.Path).RequireCors(ServiceCollectionExtensions.HubCorsPolicy);
app.MapHealthChecks("/health").AllowAnonymous();

// Someone opening the API's own address in a browser goes to the website instead of seeing a raw 401.
app.MapGet("/", (IOptions<EmailOptions> email) =>
        Uri.TryCreate(email.Value.FrontendBaseUrl, UriKind.Absolute, out var site) &&
        (site.Scheme == Uri.UriSchemeHttps || site.Scheme == Uri.UriSchemeHttp)
            ? Results.Redirect(site.ToString())
            : Results.Json(new { name = "Gym Management API", status = "ok" }))
    .AllowAnonymous()
    .ExcludeFromDescription();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    await app.MigrateAndSeedAsync();

await app.RunAsync();

/// <summary>Exposed so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
