using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.Infrastructure.Persistence.Configurations;

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Tickets_Status", "[Status] IN (0, 1, 2, 3)");
            table.HasCheckConstraint("CK_Tickets_Priority", "[Priority] IN (0, 1, 2, 3)");
            table.HasCheckConstraint("CK_Tickets_LastHistorySequence", "[LastHistorySequence] >= 0");
            table.HasCheckConstraint("CK_Tickets_Chronology", "[UpdatedAt] >= [CreatedAt]");
            table.HasCheckConstraint("CK_Tickets_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0");
        });
        builder.HasKey(ticket => ticket.Id);
        builder.Property(ticket => ticket.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();

        builder.Property(ticket => ticket.Title).IsRequired().IsUnicode().HasMaxLength(Ticket.TitleMaxLength);
        builder.Property(ticket => ticket.Description).IsRequired().IsUnicode().HasMaxLength(Ticket.DescriptionMaxLength);
        builder.Property(ticket => ticket.Priority).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(ticket => ticket.Status).HasConversion<int>().HasColumnType("int").IsRequired();
        builder.Property(ticket => ticket.RequesterId).HasColumnType("uniqueidentifier").IsRequired();
        builder.Property(ticket => ticket.AssigneeId).HasColumnType("uniqueidentifier").IsRequired(false);
        builder.Property(ticket => ticket.CreatedAt).HasColumnType("datetimeoffset(7)").HasPrecision(7).IsRequired();
        builder.Property(ticket => ticket.UpdatedAt).HasColumnType("datetimeoffset(7)").HasPrecision(7).IsRequired();

        builder.Property<long>("_lastHistorySequence").HasColumnName("LastHistorySequence")
            .HasColumnType("bigint").IsRequired();
        builder.Property<byte[]>("RowVersion").HasColumnType("rowversion").IsRequired().IsRowVersion();

        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(ticket => ticket.RequesterId).IsRequired().OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(ticket => ticket.AssigneeId).IsRequired(false).OnDelete(DeleteBehavior.NoAction);

        builder.HasMany(ticket => ticket.History).WithOne()
            .HasForeignKey(entry => entry.TicketId).IsRequired().OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(ticket => ticket.History).HasField("_history").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
