using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class FixLegacyBatchSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // v1 批次存证记录了历史产品名称但没有规格，按存证回填名称、规格保持未知
            migrationBuilder.Sql("UPDATE b SET b.[ProductNameSnapshot] = ISNULL(JSON_VALUE(h.[CanonicalPayload], '$.ProductName'), b.[ProductNameSnapshot]), b.[SpecSnapshot] = NULL FROM [Batches] AS b INNER JOIN [HashChainRecords] AS h ON h.[BatchId] = b.[Id] AND h.[BizType] = 1 AND h.[BizId] = b.[Id] WHERE h.[PayloadVersion] < 2;");

            // 没有 v2 创建存证的批次，规格无法还原，统一置空，避免展示当前产品规格
            migrationBuilder.Sql("UPDATE b SET b.[SpecSnapshot] = NULL FROM [Batches] AS b WHERE NOT EXISTS (SELECT 1 FROM [HashChainRecords] AS h WHERE h.[BatchId] = b.[Id] AND h.[BizType] = 1 AND h.[BizId] = b.[Id] AND h.[PayloadVersion] >= 2);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 数据修正迁移不提供自动回退，避免把未知规格重新写成当前产品规格
        }
    }
}
