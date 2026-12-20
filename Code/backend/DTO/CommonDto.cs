using System.ComponentModel.DataAnnotations;

namespace FSSystem.DTO;

// 分页查询基类，统一限制页码与每页条数
public class PageQuery
{
    // 当前页码，从 1 开始，限制上限避免分页偏移溢出
    [Range(1, 1_000_000, ErrorMessage = "页码超出允许范围")]
    public int PageIndex { get; set; } = 1;

    // 每页条数，最大 100
    [Range(1, 100, ErrorMessage = "每页条数必须在 1~100 之间")]
    public int PageSize { get; set; } = 10;

    // 规范化分页参数，防止负数与超大分页拖垮数据库
    public void Normalize()
    {
        PageIndex = Math.Clamp(PageIndex, 1, 1_000_000);
        PageSize = PageSize is < 1 or > 100 ? 10 : PageSize;
    }
}

// 通用分页结果
public class PagedResult<T>
{
    // 当前页数据
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();

    // 符合条件的总条数
    public int Total { get; set; }

    // 当前页码
    public int PageIndex { get; set; }

    // 每页条数
    public int PageSize { get; set; }

    // 总页数
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);

    // 由数据集合与总数构造分页结果
    public static PagedResult<T> Create(IReadOnlyList<T> items, int total, PageQuery query)
    {
        query.Normalize();
        return new PagedResult<T>
        {
            Items = items,
            Total = total,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize,
        };
    }
}

// 仅返回操作结果的通用响应
public class OperationResultDto
{
    // 业务记录 Id
    public long Id { get; set; }

    // 提示信息
    public string? Message { get; set; }
}
