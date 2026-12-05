using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;

namespace OrlaDesk.Api.Security;

public static class OrlaDeskIdentityExtensions
{
    public const string ManageRolesPolicy = "ManageRoles";
    public const string TicketReadPolicy = "TicketRead";
    public const string TicketCreatePolicy = "TicketCreate";
    public const string TicketCommentPolicy = "TicketComment";
    public const string TicketManagePolicy = "TicketManage";
    internal const string AntiforgeryRateLimit = "Antiforgery";
    internal const string RegistrationRateLimit = "Registration";
    internal const string ConfirmationRateLimit = "Confirmation";
    internal const string LoginRateLimit = "Login";

    public static IServiceCollection AddOrlaDeskIdentity(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 15;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.SignIn.RequireConfirmedEmail = true;
        })
        .AddEntityFrameworkStores<OrlaDeskDbContext>()
        .AddDefaultTokenProviders();

        services.AddScoped<IdentityAccounts>();
        services.AddSingleton<IConfirmationEmailSender, SmtpConfirmationEmailSender>();
        services.AddSingleton<ConfirmationEmailQueue>();
        services.AddHostedService(provider => provider.GetRequiredService<ConfirmationEmailQueue>());
        services.AddSingleton<SessionTicketStore>();
        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<SessionTicketStore>((options, store) => options.SessionStore = store);

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-OrlaDesk.Session";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context => SetStatus(context, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => SetStatus(context, StatusCodes.Status403Forbidden);
        });

        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-OrlaDesk.Antiforgery";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.Configure<MvcOptions>(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

        services.AddHttpContextAccessor();
        services.AddScoped<HttpTicketAccessContextProvider>();
        services.AddScoped<ITicketAccessContextProvider>(
            provider => provider.GetRequiredService<HttpTicketAccessContextProvider>());
        services.AddScoped<ITicketCreationContextProvider>(
            provider => provider.GetRequiredService<HttpTicketAccessContextProvider>());
        services.AddScoped<IAuthorizationHandler, TicketReadHandler>();
        services.AddScoped<IAuthorizationHandler, TicketCreateHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ManageRolesPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(IdentityRoles.Admin))
            .AddPolicy(TicketReadPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new TicketReadRequirement()))
            .AddPolicy(TicketCreatePolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new TicketCreateRequirement()))
            .AddPolicy(TicketCommentPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new TicketReadRequirement()))
            .AddPolicy(TicketManagePolicy, policy => policy.RequireAuthenticatedUser()
                .RequireRole(IdentityRoles.Agent, IdentityRoles.Admin).AddRequirements(new TicketReadRequirement()));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AntiforgeryRateLimit, context => LimitByIp(context, 60));
            options.AddPolicy(RegistrationRateLimit, context => LimitByIp(context, 10));
            options.AddPolicy(ConfirmationRateLimit, context => LimitByIp(context, 10));
            options.AddPolicy(LoginRateLimit, context => LimitByIp(context, 20));
        });

        return services;
    }

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static RateLimitPartition<string> LimitByIp(HttpContext context, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(1),
                PermitLimit = limit,
                QueueLimit = 0
            });
}
