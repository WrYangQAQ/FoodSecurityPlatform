using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddBackupIntegrityState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IntegrityVerified",
                table: "BackupRecords",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "IntegrityVerifiedAt",
                table: "BackupRecords",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IntegrityVerified",
                table: "BackupRecords");

            migrationBuilder.DropColumn(
                name: "IntegrityVerifiedAt",
                table: "BackupRecords");
        }
    }
}
