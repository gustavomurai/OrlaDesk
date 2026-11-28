using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.Infrastructure.Persistence.Configurations;

internal sealed class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> builder)
    {
        builder.ToTable("TicketComments", "dbo", table =>
            table.HasCheckConstraint("CK_TicketComments_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0"));
        builder.HasKey(comment => comment.Id);
        builder.Property(comment => comment.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();

        builder.Property(comment => comment.TicketId).HasColumnType("uniqueidentifier").IsRequired();
        builder.Property(comment => comment.AuthorId).HasColumnType("uniqueidentifier").IsRequired();
        builder.Property(comment => comment.Body).IsRequired().IsUnicode().HasMaxLength(TicketComment.BodyMaxLength);
        builder.Property(comment => comment.CreatedAt).HasColumnType("datetimeoffset(7)").HasPrecision(7).IsRequired();

        builder.HasOne<Ticket>().WithMany()
            .HasForeignKey(comment => comment.TicketId).IsRequired().OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(comment => comment.AuthorId).IsRequired().OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(comment => comment.TicketId);
    }
}
