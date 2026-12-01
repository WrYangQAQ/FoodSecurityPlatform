namespace FSSystem.Entity;

public class Product
{
    // 主键
    public long Id { get; set; }

    // 生产主体
    public long SubjectId { get; set; }

    // 分类
    public int CategoryId { get; set; }

    // 产品名称
    public string Name { get; set; } = null!;

    // 规格
    public string? Spec { get; set; }

    // 产品默认产地
    public string? Origin { get; set; }

    // 描述
    public string? Description { get; set; }

    // 产品图片
    public string? ImageUrl { get; set; }

    // 是否启用
    public bool Enabled { get; set; } = true;

    // 创建时间
    public DateTime CreatedAt { get; set; }
}
