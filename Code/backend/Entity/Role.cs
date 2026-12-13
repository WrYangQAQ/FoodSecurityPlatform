namespace FSSystem.Entity;

public class Role
{
    // 主键
    public int Id { get; set; }

    // FARMER/ENTERPRISE/INSPECTOR/REGULATOR/CONSUMER/ADMIN
    public string Code { get; set; } = null!;

    // 角色名称
    public string Name { get; set; } = null!;

    // 描述
    public string? Description { get; set; }
}
