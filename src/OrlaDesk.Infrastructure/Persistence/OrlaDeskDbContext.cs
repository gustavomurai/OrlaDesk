using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence.Configurations;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class OrlaDeskDbContext(DbContextOptions<OrlaDeskDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketHistoryEntry> TicketHistoryEntries => Set<TicketHistoryEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.Entity<IdentityUserLogin<Guid>>(entity =>
        {
            entity.Property(login => login.LoginProvider).HasMaxLength(128);
            entity.Property(login => login.ProviderKey).HasMaxLength(128);
        });
        modelBuilder.Entity<IdentityUserToken<Guid>>(entity =>
        {
            entity.Property(token => token.LoginProvider).HasMaxLength(128);
            entity.Property(token => token.Name).HasMaxLength(128);
        });
        modelBuilder.ApplyConfiguration(new ApplicationUserConfiguration());
        modelBuilder.ApplyConfiguration(new TicketConfiguration());
        modelBuilder.ApplyConfiguration(new TicketCommentConfiguration());
        modelBuilder.ApplyConfiguration(new TicketHistoryEntryConfiguration());

        modelBuilder.Entity<IdentityRole<Guid>>().HasData(
            CreateRole("9a9fd4cc-a4ac-475f-941d-84bf27215b9c", IdentityRoles.Requester),
            CreateRole("598ec72f-cf70-4cf9-909d-657ab66d7112", IdentityRoles.Agent),
            CreateRole("b6424dab-0a1f-4975-9600-49a9907a925a", IdentityRoles.Admin));
    }

    private static IdentityRole<Guid> CreateRole(string id, string name) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id
    };
}
