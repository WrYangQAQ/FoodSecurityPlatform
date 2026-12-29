using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddRefreshRetryState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReplacementTokenCipher",
                table: "RefreshTokens",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RetryExpiresAt",
                table: "RefreshTokens",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RetryRequestId",
                table: "RefreshTokens",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RetryTokenVersion",
                table: "RefreshTokens",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReplacementTokenCipher",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "RetryExpiresAt",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "RetryRequestId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "RetryTokenVersion",
                table: "RefreshTokens");
        }
    }
}
