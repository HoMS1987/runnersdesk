using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunnersDesk.Server.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddSignInRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // True by hand: a club from before this setting keeps what it has.
            migrationBuilder.AddColumn<bool>(
                name: "LockedMayConnect",
                table: "Clubs",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "MinimumPasswordLength",
                table: "Clubs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PasswordMaximumAgeDays",
                table: "Clubs",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequiredCharacters",
                table: "Clubs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LockedMayConnect",
                table: "Clubs");

            migrationBuilder.DropColumn(
                name: "MinimumPasswordLength",
                table: "Clubs");

            migrationBuilder.DropColumn(
                name: "PasswordMaximumAgeDays",
                table: "Clubs");

            migrationBuilder.DropColumn(
                name: "RequiredCharacters",
                table: "Clubs");
        }
    }
}
