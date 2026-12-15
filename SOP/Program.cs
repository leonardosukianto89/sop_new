using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Localization;
using SOP.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth.Claims;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using SOP.Api;
using SOPDB;
using SOPDB.Security;
using SOPDB.Seeding;
using SOPDB.Setup;
using SOP.Security;
using SOP.Realtime;
using SOPMODEL.Entities;
using SOPMODEL.Security;

if (args.FirstOrDefault() == "--install-report-browser")
{
    Environment.SetEnvironmentVariable("PLAYWRIGHT_SKIP_BROWSER_GC", "1");
    Environment.ExitCode = Microsoft.Playwright.Program.Main(new[] { "install", "chromium" }.Concat(args.Skip(1)).ToArray());
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(System.Net.IPAddress.Loopback);
    options.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);
    options.ForwardLimit = 1;
});

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile(
        "appsettings.Local.json",
        optional: true,
        reloadOnChange: true);
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

builder.Services.AddSopDatabase(builder.Configuration);
builder.Services.AddScoped<SOP.Services.TransactionAttachments>();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddSingleton<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>, UiStringLocalizer>();
builder.Services.AddSingleton<SOPAPPLICATION.Reporting.IReportTextLocalizer, UiReportTextLocalizer>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Mvc.DataAnnotations.IValidationAttributeAdapterProvider, UiValidationAttributeAdapterProvider>();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options =>
{
    options.Filters.Add<UiMessageLocalizationFilter>();
    UiModelBindingMessages.Configure(options);
});
builder.Services.AddDataProtection();
builder.Services.AddSingleton<IntegrationApiTokenService>();
var googleSso = builder.Configuration
    .GetSection(GoogleSsoOptions.SectionName)
    .Get<GoogleSsoOptions>() ?? new GoogleSsoOptions();
if (googleSso.IsConfigured)
{
    builder.Services.AddAuthentication()
        .AddGoogle(GoogleSsoOptions.Scheme, options =>
        {
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.ClientId = googleSso.ClientId!;
            options.ClientSecret = googleSso.ClientSecret!;
            options.SaveTokens = false;
            options.ClaimActions.MapJsonKey(
                "email_verified", "email_verified");
            options.Events.OnRemoteFailure = context =>
            {
                context.Response.Redirect(
                    "/Account/Login?externalError=GOOGLE_AUTH_FAILED");
                context.HandleResponse();
                return Task.CompletedTask;
            };
        });
}
builder.Services.AddSingleton<ICollaborationStore, InMemoryCollaborationStore>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "SOP.ERP.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.EventsType = typeof(ErpCookieAuthenticationEvents);
});

builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, BcryptPasswordHasher>();
builder.Services.AddSingleton<ILookupNormalizer, ErpLookupNormalizer>();
builder.Services.AddAuthorization(options => PermissionPolicies.Register(options));
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToFolder("/Account");
}).AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en-US", "id"),
    SupportedCultures = [new CultureInfo("en-US")],
    SupportedUICultures = [new CultureInfo("id"), new CultureInfo("en")],
    RequestCultureProviders = [new CookieRequestCultureProvider()],
    ApplyCurrentCultureToResponseHeaders = true
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var db = context.RequestServices.GetRequiredService<SOPDB.Persistence.ApplicationDbContext>();
        await db.ConfigureRecordScopeAsync(context.User, context.RequestAborted);
        if (Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            var language = await db.Users.AsNoTracking().Where(x => x.Id == userId && !x.IsDeleted && x.Status == "Active")
                .Select(x => x.PreferredLanguage).SingleOrDefaultAsync(context.RequestAborted);
            if (language?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true) CultureInfo.CurrentUICulture = new CultureInfo("en");
            else if (language?.StartsWith("id", StringComparison.OrdinalIgnoreCase) == true) CultureInfo.CurrentUICulture = new CultureInfo("id");
            context.Response.Headers.ContentLanguage = CultureInfo.CurrentUICulture.Name;
        }
    }
    await next();
});
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        !IsSetupBypassPath(context.Request.Path))
    {
        var setupWizard = context.RequestServices
            .GetRequiredService<SetupWizardService>();
        if (await setupWizard.IsSetupRequiredAsync(context.RequestAborted))
        {
            context.Response.Redirect("/Setup");
            return;
        }
    }

    await next();
});
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(10)
});
app.Map("/realtime", RealtimeEndpoint.HandleAsync);
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
}).AllowAnonymous();
app.MapHealthChecks("/health/integrations", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("integrations"),
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        Status = report.Status.ToString(),
        Checks = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString())
    }, context.RequestAborted)
}).RequireAuthorization();
app.MapIntegrationApi();
app.MapRazorPages();

await SeedData.InitializeAsync(app.Services, builder.Configuration, app.Environment);
await using (var demoScope = app.Services.CreateAsyncScope())
{
    await DemoReleaseSeedData.EnsureAsync(demoScope.ServiceProvider.GetRequiredService<SOPDB.Persistence.ApplicationDbContext>());
    await DemoRuntimeExamples.EnsureAsync(demoScope.ServiceProvider);
}

app.Run();

static bool IsSetupBypassPath(PathString path) =>
    path.StartsWithSegments("/Setup") ||
    path.StartsWithSegments("/Account") ||
    path.StartsWithSegments("/health") ||
    path.StartsWithSegments("/realtime") ||
    path.StartsWithSegments("/api");

public partial class Program;
