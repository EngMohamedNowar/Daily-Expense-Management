using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Masrofy.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleGmailAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GoogleGmailAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    GoogleEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    RefreshTokenEncrypted = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    AccessTokenEncrypted = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    AccessTokenExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Scopes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ConnectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NeedsReconnect = table.Column<bool>(type: "bit", nullable: false),
                    LastErrorAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoogleGmailAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GoogleGmailAccounts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoogleGmailAccounts_UserId_GoogleEmail",
                table: "GoogleGmailAccounts",
                columns: new[] { "UserId", "GoogleEmail" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GoogleGmailAccounts");
        }
    }
}
