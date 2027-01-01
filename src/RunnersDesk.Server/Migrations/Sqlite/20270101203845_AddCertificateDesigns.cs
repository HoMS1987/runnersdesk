using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddCertificateDesigns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CertificateDesigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClubId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Template = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateDesigns", x => x.Id);
                    table.UniqueConstraint("AK_CertificateDesigns_ClubId_Id", x => new { x.ClubId, x.Id });
                    table.ForeignKey(
                        name: "FK_CertificateDesigns_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CertificateBackgrounds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClubId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DesignId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IsPdf = table.Column<bool>(type: "INTEGER", nullable: false),
                    File = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateBackgrounds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CertificateBackgrounds_CertificateDesigns_ClubId_DesignId",
                        columns: x => new { x.ClubId, x.DesignId },
                        principalTable: "CertificateDesigns",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CertificateBackgrounds_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CertificateChoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClubId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RaceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DesignId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateChoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CertificateChoices_CertificateDesigns_ClubId_DesignId",
                        columns: x => new { x.ClubId, x.DesignId },
                        principalTable: "CertificateDesigns",
                        principalColumns: new[] { "ClubId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CertificateChoices_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CertificateChoices_Races_ClubId_EventId_RaceId",
                        columns: x => new { x.ClubId, x.EventId, x.RaceId },
                        principalTable: "Races",
                        principalColumns: new[] { "ClubId", "EventId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CertificateBackgrounds_ClubId_DesignId",
                table: "CertificateBackgrounds",
                columns: new[] { "ClubId", "DesignId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CertificateChoices_ClubId_DesignId",
                table: "CertificateChoices",
                columns: new[] { "ClubId", "DesignId" });

            migrationBuilder.CreateIndex(
                name: "IX_CertificateChoices_ClubId_EventId_RaceId",
                table: "CertificateChoices",
                columns: new[] { "ClubId", "EventId", "RaceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CertificateChoices_ClubId_RaceId",
                table: "CertificateChoices",
                columns: new[] { "ClubId", "RaceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CertificateBackgrounds");

            migrationBuilder.DropTable(
                name: "CertificateChoices");

            migrationBuilder.DropTable(
                name: "CertificateDesigns");
        }
    }
}
