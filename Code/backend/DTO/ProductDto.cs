using System.ComponentModel.DataAnnotations;

namespace FSSystem.DTO;

// 产品分类信息
public class CategoryDto
{
    // 分类 Id
    public int Id { get; set; }

    // 父分类 Id
    public int? ParentId { get; set; }

    // 分类名称
    public string Name { get; set; } = string.Empty;

    // 分类编码
    public string Code { get; set; } = string.Empty;

    // 排序值
    public int SortOrder { get; set; }

    // 该分类下的产品数量
    public int ProductCount { get; set; }
}

// 产品分类新增与修改请求
public class CategorySaveRequest
{
    // 分类名称
    [Required(ErrorMessage = "请输入分类名称")]
    [StringLength(50, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    // 分类编码，新增后不允许修改
    [Required(ErrorMessage = "请输入分类编码")]
    [StringLength(32, MinimumLength = 2)]
    [RegularExpression("^[A-Za-z0-9_]+$", ErrorMessage = "分类编码只能包含字母、数字与下划线")]
    public string Code { get; set; } = string.Empty;

    // 父分类 Id
    public int? ParentId { get; set; }

    // 排序值
    [Range(0, 9999)]
    public int SortOrder { get; set; }
}

// 产品档案信息
public class ProductDto
{
    // 产品 Id
    public long Id { get; set; }

    // 生产主体 Id
    public long SubjectId { get; set; }

    // 生产主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 分类 Id
    public int CategoryId { get; set; }

    // 分类名称
    public string CategoryName { get; set; } = string.Empty;

    // 产品名称
    public string Name { get; set; } = string.Empty;

    // 规格
    public string? Spec { get; set; }

    // 默认产地
    public string? Origin { get; set; }

    // 描述
    public string? Description { get; set; }

    // 产品图片地址
    public string? ImageUrl { get; set; }

    // 是否启用
    public bool Enabled { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 已登记批次数
    public int BatchCount { get; set; }
}

// 产品新增与修改请求
public class ProductSaveRequest
{
    // 归属主体 Id，仅管理员可指定，普通账号固定为自己的主体
    public long? SubjectId { get; set; }

    // 分类 Id
    [Required(ErrorMessage = "请选择产品分类")]
    public int CategoryId { get; set; }

    // 产品名称
    [Required(ErrorMessage = "请输入产品名称")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "产品名称长度需在 1~100 个字符之间")]
    public string Name { get; set; } = string.Empty;

    // 规格
    [StringLength(50)]
    public string? Spec { get; set; }

    // 默认产地
    [StringLength(255)]
    public string? Origin { get; set; }

    // 描述
    [StringLength(500)]
    public string? Description { get; set; }

    // 产品图片地址
    [StringLength(500)]
    public string? ImageUrl { get; set; }
}

// 产品列表查询条件
public class ProductQuery : PageQuery
{
    // 产品名称关键字
    [StringLength(100)]
    public string? Keyword { get; set; }

    // 分类筛选
    public int? CategoryId { get; set; }

    // 主体筛选
    public long? SubjectId { get; set; }

    // 启用状态筛选
    public bool? Enabled { get; set; }
}
