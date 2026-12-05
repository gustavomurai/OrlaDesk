using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrlaDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketOperationsHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NewPriority",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreviousPriority",
                schema: "dbo",
                table: "TicketHistoryEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "NewAssigneeId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "PreviousAssigneeId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TicketHistoryEntries_Event",
                schema: "dbo",
                table: "TicketHistoryEntries",
                sql: "([Kind] = 0 AND [PreviousStatus] <> [NewStatus] AND [PreviousPriority] IS NULL AND [NewPriority] IS NULL AND [PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NULL) OR ([Kind] = 1 AND [ActorId] IS NOT NULL AND [PreviousStatus] = [NewStatus] AND [PreviousPriority] IS NULL AND [NewPriority] IS NULL AND (([PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NOT NULL) OR ([PreviousAssigneeId] IS NOT NULL AND [NewAssigneeId] IS NULL) OR ([PreviousAssigneeId] IS NOT NULL AND [NewAssigneeId] IS NOT NULL AND [PreviousAssigneeId] <> [NewAssigneeId]))) OR ([Kind] = 2 AND [ActorId] IS NOT NULL AND [PreviousStatus] = [NewStatus] AND [PreviousPriority] IS NOT NULL AND [NewPriority] IS NOT NULL AND [PreviousPriority] <> [NewPriority] AND [PreviousAssigneeId] IS NULL AND [NewAssigneeId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TicketHistoryEntries_Kind",
                schema: "dbo",
                table: "TicketHistoryEntries",
                sql: "[Kind] IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TicketHistoryEntries_Priorities",
                schema: "dbo",
                table: "TicketHistoryEntries",
                sql: "([PreviousPriority] IS NULL OR [PreviousPriority] IN (0, 1, 2, 3)) AND ([NewPriority] IS NULL OR [NewPriority] IN (0, 1, 2, 3))");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "ActorId",
                principalSchema: "dbo",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "NewAssigneeId",
                principalSchema: "dbo",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries",
                column: "PreviousAssigneeId",
                principalSchema: "dbo",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketHistoryEntries_AspNetUsers_PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_TicketHistoryEntries_ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_TicketHistoryEntries_NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_TicketHistoryEntries_PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TicketHistoryEntries_Event",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TicketHistoryEntries_Kind",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TicketHistoryEntries_Priorities",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "ActorId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "NewAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "NewPriority",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "PreviousAssigneeId",
                schema: "dbo",
                table: "TicketHistoryEntries");

            migrationBuilder.DropColumn(
                name: "PreviousPriority",
                schema: "dbo",
                table: "TicketHistoryEntries");
        }
    }
}
