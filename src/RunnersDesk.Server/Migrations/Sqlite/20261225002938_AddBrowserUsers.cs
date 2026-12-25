using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddBrowserUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserIds",
                table: "KnownBrowsers",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            // Nobody noted who has used the browsers so far. With everybody of the club, one that others use is not forgotten
            // with a single person, and it is forgotten when all of them are gone.
            migrationBuilder.Sql(
                """
                UPDATE "KnownBrowsers" SET "UserIds" =
                    (SELECT json_group_array("Id") FROM "Users" WHERE "Users"."ClubId" = "KnownBrowsers"."ClubId");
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
