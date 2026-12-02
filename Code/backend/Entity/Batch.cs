namespace FSSystem.Entity;

public class Batch
{
    // 主键
    public long Id { get; set; }

    // 产品
    public long ProductId { get; set; }

    // 批次号
    public string BatchNo { get; set; } = null!;

    // 生产日期
    public DateOnly ProductionDate { get; set; }

    // 保质期至
    public DateOnly? ExpiryDate { get; set; }

    // 数量
    public decimal Quantity { get; set; }

    // 单位
    public string Unit { get; set; } = null!;

    // 本批次产地快照，创建时固化
    public string OriginSnapshot { get; set; } = null!;

    // 批次创建时的产品名称快照，避免产品改名后影响历史展示
    public string ProductNameSnapshot { get; set; } = null!;

    // 批次创建时的产品规格快照
    public string? SpecSnapshot { get; set; }

    // 创建人
    public long CreatedBy { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }
}
