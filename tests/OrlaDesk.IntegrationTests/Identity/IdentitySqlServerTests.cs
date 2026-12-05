using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Api.Security;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Identity;

[Trait("Category", "SqlServerPhysical")]
[Collection(SqlServerPhysicalCollection.Name)]
public sealed class IdentitySqlServerTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [SqlServerFact]
    public async Task UpgradesExistingInitialSchemaAndSeedsRolesWithoutAccounts()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output, "20261128220427_InitialCreate");
        await using (var previous = database.CreateContext())
        {
            Assert.EndsWith("_InitialCreate", Assert.Single(await previous.Database.GetAppliedMigrationsAsync()));
            Assert.Collection(await previous.Database.GetPendingMigrationsAsync(),
                migration => Assert.EndsWith("_AddIdentity", migration),
                migration => Assert.EndsWith("_AddTicketOperationsHistory", migration));
            await previous.Database.MigrateAsync();
        }

        await using var read = database.CreateContext();
        Assert.Empty(await read.Database.GetPendingMigrationsAsync());
        Assert.False(read.Database.HasPendingModelChanges());
        Assert.Empty(await read.Users.ToListAsync());
        Assert.Equal(new[] { IdentityRoles.Admin, IdentityRoles.Agent, IdentityRoles.Requester },
            await read.Roles.OrderBy(role => role.Name).Select(role => role.Name).ToArrayAsync());
    }

    [SqlServerFact]
    public async Task UpgradeWithLegacyTicketsFailsBeforeChangingTheDatabase()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output, "20261128220427_InitialCreate");
        var requesterId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        await using (var previous = database.CreateContext())
        {
            await previous.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO dbo.Tickets (Id, Title, Description, Priority, RequesterId, Status,
                    CreatedAt, UpdatedAt, LastHistorySequence)
                VALUES ({ticketId}, N'Chamado fictício', N'Chamado anterior à identidade.',
                    1, {requesterId}, 0, {OpenedAt}, {OpenedAt}, 0)
                """);
            var error = await Assert.ThrowsAsync<SqlException>(() => previous.Database.MigrateAsync());
            Assert.Equal(51000, error.Number);
        }

        await using var read = database.CreateContext();
        Assert.EndsWith("_InitialCreate", Assert.Single(await read.Database.GetAppliedMigrationsAsync()));
        Assert.Collection(await read.Database.GetPendingMigrationsAsync(),
            migration => Assert.EndsWith("_AddIdentity", migration),
            migration => Assert.EndsWith("_AddTicketOperationsHistory", migration));
        Assert.False(await read.Database.SqlQuery<bool>(
            $"SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL THEN 0 ELSE 1 END AS bit) AS [Value]")
            .SingleAsync());
        var ticket = await read.Tickets.SingleAsync();
        Assert.Equal(ticketId, ticket.Id);
        Assert.Equal(requesterId, ticket.RequesterId);
        Assert.Equal(TicketStatus.Open, ticket.Status);
    }

    [SqlServerFact]
    public async Task IdentityEnforcesPasswordEmailLockoutAndRolePolicy()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var services = new ServiceCollection();
        services.AddLogging().AddScoped(_ => database.CreateContext()).AddOrlaDeskIdentity();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var claims = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var secret = Guid.NewGuid().ToString("N");
        var requester = NewUser("requester");

        var weak = await users.CreateAsync(requester, "short");
        Assert.Contains(weak.Errors, error => error.Code == nameof(IdentityErrorDescriber.PasswordTooShort));
        Assert.True((await users.CreateAsync(requester, secret)).Succeeded);
        Assert.NotEqual(Guid.Empty, requester.Id);
        Assert.NotNull(requester.PasswordHash);
        Assert.NotEqual(secret, requester.PasswordHash);
        Assert.Empty(await users.GetRolesAsync(requester));
        Assert.False((await signIn.CheckPasswordSignInAsync(requester, secret, lockoutOnFailure: true)).Succeeded);

        var duplicate = NewUser("duplicate");
        duplicate.Email = requester.Email!.ToUpperInvariant();
        var rejected = await users.CreateAsync(duplicate, secret);
        Assert.Contains(rejected.Errors, error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail));

        Assert.True((await users.AddToRoleAsync(requester, IdentityRoles.Requester)).Succeeded);
        var requesterPrincipal = await claims.CreateAsync(requester);
        Assert.False(requesterPrincipal.IsInRole(IdentityRoles.Admin));
        Assert.False((await authorization.AuthorizeAsync(
            requesterPrincipal, OrlaDeskIdentityExtensions.ManageRolesPolicy)).Succeeded);

        requester.EmailConfirmed = true;
        Assert.True((await users.UpdateAsync(requester)).Succeeded);
        Assert.True((await signIn.CheckPasswordSignInAsync(requester, secret, lockoutOnFailure: true)).Succeeded);
        var invalid = Guid.NewGuid().ToString("N");
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var failure = await signIn.CheckPasswordSignInAsync(requester, invalid, lockoutOnFailure: true);
            Assert.False(failure.Succeeded);
            Assert.False(failure.IsLockedOut);
        }

        Assert.True((await signIn.CheckPasswordSignInAsync(requester, invalid, lockoutOnFailure: true)).IsLockedOut);
        Assert.True((await signIn.CheckPasswordSignInAsync(requester, secret, lockoutOnFailure: true)).IsLockedOut);
    }

    [SqlServerFact]
    public async Task SqlServerEnforcesNormalizedEmailUniquenessAndProtectsReferencedUsers()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        Guid ticketId;
        Guid commentId;
        var requester = NewUser("requester");
        var agent = NewUser("agent");
        var author = NewUser("author");
        await using (var write = database.CreateContext())
        {
            foreach (var user in new[] { requester, agent, author })
            {
                user.Id = Guid.NewGuid();
                user.NormalizedEmail = user.Email!.ToUpperInvariant();
                user.NormalizedUserName = user.UserName!.ToUpperInvariant();
            }

            var ticket = new Ticket("Falha de acesso", "Chamado de exemplo do teste físico.",
                TicketPriority.Medium, requester.Id, OpenedAt, agent.Id);
            var comment = new TicketComment(ticket.Id, author.Id, "Comentário fictício.", OpenedAt);
            ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt);
            write.AddRange(requester, agent, author, ticket, comment);
            await write.SaveChangesAsync();
            ticketId = ticket.Id;
            commentId = comment.Id;

            var duplicateId = Guid.NewGuid();
            var duplicate = await Assert.ThrowsAsync<SqlException>(() => write.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO dbo.AspNetUsers
                    (Id, Email, NormalizedEmail, EmailConfirmed, PhoneNumberConfirmed,
                     TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ({duplicateId}, {requester.Email}, {requester.NormalizedEmail}, 0, 0, 0, 0, 0)
                """));
            Assert.Equal(2601, duplicate.Number);
            Assert.Contains("EmailIndex", duplicate.Message);

            await AssertForeignKeyAsync(write, "FK_Tickets_AspNetUsers_RequesterId",
                $"DELETE FROM dbo.AspNetUsers WHERE Id = {requester.Id}");
            await AssertForeignKeyAsync(write, "FK_Tickets_AspNetUsers_AssigneeId",
                $"DELETE FROM dbo.AspNetUsers WHERE Id = {agent.Id}");
            await AssertForeignKeyAsync(write, "FK_TicketComments_AspNetUsers_AuthorId",
                $"DELETE FROM dbo.AspNetUsers WHERE Id = {author.Id}");

            var missing = Guid.NewGuid();
            await AssertForeignKeyAsync(write, "FK_Tickets_AspNetUsers_RequesterId",
                $"UPDATE dbo.Tickets SET RequesterId = {missing} WHERE Id = {ticketId}");
            await AssertForeignKeyAsync(write, "FK_Tickets_AspNetUsers_AssigneeId",
                $"UPDATE dbo.Tickets SET AssigneeId = {missing} WHERE Id = {ticketId}");
            await AssertForeignKeyAsync(write, "FK_TicketComments_AspNetUsers_AuthorId",
                $"UPDATE dbo.TicketComments SET AuthorId = {missing} WHERE Id = {commentId}");
        }

        await using var read = database.CreateContext();
        Assert.Equal(3, await read.Users.CountAsync());
        var saved = await read.Tickets.Include(ticket => ticket.History).SingleAsync();
        Assert.Equal(requester.Id, saved.RequesterId);
        Assert.Equal(agent.Id, saved.AssigneeId);
        Assert.Single(saved.History);
        Assert.Equal(author.Id, (await read.TicketComments.SingleAsync()).AuthorId);
    }

    private static ApplicationUser NewUser(string name) => new()
    {
        UserName = $"{name}@example.invalid",
        Email = $"{name}@example.invalid"
    };

    private static async Task AssertForeignKeyAsync(OrlaDeskDbContext db, string constraint, FormattableString sql)
    {
        var exception = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(sql));
        Assert.Equal(547, exception.Number);
        Assert.Contains(constraint, exception.Message);
    }
}
