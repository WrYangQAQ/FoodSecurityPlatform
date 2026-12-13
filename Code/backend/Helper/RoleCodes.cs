namespace FSSystem.Helper;

// 角色编码常量，与 Roles 表种子数据一一对应
public static class RoleCodes
{
    // 农户
    public const string Farmer = "FARMER";

    // 生产企业
    public const string Enterprise = "ENTERPRISE";

    // 检测机构
    public const string Inspector = "INSPECTOR";

    // 监管人员
    public const string Regulator = "REGULATOR";

    // 消费者
    public const string Consumer = "CONSUMER";

    // 系统管理员
    public const string Admin = "ADMIN";

    // 需要主体资质的生产经营类角色
    public static readonly string[] SubjectRoles = [Farmer, Enterprise, Inspector];

    // 具备监管与审核权限的角色
    public static readonly string[] StaffRoles = [Regulator, Admin];
}
