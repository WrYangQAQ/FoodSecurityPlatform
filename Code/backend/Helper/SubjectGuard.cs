using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;

namespace FSSystem.Helper;

// 主体资质守卫：集中判断业务写操作是否允许待审核/驳回主体执行
public static class SubjectGuard
{
    // 校验主体存在且审核通过，否则抛出越权异常
    public static Subject EnsureApproved(Subject? subject, string action)
    {
        if (subject == null)
        {
            throw BusinessException.Forbidden("当前账号未关联主体档案");
        }

        if (subject.AuditStatus != SubjectAuditStatus.Approved)
        {
            throw BusinessException.Forbidden($"主体资质未通过审核或已失效，暂不能{action}");
        }

        return subject;
    }
}
