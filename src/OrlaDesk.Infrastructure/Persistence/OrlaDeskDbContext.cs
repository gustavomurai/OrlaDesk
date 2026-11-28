using Microsoft.EntityFrameworkCore;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Persistence.Configurations;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class OrlaDeskDbContext(DbContextOptions<OrlaDeskDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketHistoryEntry> TicketHistoryEntries => Set<TicketHistoryEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TicketConfiguration());
        modelBuilder.ApplyConfiguration(new TicketCommentConfiguration());
        modelBuilder.ApplyConfiguration(new TicketHistoryEntryConfiguration());
    }
}
