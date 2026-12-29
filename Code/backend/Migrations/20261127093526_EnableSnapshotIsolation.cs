using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSSystem.Migrations
{
    /// <inheritdoc />
    public partial class EnableSnapshotIsolation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 校验使用快照隔离读取一致数据，需在数据库级开启该选项；必须绕过迁移事务执行
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = DB_NAME() AND snapshot_isolation_state <> 1)
BEGIN
    DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(DB_NAME()) + N' SET ALLOW_SNAPSHOT_ISOLATION ON;';
    EXEC sp_executesql @sql;
END", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 快照隔离是数据库级设置，回退迁移时保持开启，避免影响其他读取
        }
    }
}
