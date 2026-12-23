using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddTimingEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TimingEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TimeBase = table.Column<Guid>(type: "TEXT", nullable: false),
                    Seq = table.Column<long>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", nullable: false),
                    MonoTs = table.Column<double>(type: "REAL", nullable: false),
                    WallTs = table.Column<double>(type: "REAL", nullable: false),
                    Payload = table.Column<string>(type: "TEXT", nullable: true),
                    ReceivedAt = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimingEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimingEvents_DeviceId_Seq",
                table: "TimingEvents",
                columns: new[] { "DeviceId", "Seq" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimingEvents");
        }
    }
}
