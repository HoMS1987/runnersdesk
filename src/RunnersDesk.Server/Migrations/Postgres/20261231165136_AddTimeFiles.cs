using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddTimeFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Entries_ClubId_Id",
                table: "Entries",
                columns: new[] { "ClubId", "Id" });

            migrationBuilder.CreateTable(
                name: "TimeFiles",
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
                    table.PrimaryKey("PK_TimeFiles", x => x.Id);
                    table.UniqueConstraint("AK_TimeFiles_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_TimeFiles_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimeFiles_RaceEvents_ClubId_EventId",
                        columns: x => new { x.ClubId, x.EventId },
                        principalTable: "RaceEvents",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TimeChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    BeforeMs = table.Column<long>(type: "bigint", nullable: true),
                    AfterMs = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimeChanges_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimeChanges_Entries_ClubId_EntryId",
                        columns: x => new { x.ClubId, x.EntryId },
                        principalTable: "Entries",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TimeChanges_TimeFiles_ClubId_FileId",
                        columns: x => new { x.ClubId, x.FileId },
                        principalTable: "TimeFiles",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeChanges_ClubId_EntryId",
                table: "TimeChanges",
                columns: new[] { "ClubId", "EntryId" });

            migrationBuilder.CreateIndex(
                name: "IX_TimeChanges_ClubId_FileId",
                table: "TimeChanges",
                columns: new[] { "ClubId", "FileId" });

            migrationBuilder.CreateIndex(
                name: "IX_TimeFiles_ClubId_EventId",
                table: "TimeFiles",
                columns: new[] { "ClubId", "EventId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimeChanges");

            migrationBuilder.DropTable(
                name: "TimeFiles");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Entries_ClubId_Id",
                table: "Entries");
        }
    }
}
