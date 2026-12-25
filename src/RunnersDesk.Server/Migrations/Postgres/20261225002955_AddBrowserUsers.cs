using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddBrowserUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<Guid>>(
                name: "UserIds",
                table: "KnownBrowsers",
                type: "uuid[]",
                nullable: false,
                // Not generated: without it the update fails if somebody has signed in before.
                defaultValueSql: "'{}'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserIds",
                table: "KnownBrowsers");
        }
    }
}
