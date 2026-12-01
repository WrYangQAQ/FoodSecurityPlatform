namespace FSSystem.Entity;

public class ProductCategory
{
    // 主键
    public int Id { get; set; }

    // 父分类，自引用
    public int? ParentId { get; set; }

    // 分类名
    public string Name { get; set; } = null!;

    // 分类编码
    public string Code { get; set; } = null!;

    // 排序
    public int SortOrder { get; set; }
}
