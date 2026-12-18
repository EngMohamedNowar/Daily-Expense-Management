using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Masrofy.Migrations
{
    /// <inheritdoc />
    public partial class AddOfflineExpenseKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientKey",
                table: "Expenses",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_UserId_ClientKey",
                table: "Expenses",
                columns: new[] { "UserId", "ClientKey" },
                unique: true,
                filter: "[ClientKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Expenses_UserId_ClientKey",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ClientKey",
                table: "Expenses");
        }
    }
}
