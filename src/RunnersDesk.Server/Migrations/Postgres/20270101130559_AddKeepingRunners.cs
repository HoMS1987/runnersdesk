using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddKeepingRunners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "KeptOn",
                table: "Runners",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KeepRunnersYears",
                table: "Clubs",
                type: "integer",
                nullable: false,
                defaultValue: 3);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KeptOn",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "KeepRunnersYears",
                table: "Clubs");
        }
    }
}
