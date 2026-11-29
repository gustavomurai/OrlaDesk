using System.Net.Mail;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using OrlaDesk.Api.Security;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[RequestSizeLimit(16 * 1024)]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IdentityAccounts accounts,
    ConfirmationEmailQueue emailQueue,
    IAntiforgery antiforgery,
    IOptions<AntiforgeryOptions> antiforgeryOptions) : ControllerBase
{
    [AllowAnonymous, HttpGet("antiforgery")]
    [EnableRateLimiting(OrlaDeskIdentityExtensions.AntiforgeryRateLimit)]
    public ActionResult<AntiforgeryResponse> GetAntiforgeryToken() =>
        new AntiforgeryResponse(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);

    [AllowAnonymous, HttpPost("register")]
    [EnableRateLimiting(OrlaDeskIdentityExtensions.RegistrationRateLimit)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (!MailAddress.TryCreate(request.Email, out var address) || address.Address != request.Email)
        {
            ModelState.AddModelError(nameof(request.Email), "A single email address is required.");
            return ValidationProblem(ModelState);
        }

        if (!emailQueue.IsAvailable)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Registration is unavailable.");
        }

        var user = await accounts.RegisterRequesterAsync(request.Email, request.Password, cancellationToken);
        if (user is not null)
        {
            var token = await users.GenerateEmailConfirmationTokenAsync(user);
            emailQueue.Enqueue(new ConfirmationMessage(user.Email!, user.Id, token));
        }

        return Accepted();
    }

    [AllowAnonymous, HttpPost("confirm-email")]
    [EnableRateLimiting(OrlaDeskIdentityExtensions.ConfirmationRateLimit)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        if (await accounts.ConfirmEmailAsync(request.UserId, request.Token, request.Password, cancellationToken))
        {
            return NoContent();
        }

        return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Email confirmation is invalid.");
    }

    [AllowAnonymous, HttpPost("login")]
    [EnableRateLimiting(OrlaDeskIdentityExtensions.LoginRateLimit)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "A session is already active.");
        }

        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !user.EmailConfirmed || await users.IsLockedOutAsync(user))
        {
            PadPasswordCheck(request.Password);
        }
        else
        {
            try
            {
                if ((await signIn.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true)).Succeeded)
                {
                    ClearAntiforgeryCookie();
                    return NoContent();
                }
            }
            catch (SessionCapacityException)
            {
                return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Session is unavailable.");
            }
        }

        return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign-in failed.");
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        ClearAntiforgeryCookie();
        return NoContent();
    }

    [HttpGet("session")]
    public async Task<ActionResult<SessionResponse>> GetSession()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            await signIn.SignOutAsync();
            ClearAntiforgeryCookie();
            return Unauthorized();
        }

        var roles = User.FindAll(users.Options.ClaimsIdentity.RoleClaimType)
            .Select(claim => claim.Value).Order(StringComparer.Ordinal).ToArray();
        return new SessionResponse(user.Id, user.Email!, roles);
    }

    private void PadPasswordCheck(string password) => users.PasswordHasher.HashPassword(new ApplicationUser(), password);

    private void ClearAntiforgeryCookie()
    {
        var cookie = antiforgeryOptions.Value.Cookie;
        Response.Cookies.Delete(cookie.Name!, cookie.Build(HttpContext));
    }
}
