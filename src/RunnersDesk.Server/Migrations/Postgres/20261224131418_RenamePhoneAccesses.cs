using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class RenamePhoneAccesses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Dropped on purpose: the cookie with the key got a new name as well, so the old rows would only show devices as
            // connected that have to join again. No released version has this table.
            migrationBuilder.DropTable(
                name: "PhoneAccesses");

            migrationBuilder.CreateTable(
                name: "DeviceAccesses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinedAt = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceAccesses", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceAccesses_DeviceId",
                table: "DeviceAccesses",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceAccesses_KeyHash",
                table: "DeviceAccesses",
                column: "KeyHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceAccesses");

            migrationBuilder.CreateTable(
                name: "PhoneAccesses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinedAt = table.Column<double>(type: "double precision", nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhoneAccesses", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhoneAccesses_DeviceId",
                table: "PhoneAccesses",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneAccesses_KeyHash",
                table: "PhoneAccesses",
                column: "KeyHash",
                unique: true);
        }
    }
}
