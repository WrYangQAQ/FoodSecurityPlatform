using System.Data;
using FSSystem.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FSSystem.Repository;

// 仓储基类：共享同一个请求作用域的数据库上下文与事务
public abstract class RepositoryBase
{
    // 当前请求共享的数据库上下文
    protected readonly FoodSecurityDbContext Db;

    protected RepositoryBase(FoodSecurityDbContext db)
    {
        Db = db;
    }

    // 保存当前上下文中的全部变更
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return Db.SaveChangesAsync(cancellationToken);
    }

    // 开启数据库事务，供跨仓储的业务操作共同提交或回滚
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Db.Database.BeginTransactionAsync(cancellationToken);
    }

    // 开启指定隔离级别的事务，用于一致性快照读取
    public Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        return Db.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
    }

    // 清理变更跟踪，事务回滚后避免脏实体影响后续操作
    public void ClearTracking()
    {
        Db.ChangeTracker.Clear();
    }
}
