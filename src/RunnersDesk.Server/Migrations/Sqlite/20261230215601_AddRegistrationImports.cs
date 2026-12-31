using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddRegistrationImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrationImports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClubId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FileName = table.Column<byte[]>(type: "BLOB", nullable: false),
                    ImportedAt = table.Column<long>(type: "INTEGER", nullable: false)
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
                name: "IX_RegistrationImports_ClubId_EventId",
                table: "RegistrationImports",
                columns: new[] { "ClubId", "EventId" });

            // Written by hand. SQLite adds a foreign key only by building the table anew, and EF Core does that in several transactions.
            // A power cut between them would leave columns that every later start tries to add again. These statements run in the one
            // transaction of the migration. Dropping the table with foreign keys switched on is safe, because no table refers to it.
            migrationBuilder.Sql(
                """
                CREATE TABLE "new_Entries" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_Entries" PRIMARY KEY,
                    "AgeClass" TEXT NULL,
                    "BirthYear" INTEGER NULL,
                    "ClubId" TEXT NOT NULL,
                    "EventId" TEXT NOT NULL,
                    "Gender" TEXT NULL,
                    "ImportId" TEXT NULL,
                    "Number" INTEGER NULL,
                    "NumberImportId" TEXT NULL,
                    "OrderAtSameTime" INTEGER NULL,
                    "RaceId" TEXT NOT NULL,
                    "RunnerId" TEXT NULL,
                    "SharedPlace" TEXT NULL,
                    "Status" TEXT NOT NULL,
                    "StatusReason" BLOB NULL,
                    "TeamId" TEXT NULL,
                    "TimeMs" INTEGER NULL,
                    "Town" BLOB NULL,
                    "WithoutScoring" INTEGER NOT NULL,
                    CONSTRAINT "FK_Entries_Clubs_ClubId" FOREIGN KEY ("ClubId") REFERENCES "Clubs" ("Id") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Entries_Races_ClubId_EventId_RaceId" FOREIGN KEY ("ClubId", "EventId", "RaceId") REFERENCES "Races" ("ClubId", "EventId", "Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_Entries_RegistrationImports_ClubId_ImportId" FOREIGN KEY ("ClubId", "ImportId") REFERENCES "RegistrationImports" ("ClubId", "Id") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Entries_RegistrationImports_ClubId_NumberImportId" FOREIGN KEY ("ClubId", "NumberImportId") REFERENCES "RegistrationImports" ("ClubId", "Id") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Entries_Runners_ClubId_RunnerId" FOREIGN KEY ("ClubId", "RunnerId") REFERENCES "Runners" ("ClubId", "Id") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Entries_Teams_ClubId_TeamId" FOREIGN KEY ("ClubId", "TeamId") REFERENCES "Teams" ("ClubId", "Id") ON DELETE RESTRICT
                );

                INSERT INTO "new_Entries" ("Id", "AgeClass", "BirthYear", "ClubId", "EventId", "Gender", "Number", "OrderAtSameTime", "RaceId", "RunnerId", "SharedPlace", "Status", "StatusReason", "TeamId", "TimeMs", "Town", "WithoutScoring")
                SELECT "Id", "AgeClass", "BirthYear", "ClubId", "EventId", "Gender", "Number", "OrderAtSameTime", "RaceId", "RunnerId", "SharedPlace", "Status", "StatusReason", "TeamId", "TimeMs", "Town", "WithoutScoring"
                FROM "Entries";

                DROP TABLE "Entries";
                ALTER TABLE "new_Entries" RENAME TO "Entries";

                CREATE INDEX "IX_Entries_ClubId_EventId_RaceId" ON "Entries" ("ClubId", "EventId", "RaceId");
                CREATE INDEX "IX_Entries_ClubId_ImportId" ON "Entries" ("ClubId", "ImportId");
                CREATE INDEX "IX_Entries_ClubId_NumberImportId" ON "Entries" ("ClubId", "NumberImportId");
                CREATE INDEX "IX_Entries_ClubId_RunnerId" ON "Entries" ("ClubId", "RunnerId");
                CREATE INDEX "IX_Entries_ClubId_TeamId" ON "Entries" ("ClubId", "TeamId");
                CREATE UNIQUE INDEX "IX_Entries_EventId_Number" ON "Entries" ("EventId", "Number");
                CREATE UNIQUE INDEX "IX_Entries_RaceId_RunnerId" ON "Entries" ("RaceId", "RunnerId");
                """);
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
