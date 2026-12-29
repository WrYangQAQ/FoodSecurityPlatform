using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchProductSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProductNameSnapshot",
                table: "Batches",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SpecSnapshot",
                table: "Batches",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            // 历史批次用当前产品档案回填快照，回填后展示与存证使用同一份数据
            migrationBuilder.Sql("UPDATE b SET b.[ProductNameSnapshot] = p.[Name], b.[SpecSnapshot] = p.[Spec] FROM [Batches] AS b INNER JOIN [Products] AS p ON p.[Id] = b.[ProductId];");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProductNameSnapshot",
                table: "Batches");

            migrationBuilder.DropColumn(
                name: "SpecSnapshot",
                table: "Batches");
        }
    }
}
