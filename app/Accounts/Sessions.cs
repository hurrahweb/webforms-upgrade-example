using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Http.HttpResults;

namespace WebFormsUpgrade.Accounts;

public static class Sessions
{
    private const string StampClaim = "security-stamp";

    public static void Configure(CookieAuthenticationOptions options)
    {
        // browsers accept a name with __Host- only over HTTPS, and only from this exact host
        options.Cookie.Name = "__Host-session";
        options.Cookie.Path = "/";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(2);
        options.SlidingExpiration = true;
        options.LoginPath = "/account/log-in";
        options.AccessDeniedPath = "/access-denied";
        options.ReturnUrlParameter = "returnUrl";
        options.Events.OnValidatePrincipal = async context =>
        {
            Accounts accounts = context.HttpContext.RequestServices.GetRequiredService<Accounts>();
            if (await IsValidAsync(accounts, context.Principal)) return;
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        };
    }

    public static Task StartAsync(HttpContext context, SessionUser user, bool remember)
    {
        Claim[] claims = [new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Name, user.UserName), new(StampClaim, user.SecurityStamp.ToString())];
        return context.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = remember });
    }

    // after a password change the other sessions end, and this one continues
    public static async Task RenewAsync(HttpContext context, SessionUser user)
    {
        AuthenticateResult current = await context.AuthenticateAsync();
        await StartAsync(context, user, current.Properties?.IsPersistent ?? false);
    }

    public static async Task<bool> IsValidAsync(Accounts accounts, ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out Guid id) && Guid.TryParse(principal?.FindFirstValue(StampClaim), out Guid stamp)
        && await accounts.SessionIsValidAsync(id, stamp);

    public static Guid UserId(this ClaimsPrincipal principal) => Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // another site could send a link with its own address here
    public static string LocalUrlOrHome(this HttpContext context, string? url) => url is not null && RedirectHttpResult.IsLocalUrl(url) ? url : "/";

    public static string ClientAddress(this HttpContext context) =>
        context.Connection.RemoteIpAddress is { } address ? (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString() : "";
}

// an open page has no requests to check, so this checks it every minute
public sealed class OpenPageSessionCheck(ILoggerFactory loggers, IServiceScopeFactory scopes) : RevalidatingServerAuthenticationStateProvider(loggers)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken cancel)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        return await Sessions.IsValidAsync(scope.ServiceProvider.GetRequiredService<Accounts>(), state.User);
    }
}
