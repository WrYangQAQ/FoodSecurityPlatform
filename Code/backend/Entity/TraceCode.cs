using FSSystem.Enums;

namespace FSSystem.Entity;

public class TraceCode
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 唯一码
    public string Code { get; set; } = null!;

    // 二维码内容（URL + code）
    public string QrContent { get; set; } = null!;

    // 0未激活 1已激活
    public TraceCodeStatus Status { get; set; }

    // 生成时间
    public DateTime CreatedAt { get; set; }
}
