using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;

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
            table.HasCheckConstraint("CK_TicketHistoryEntries_Kind", "[Kind] IN (0, 1, 2)");
            table.HasCheckConstraint("CK_TicketHistoryEntries_Priorities", "([PreviousPriority] IS NULL OR [PreviousPriority] IN (0, 1, 2, 3)) AND ([NewPriority] IS NULL OR [NewPriority] IN (0, 1, 2, 3))");
            table.HasCheckConstraint("CK_TicketHistoryEntries_Event", "([Kind] = 0 AND [PreviousStatus] <> [NewStatus] AND [PreviousPriority] IS NULL AND [NewPriority] IS NULL AND [PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NULL) OR ([Kind] = 1 AND [ActorId] IS NOT NULL AND [PreviousStatus] = [NewStatus] AND [PreviousPriority] IS NULL AND [NewPriority] IS NULL AND (([PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NOT NULL) OR ([PreviousAssigneeId] IS NOT NULL AND [NewAssigneeId] IS NULL) OR ([PreviousAssigneeId] IS NOT NULL AND [NewAssigneeId] IS NOT NULL AND [PreviousAssigneeId] <> [NewAssigneeId]))) OR ([Kind] = 2 AND [ActorId] IS NOT NULL AND [PreviousStatus] = [NewStatus] AND [PreviousPriority] IS NOT NULL AND [NewPriority] IS NOT NULL AND [PreviousPriority] <> [NewPriority] AND [PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NULL)");
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();

        builder.Property(entry => entry.TicketId).HasColumnType("uniqueidentifier").IsRequired();
        builder.Property(entry => entry.Sequence).HasColumnType("bigint").IsRequired();
        builder.Property(entry => entry.PreviousStatus).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(entry => entry.NewStatus).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(entry => entry.ChangedAt).HasColumnType("datetimeoffset(7)").HasPrecision(7).IsRequired();
        builder.Property(entry => entry.Kind).HasConversion<int>().HasDefaultValue(TicketHistoryKind.StatusChanged);
        builder.Property(entry => entry.ActorId).HasColumnType("uniqueidentifier");
        builder.Property(entry => entry.PreviousAssigneeId).HasColumnType("uniqueidentifier");
        builder.Property(entry => entry.NewAssigneeId).HasColumnType("uniqueidentifier");
        builder.Property(entry => entry.PreviousPriority).HasConversion<int>();
        builder.Property(entry => entry.NewPriority).HasConversion<int>();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(entry => entry.ActorId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(entry => entry.PreviousAssigneeId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(entry => entry.NewAssigneeId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(entry => new { entry.TicketId, entry.Sequence }).IsUnique();
    }
}
