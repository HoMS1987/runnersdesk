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

            // Nobody noted who has used the browsers so far. With everybody of the club, one that others use is not forgotten
            // with a single person, and it is forgotten when all of them are gone.
            migrationBuilder.Sql(
                """
                UPDATE "KnownBrowsers" SET "UserIds" = ARRAY(SELECT "Id" FROM "Users" WHERE "Users"."ClubId" = "KnownBrowsers"."ClubId");
                """);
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
