using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;

namespace OrlaDesk.IntegrationTests.Persistence;

public sealed class RelationalModelTests
{
    private static readonly Guid TicketId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset OccurredAt =
        new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero).AddTicks(1);

    [Theory]
    [InlineData(typeof(Ticket), "Tickets")]
    [InlineData(typeof(TicketComment), "TicketComments")]
    [InlineData(typeof(TicketHistoryEntry), "TicketHistoryEntries")]
    public void EntityUsesDomainGeneratedGuidKey(Type clrType, string table)
    {
        using var db = CreateContext();
        var entity = db.Model.FindEntityType(clrType)!;

        Assert.Equal("dbo", entity.GetSchema());
        Assert.Equal(table, entity.GetTableName());
        var key = Assert.Single(entity.FindPrimaryKey()!.Properties);
        Assert.Equal("Id", key.Name);
        Assert.Equal("uniqueidentifier", key.GetColumnType());
        Assert.False(key.IsNullable);
        Assert.Equal(ValueGenerated.Never, key.ValueGenerated);
    }

    [Theory]
    [InlineData(typeof(Ticket), nameof(Ticket.Title), 150)]
    [InlineData(typeof(Ticket), nameof(Ticket.Description), 4000)]
    [InlineData(typeof(TicketComment), nameof(TicketComment.Body), 2000)]
    public void RequiredTextUsesBoundedUnicodeColumns(Type clrType, string name, int length)
    {
        using var db = CreateContext();
        var property = db.Model.FindEntityType(clrType)!.FindProperty(name)!;

        Assert.Equal(length, property.GetMaxLength());
        Assert.True(property.IsUnicode());
        Assert.Equal($"nvarchar({length})", property.GetColumnType());
        Assert.False(property.IsNullable);
    }

    [Theory]
    [InlineData(typeof(Ticket), nameof(Ticket.CreatedAt))]
    [InlineData(typeof(Ticket), nameof(Ticket.UpdatedAt))]
    [InlineData(typeof(TicketComment), nameof(TicketComment.CreatedAt))]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.ChangedAt))]
    public void DatesKeepOffsetAndFullPrecision(Type clrType, string name)
    {
        using var db = CreateContext();
        var property = db.Model.FindEntityType(clrType)!.FindProperty(name)!;

        Assert.Equal("datetimeoffset(7)", property.GetColumnType());
        Assert.Equal(7, property.GetPrecision());
        Assert.False(property.IsNullable);
    }

    [Theory]
    [InlineData(typeof(Ticket), nameof(Ticket.RequesterId), false)]
    [InlineData(typeof(Ticket), nameof(Ticket.AssigneeId), true)]
    [InlineData(typeof(TicketComment), nameof(TicketComment.AuthorId), false)]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.ActorId), true)]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.PreviousAssigneeId), true)]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.NewAssigneeId), true)]
    public void UserIdsReferenceIdentityWithoutCascadeDelete(Type clrType, string name, bool nullable)
    {
        using var db = CreateContext();
        var entity = db.Model.FindEntityType(clrType)!;
        var property = entity.FindProperty(name)!;

        Assert.Equal("uniqueidentifier", property.GetColumnType());
        Assert.Equal(nullable, property.IsNullable);
        var foreignKey = Assert.Single(entity.GetForeignKeys(), key => key.Properties.Contains(property));
        Assert.Equal(typeof(ApplicationUser), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(!nullable, foreignKey.IsRequired);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    [Theory]
    [InlineData(typeof(Ticket), nameof(Ticket.Priority))]
    [InlineData(typeof(Ticket), nameof(Ticket.Status))]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.PreviousStatus))]
    [InlineData(typeof(TicketHistoryEntry), nameof(TicketHistoryEntry.NewStatus))]
    public void EnumsUseRequiredIntegerColumns(Type clrType, string name)
    {
        using var db = CreateContext();
        var property = db.Model.FindEntityType(clrType)!.FindProperty(name)!;

        Assert.Equal("int", property.GetColumnType());
        Assert.False(property.IsNullable);
    }

    [Theory]
    [InlineData(typeof(TicketComment))]
    [InlineData(typeof(TicketHistoryEntry))]
    public void DependentsRequireTicketAndDisableCascadeDelete(Type dependentType)
    {
        using var db = CreateContext();
        var ticket = db.Model.FindEntityType(typeof(Ticket))!;
        var dependent = db.Model.FindEntityType(dependentType)!;
        var foreignKey = Assert.Single(dependent.GetForeignKeys(), key => key.PrincipalEntityType == ticket);

        Assert.Same(ticket, foreignKey.PrincipalEntityType);
        Assert.Same(ticket.FindPrimaryKey(), foreignKey.PrincipalKey);
        Assert.True(foreignKey.IsRequired);
        var column = Assert.Single(foreignKey.Properties);
        Assert.Equal("TicketId", column.Name);
        Assert.Equal("uniqueidentifier", column.GetColumnType());
        Assert.False(column.IsNullable);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void HistoryUsesPrivateBackingFieldAndUniqueTicketSequenceIndex()
    {
        using var db = CreateContext();
        var ticket = db.Model.FindEntityType(typeof(Ticket))!;
        var history = db.Model.FindEntityType(typeof(TicketHistoryEntry))!;
        var comment = db.Model.FindEntityType(typeof(TicketComment))!;
        var navigation = ticket.FindNavigation(nameof(Ticket.History))!;
        var historyIndex = Assert.Single(history.GetIndexes(), index => index.IsUnique);
        var counter = ticket.FindProperty("_lastHistorySequence")!;

        Assert.Equal("_history", navigation.GetFieldName());
        Assert.Equal(PropertyAccessMode.Field, navigation.GetPropertyAccessMode());
        Assert.Equal("_lastHistorySequence", counter.GetFieldName());
        Assert.Equal("LastHistorySequence", counter.GetColumnName());
        Assert.Equal("bigint", counter.GetColumnType());
        Assert.Equal("bigint", history.FindProperty(nameof(TicketHistoryEntry.Sequence))!.GetColumnType());
        Assert.True(historyIndex.IsUnique);
        Assert.Equal(new[] { "TicketId", "Sequence" }, historyIndex.Properties.Select(property => property.Name));
        Assert.Single(comment.GetIndexes(), index => index.Properties is [{ Name: nameof(TicketComment.TicketId) }]);

        var query = db.TicketHistoryEntries.Where(entry => entry.TicketId == TicketId)
            .OrderBy(entry => entry.Sequence).ToQueryString();
        Assert.Contains("ORDER BY", query);
        Assert.EndsWith("[Sequence]", query.TrimEnd());
    }

    [Fact]
    public void RowVersionIsShadowPropertyGeneratedBySqlServer()
    {
        using var db = CreateContext();
        var version = db.Model.FindEntityType(typeof(Ticket))!.FindProperty("RowVersion")!;

        Assert.True(version.IsShadowProperty());
        Assert.True(version.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, version.ValueGenerated);
        Assert.Equal("rowversion", version.GetColumnType());
        Assert.False(version.IsNullable);
        Assert.Equal(AutoTransactionBehavior.WhenNeeded, db.Database.AutoTransactionBehavior);
    }

    [Fact]
    public void SqlServerGeneratesDdlForHistoryIndexAndRowVersionWithoutCascades()
    {
        using var db = CreateContext();
        var script = db.Database.GenerateCreateScript();

        Assert.Contains("CREATE TABLE [dbo].[Tickets]", script);
        Assert.Contains("[RowVersion] rowversion NOT NULL", script);
        Assert.Contains("ON [dbo].[TicketHistoryEntries] ([TicketId], [Sequence])", script);
        Assert.Contains("CREATE UNIQUE INDEX", script);
        Assert.DoesNotContain(script.Split('\n'), line =>
            line.Contains("CONSTRAINT [FK_Ticket", StringComparison.Ordinal)
            && line.Contains("ON DELETE CASCADE", StringComparison.Ordinal));
        Assert.Contains("CONSTRAINT [CK_Tickets_Status] CHECK ([Status] IN (0, 1, 2, 3))", script);
        Assert.Contains("CONSTRAINT [CK_Tickets_Priority] CHECK ([Priority] IN (0, 1, 2, 3))", script);
        Assert.Contains("CONSTRAINT [CK_Tickets_LastHistorySequence] CHECK ([LastHistorySequence] >= 0)", script);
        Assert.Contains("CONSTRAINT [CK_Tickets_Chronology] CHECK ([UpdatedAt] >= [CreatedAt])", script);
        Assert.Contains("CONSTRAINT [CK_TicketHistoryEntries_Sequence] CHECK ([Sequence] > 0)", script);
        Assert.Contains("DATEPART(TZOFFSET, [ChangedAt]) = 0", script);
        Assert.Contains("CK_TicketHistoryEntries_Event", script);
        Assert.Contains("[ActorId] uniqueidentifier NULL", script);
        Assert.Contains("[Kind] int NOT NULL DEFAULT 0", script);
        Assert.Contains("[PreviousAssigneeId] IS NOT NULL AND [NewAssigneeId] IS NOT NULL", script);
    }

    [Fact]
    public void MaterializerRestoresTicketAndContinuesSequenceWithoutLoadingHistory()
    {
        using var db = CreateContext();
        var ticket = MaterializeTicket(db, TicketStatus.InProgress, 3);

        Assert.Equal(TicketId, ticket.Id);
        Assert.Equal(UserId, ticket.RequesterId);
        Assert.Null(ticket.AssigneeId);
        Assert.Equal("Falha de acesso", ticket.Title);
        Assert.Equal("Falha no ambiente de demonstração.", ticket.Description);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(OccurredAt, ticket.CreatedAt);
        Assert.Equal(OccurredAt, ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
        Assert.Empty(ticket.History);

        // Query materialization tracks the ticket as unchanged. The test supplies that state without a query.
        var tracked = db.Attach(ticket);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, OccurredAt);
        ticket.ChangeStatus(TicketStatus.InProgress, OccurredAt);
        db.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, tracked.State);
        Assert.False(tracked.Property(item => item.Status).IsModified);
        Assert.False(tracked.Property(item => item.UpdatedAt).IsModified);
        Assert.True(tracked.Property<long>("_lastHistorySequence").IsModified);
        Assert.Equal(new long[] { 4, 5 }, ticket.History.Select(entry => entry.Sequence));
        Assert.All(db.ChangeTracker.Entries<TicketHistoryEntry>(), entry => Assert.Equal(EntityState.Added, entry.State));
        Assert.Equal(2, db.ChangeTracker.Entries<TicketHistoryEntry>().Count());
    }

    [Fact]
    public void MaterializerRestoresCommentAndHistoryIdentitiesAndSortsHistoryAfterFixup()
    {
        using var db = CreateContext();
        var ticket = MaterializeTicket(db, TicketStatus.WaitingForCustomer, 2);
        var commentId = Guid.Parse("10000000-0000-0000-0000-000000000003");
        var comment = Materialize<TicketComment>(db, ("Id", commentId), ("TicketId", TicketId),
            ("AuthorId", UserId), ("Body", "A falha persiste."), ("CreatedAt", OccurredAt));
        var firstId = Guid.Parse("10000000-0000-0000-0000-000000000004");
        var secondId = Guid.Parse("10000000-0000-0000-0000-000000000005");
        var first = Materialize<TicketHistoryEntry>(db, ("Id", firstId), ("TicketId", TicketId), ("Sequence", 1L),
            ("PreviousStatus", TicketStatus.Open), ("NewStatus", TicketStatus.InProgress), ("ChangedAt", OccurredAt));
        var second = Materialize<TicketHistoryEntry>(db, ("Id", secondId), ("TicketId", TicketId), ("Sequence", 2L),
            ("PreviousStatus", TicketStatus.InProgress), ("NewStatus", TicketStatus.WaitingForCustomer),
            ("ChangedAt", OccurredAt));

        db.Attach(ticket);
        db.Attach(second);
        db.Attach(first);

        Assert.Equal(commentId, comment.Id);
        Assert.Equal(TicketId, comment.TicketId);
        Assert.Equal(UserId, comment.AuthorId);
        Assert.Equal("A falha persiste.", comment.Body);
        Assert.Equal(OccurredAt, comment.CreatedAt);
        Assert.Equal(new[] { firstId, secondId }, ticket.History.Select(entry => entry.Id));
        Assert.Equal(TicketStatus.Open, first.PreviousStatus);
        Assert.Equal(TicketStatus.WaitingForCustomer, second.NewStatus);
        Assert.All(ticket.History, entry =>
        {
            Assert.Equal(TicketId, entry.TicketId);
            Assert.Equal(OccurredAt, entry.ChangedAt);
        });
        Assert.Equal(ConnectionState.Closed, db.Database.GetDbConnection().State);
    }

    private static Ticket MaterializeTicket(OrlaDeskDbContext db, TicketStatus status, long lastSequence) =>
        Materialize<Ticket>(db, ("Id", TicketId), ("Title", "Falha de acesso"),
            ("Description", "Falha no ambiente de demonstração."), ("Priority", TicketPriority.High),
            ("RequesterId", UserId), ("AssigneeId", null), ("Status", status),
            ("CreatedAt", OccurredAt), ("UpdatedAt", OccurredAt), ("_lastHistorySequence", lastSequence),
            ("RowVersion", new byte[8]));

    private static TEntity Materialize<TEntity>(OrlaDeskDbContext db, params (string Name, object? Value)[] properties)
        where TEntity : class
    {
        var entity = db.Model.FindEntityType(typeof(TEntity))!;
        if (typeof(TEntity) == typeof(TicketHistoryEntry))
        {
            properties = [.. properties, ("ActorId", null), ("Kind", TicketHistoryKind.StatusChanged),
                ("PreviousAssigneeId", null), ("NewAssigneeId", null), ("PreviousPriority", null), ("NewPriority", null)];
        }
        var buffer = new object?[entity.GetProperties().Count()];
        Assert.Equal(buffer.Length, properties.Length);
        foreach (var (name, value) in properties)
        {
            buffer[entity.FindProperty(name)!.GetIndex()] = value;
        }

        var input = new MaterializationContext(new ValueBuffer(buffer), db);
        var materializer = db.GetService<IStructuralTypeMaterializerSource>().GetMaterializer(entity);
        return Assert.IsType<TEntity>(materializer(input));
    }

    private static OrlaDeskDbContext CreateContext() => new(
        new DbContextOptionsBuilder<OrlaDeskDbContext>().UseSqlServer().Options);
}
