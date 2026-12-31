using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddRegistrationImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ImportId",
                table: "Entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NumberImportId",
                table: "Entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegistrationImports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<byte[]>(type: "bytea", nullable: false),
                    ImportedAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationImports", x => x.Id);
                    table.UniqueConstraint("AK_RegistrationImports_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_RegistrationImports_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrationImports_RaceEvents_ClubId_EventId",
                        columns: x => new { x.ClubId, x.EventId },
                        principalTable: "RaceEvents",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Entries_ClubId_ImportId",
                table: "Entries",
                columns: new[] { "ClubId", "ImportId" });

            migrationBuilder.CreateIndex(
                name: "IX_Entries_ClubId_NumberImportId",
                table: "Entries",
                columns: new[] { "ClubId", "NumberImportId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationImports_ClubId_EventId",
                table: "RegistrationImports",
                columns: new[] { "ClubId", "EventId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Entries_RegistrationImports_ClubId_ImportId",
                table: "Entries",
                columns: new[] { "ClubId", "ImportId" },
                principalTable: "RegistrationImports",
                principalColumns: new[] { "ClubId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Entries_RegistrationImports_ClubId_NumberImportId",
                table: "Entries",
                columns: new[] { "ClubId", "NumberImportId" },
                principalTable: "RegistrationImports",
                principalColumns: new[] { "ClubId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Entries_RegistrationImports_ClubId_ImportId",
                table: "Entries");

            migrationBuilder.DropForeignKey(
                name: "FK_Entries_RegistrationImports_ClubId_NumberImportId",
                table: "Entries");

            migrationBuilder.DropTable(
                name: "RegistrationImports");

            migrationBuilder.DropIndex(
                name: "IX_Entries_ClubId_ImportId",
                table: "Entries");

            migrationBuilder.DropIndex(
                name: "IX_Entries_ClubId_NumberImportId",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "ImportId",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "NumberImportId",
                table: "Entries");
        }
    }
}
