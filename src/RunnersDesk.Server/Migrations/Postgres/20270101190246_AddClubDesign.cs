using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddClubDesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HiddenColumns",
                table: "Clubs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "MainColor",
                table: "Clubs",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClubLogos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    Image = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClubLogos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClubLogos_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClubLogos_ClubId",
                table: "ClubLogos",
                column: "ClubId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClubLogos");

            migrationBuilder.DropColumn(
                name: "HiddenColumns",
                table: "Clubs");

            migrationBuilder.DropColumn(
                name: "MainColor",
                table: "Clubs");
        }
    }
}
