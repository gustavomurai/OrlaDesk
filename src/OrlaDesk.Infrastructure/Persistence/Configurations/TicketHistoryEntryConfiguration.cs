using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence.Configurations;

internal sealed class TicketHistoryEntryConfiguration : IEntityTypeConfiguration<TicketHistoryEntry>
{
    public void Configure(EntityTypeBuilder<TicketHistoryEntry> builder)
    {
        builder.ToTable("TicketHistoryEntries", "dbo", table =>
        {
            table.HasCheckConstraint("CK_TicketHistoryEntries_PreviousStatus", "[PreviousStatus] IN (0, 1, 2, 3)");
            table.HasCheckConstraint("CK_TicketHistoryEntries_NewStatus", "[NewStatus] IN (0, 1, 2, 3)");
            table.HasCheckConstraint("CK_TicketHistoryEntries_Sequence", "[Sequence] > 0");
            table.HasCheckConstraint("CK_TicketHistoryEntries_Utc", "DATEPART(TZOFFSET, [ChangedAt]) = 0");
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();

        builder.Property(entry => entry.TicketId).HasColumnType("uniqueidentifier").IsRequired();
        builder.Property(entry => entry.Sequence).HasColumnType("bigint").IsRequired();
        builder.Property(entry => entry.PreviousStatus).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(entry => entry.NewStatus).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(entry => entry.ChangedAt).HasColumnType("datetimeoffset(7)").HasPrecision(7).IsRequired();

        builder.HasIndex(entry => new { entry.TicketId, entry.Sequence }).IsUnique();
    }
}
