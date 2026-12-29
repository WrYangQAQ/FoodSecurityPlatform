using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddOneTimeEvidenceUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HashChainRecords_BizType_BizId",
                table: "HashChainRecords");

            migrationBuilder.CreateIndex(
                name: "UX_HashChainRecords_OneTimeBiz",
                table: "HashChainRecords",
                columns: new[] { "BizType", "BizId" },
                unique: true,
                filter: "[BizType] IN (1, 2, 3, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_HashChainRecords_OneTimeBiz",
                table: "HashChainRecords");

            migrationBuilder.CreateIndex(
                name: "IX_HashChainRecords_BizType_BizId",
                table: "HashChainRecords",
                columns: new[] { "BizType", "BizId" });
        }
    }
}
