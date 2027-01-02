using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddOwnAgeClasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OwnAgeClasses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClubId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Standard = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnAgeClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OwnAgeClasses_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OwnAgeClasses_ClubId",
                table: "OwnAgeClasses",
                column: "ClubId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OwnAgeClasses");
        }
    }
}
