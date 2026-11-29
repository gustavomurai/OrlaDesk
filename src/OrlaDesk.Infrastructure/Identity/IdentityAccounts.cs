using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrlaDesk.Infrastructure.Persistence;

namespace OrlaDesk.Infrastructure.Identity;

public sealed class IdentityAccounts(UserManager<ApplicationUser> users, OrlaDeskDbContext db)
{
    public async Task<ApplicationUser?> RegisterRequesterAsync(string email, string password, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockPendingAccountAsync(email, cancellationToken);
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            var verified = await CheckPendingPasswordAsync(existing, password);
            await transaction.CommitAsync(cancellationToken);
            return verified ? existing : null;
        }

        var user = new ApplicationUser { Email = email, UserName = Guid.NewGuid().ToString("N") };
        try
        {
            var result = await users.CreateAsync(user, password);
            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            {
                return null;
            }

            EnsureSucceeded(result);
            EnsureSucceeded(await users.AddToRoleAsync(user, IdentityRoles.Requester));
            await transaction.CommitAsync(cancellationToken);
            return user;
        }
        catch (DbUpdateException error) when (
            error.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains("EmailIndex", StringComparison.Ordinal))
        {
            return null;
        }
    }

    public async Task<bool> ConfirmEmailAsync(Guid userId, string token, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user?.Email is not string email)
        {
            PadPasswordCheck(password);
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockPendingAccountAsync(email, cancellationToken);
        var entry = db.Entry(user);
        await entry.ReloadAsync(cancellationToken);
        if (entry.State == EntityState.Detached || user.EmailConfirmed
            || !await users.VerifyUserTokenAsync(user, users.Options.Tokens.EmailConfirmationTokenProvider,
                UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token))
        {
            PadPasswordCheck(password);
            return false;
        }

        var confirmed = await CheckPendingPasswordAsync(user, password)
            && (await users.ConfirmEmailAsync(user, token)).Succeeded;
        await transaction.CommitAsync(cancellationToken);
        return confirmed;
    }

    public async Task<bool> ProvisionFirstAdminAsync(string email, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("OrlaDesk.FirstAdmin", cancellationToken);

        if ((await users.GetUsersInRoleAsync(IdentityRoles.Admin)).Count != 0)
        {
            return false;
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null || !user.EmailConfirmed || !await users.IsInRoleAsync(user, IdentityRoles.Requester))
        {
            return false;
        }

        EnsureSucceeded(await users.AddToRoleAsync(user, IdentityRoles.Admin));
        EnsureSucceeded(await users.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<bool> CheckPendingPasswordAsync(ApplicationUser user, string password)
    {
        // SignInManager rejects unconfirmed accounts before reaching its password and lockout checks.
        if (user.EmailConfirmed || await users.IsLockedOutAsync(user))
        {
            PadPasswordCheck(password);
            return false;
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            return false;
        }

        return (await users.ResetAccessFailedCountAsync(user)).Succeeded;
    }

    private void PadPasswordCheck(string password) => users.PasswordHasher.HashPassword(new ApplicationUser(), password);

    private Task LockPendingAccountAsync(string email, CancellationToken cancellationToken)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(users.NormalizeEmail(email)!)));
        return LockAsync($"OrlaDesk.PendingAccount.{key}", cancellationToken);
    }

    private Task LockAsync(string resource, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = {resource},
                 @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 51010, 'Could not acquire the identity operation lock.', 1;
            """, cancellationToken);

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("The requested identity operation could not be completed.");
        }
    }
}
