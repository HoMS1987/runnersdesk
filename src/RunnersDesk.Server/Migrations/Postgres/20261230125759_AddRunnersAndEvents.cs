using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddRunnersAndEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeletedRunners",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeletedAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeletedRunners", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeletedRunners_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RaceEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AgeClasses = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RaceEvents", x => x.Id);
                    table.UniqueConstraint("AK_RaceEvents_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_RaceEvents_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Teams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teams", x => x.Id);
                    table.UniqueConstraint("AK_Teams_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_Teams_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Races",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    DistanceMeters = table.Column<int>(type: "integer", nullable: true),
                    Surface = table.Column<string>(type: "text", nullable: false),
                    PlannedStart = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    FinishCloses = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    WithoutScoring = table.Column<bool>(type: "boolean", nullable: false),
                    AgeClasses = table.Column<string>(type: "text", nullable: true),
                    Rounding_Mode = table.Column<string>(type: "text", nullable: false),
                    Rounding_Precision = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Races", x => x.Id);
                    table.UniqueConstraint("AK_Races_ClubId_EventId_Id", x => new { x.ClubId, x.EventId, x.Id });
                    table.ForeignKey(
                        name: "FK_Races_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Races_RaceEvents_ClubId_EventId",
                        columns: x => new { x.ClubId, x.EventId },
                        principalTable: "RaceEvents",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Runners",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<byte[]>(type: "bytea", nullable: false),
                    LastName = table.Column<byte[]>(type: "bytea", nullable: false),
                    BirthDate = table.Column<byte[]>(type: "bytea", nullable: true),
                    Town = table.Column<byte[]>(type: "bytea", nullable: true),
                    Address = table.Column<byte[]>(type: "bytea", nullable: true),
                    Email = table.Column<byte[]>(type: "bytea", nullable: true),
                    Phone = table.Column<byte[]>(type: "bytea", nullable: true),
                    BirthYear = table.Column<int>(type: "integer", nullable: true),
                    Gender = table.Column<string>(type: "text", nullable: true),
                    Nationality = table.Column<byte[]>(type: "bytea", nullable: true),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                    HideName = table.Column<bool>(type: "boolean", nullable: false),
                    AgreedOn = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Runners", x => x.Id);
                    table.UniqueConstraint("AK_Runners_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_Runners_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Runners_Teams_ClubId_TeamId",
                        columns: x => new { x.ClubId, x.TeamId },
                        principalTable: "Teams",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeamSpellings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Key = table.Column<string>(type: "character varying(3600)", maxLength: 3600, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamSpellings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamSpellings_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamSpellings_Teams_ClubId_TeamId",
                        columns: x => new { x.ClubId, x.TeamId },
                        principalTable: "Teams",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    RaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Number = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    StatusReason = table.Column<byte[]>(type: "bytea", nullable: true),
                    WithoutScoring = table.Column<bool>(type: "boolean", nullable: false),
                    Gender = table.Column<string>(type: "text", nullable: true),
                    BirthYear = table.Column<int>(type: "integer", nullable: true),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                    AgeClass = table.Column<string>(type: "text", nullable: true),
                    TimeMs = table.Column<long>(type: "bigint", nullable: true),
                    OrderAtSameTime = table.Column<int>(type: "integer", nullable: true),
                    SharedPlace = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Entries_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Entries_Races_ClubId_EventId_RaceId",
                        columns: x => new { x.ClubId, x.EventId, x.RaceId },
                        principalTable: "Races",
                        principalColumns: new[] { "ClubId", "EventId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Entries_Runners_ClubId_RunnerId",
                        columns: x => new { x.ClubId, x.RunnerId },
                        principalTable: "Runners",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Entries_Teams_ClubId_TeamId",
                        columns: x => new { x.ClubId, x.TeamId },
                        principalTable: "Teams",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeletedRunners_ClubId",
                table: "DeletedRunners",
                column: "ClubId");

            migrationBuilder.CreateIndex(
                name: "IX_Entries_ClubId_EventId_RaceId",
                table: "Entries",
                columns: new[] { "ClubId", "EventId", "RaceId" });

            migrationBuilder.CreateIndex(
                name: "IX_Entries_ClubId_RunnerId",
                table: "Entries",
                columns: new[] { "ClubId", "RunnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Entries_ClubId_TeamId",
                table: "Entries",
                columns: new[] { "ClubId", "TeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_Entries_EventId_Number",
                table: "Entries",
                columns: new[] { "EventId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entries_RaceId_RunnerId",
                table: "Entries",
                columns: new[] { "RaceId", "RunnerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Runners_ClubId_TeamId",
                table: "Runners",
                columns: new[] { "ClubId", "TeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_TeamSpellings_ClubId_Key",
                table: "TeamSpellings",
                columns: new[] { "ClubId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeamSpellings_ClubId_TeamId",
                table: "TeamSpellings",
                columns: new[] { "ClubId", "TeamId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeletedRunners");

            migrationBuilder.DropTable(
                name: "Entries");

            migrationBuilder.DropTable(
                name: "TeamSpellings");

            migrationBuilder.DropTable(
                name: "Races");

            migrationBuilder.DropTable(
                name: "Runners");

            migrationBuilder.DropTable(
                name: "RaceEvents");

            migrationBuilder.DropTable(
                name: "Teams");
        }
    }
}
