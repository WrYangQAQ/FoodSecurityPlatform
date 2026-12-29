using FSSystem.Entity;
using FSSystem.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FSSystem.Config;

public class FoodSecurityDbContext(DbContextOptions<FoodSecurityDbContext> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<SubjectQualification> SubjectQualifications => Set<SubjectQualification>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<BatchParticipant> BatchParticipants => Set<BatchParticipant>();
    public DbSet<StageRecord> StageRecords => Set<StageRecord>();
    public DbSet<StageAttachment> StageAttachments => Set<StageAttachment>();
    public DbSet<HashChainRecord> HashChainRecords => Set<HashChainRecord>();
    public DbSet<TraceCode> TraceCodes => Set<TraceCode>();
    public DbSet<QueryRecord> QueryRecords => Set<QueryRecord>();
    public DbSet<InspectionReport> InspectionReports => Set<InspectionReport>();
    public DbSet<Recall> Recalls => Set<Recall>();
    public DbSet<RecallNotification> RecallNotifications => Set<RecallNotification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BackupRecord> BackupRecords => Set<BackupRecord>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        // 显式关系避免按约定产生影子外键；不配置导航属性，后续可按查询需求添加。
        Fk<UserRole, User>(m, x => x.UserId); Fk<UserRole, Role>(m, x => x.RoleId);
        Fk<RefreshToken, User>(m, x => x.UserId);
        Fk<Subject, User>(m, x => x.UserId); Fk<Subject, User>(m, x => x.AuditedBy);
        Fk<SubjectQualification, Subject>(m, x => x.SubjectId, DeleteBehavior.Cascade);
        Fk<ProductCategory, ProductCategory>(m, x => x.ParentId);
        Fk<Product, Subject>(m, x => x.SubjectId); Fk<Product, ProductCategory>(m, x => x.CategoryId);
        Fk<Batch, Product>(m, x => x.ProductId); Fk<Batch, User>(m, x => x.CreatedBy);
        Fk<BatchParticipant, Batch>(m, x => x.BatchId, DeleteBehavior.Cascade); Fk<BatchParticipant, Subject>(m, x => x.SubjectId); Fk<BatchParticipant, User>(m, x => x.AuthorizedBy);
        Fk<StageRecord, Batch>(m, x => x.BatchId, DeleteBehavior.Cascade); Fk<StageRecord, User>(m, x => x.OperatorUserId); Fk<StageRecord, Subject>(m, x => x.OperatorSubjectId); Fk<StageRecord, StageRecord>(m, x => x.CorrectsRecordId);
        Fk<StageAttachment, StageRecord>(m, x => x.StageRecordId, DeleteBehavior.Cascade);
        Fk<HashChainRecord, Batch>(m, x => x.BatchId); Fk<HashChainRecord, User>(m, x => x.CreatedBy);
        Fk<TraceCode, Batch>(m, x => x.BatchId, DeleteBehavior.Cascade);
        Fk<InspectionReport, Batch>(m, x => x.BatchId); Fk<InspectionReport, Subject>(m, x => x.InspectionSubjectId); Fk<InspectionReport, User>(m, x => x.UploadedBy); Fk<InspectionReport, User>(m, x => x.VerifiedBy);
        Fk<Recall, Batch>(m, x => x.BatchId); Fk<Recall, User>(m, x => x.CreatedBy);
        Fk<RecallNotification, Recall>(m, x => x.RecallId, DeleteBehavior.Cascade); Fk<RecallNotification, User>(m, x => x.TargetUserId);
        Fk<BackupRecord, User>(m, x => x.CreatedBy);

        m.Entity<Role>().HasIndex(x => x.Code).IsUnique();
        m.Entity<User>().HasIndex(x => x.Username).IsUnique();
        m.Entity<Product>().HasIndex(x => new { x.SubjectId, x.Name }).IsUnique();
        m.Entity<UserRole>().HasIndex(x => new { x.UserId, x.RoleId }).IsUnique();
        m.Entity<RefreshToken>().HasIndex(x => x.TokenHash).IsUnique(); m.Entity<RefreshToken>().HasIndex(x => x.ExpiresAt);
        m.Entity<Subject>().HasIndex(x => x.UserId).IsUnique();
        m.Entity<SubjectQualification>().HasIndex(x => x.StoredFileName).IsUnique();
        m.Entity<ProductCategory>().HasIndex(x => x.Code).IsUnique();
        m.Entity<Batch>().HasIndex(x => x.BatchNo).IsUnique();
        m.Entity<BatchParticipant>().HasIndex(x => new { x.BatchId, x.SubjectId, x.RoleInBatch }).IsUnique();
        m.Entity<StageRecord>().HasIndex(x => new { x.BatchId, x.StageType });
        m.Entity<StageRecord>().ToTable(t => t.HasCheckConstraint("CK_StageRecords_CorrectsRecordId", "[CorrectsRecordId] IS NULL OR [CorrectsRecordId] <> [Id]"));
        m.Entity<StageAttachment>().HasIndex(x => x.StoredFileName).IsUnique();
        m.Entity<HashChainRecord>().HasIndex(x => new { x.BatchId, x.SeqNo }).IsUnique(); m.Entity<HashChainRecord>().HasIndex(x => x.EvidenceNo).IsUnique();
        // 一次性业务记录在数据库层保证只能有一条存证，核验与召回完成属于可重复事件不在此列
        m.Entity<HashChainRecord>().HasIndex(x => new { x.BizType, x.BizId })
            .IsUnique().HasFilter("[BizType] IN (1, 2, 3, 5)").HasDatabaseName("UX_HashChainRecords_OneTimeBiz");
        m.Entity<TraceCode>().HasIndex(x => x.Code).IsUnique();
        m.Entity<QueryRecord>().HasIndex(x => x.QueryTime); m.Entity<QueryRecord>().HasIndex(x => x.BatchId); m.Entity<QueryRecord>().HasIndex(x => x.InputCodeHash);
        m.Entity<InspectionReport>().HasIndex(x => x.ReportNo).IsUnique(); m.Entity<InspectionReport>().HasIndex(x => x.StoredFileName).IsUnique();
        m.Entity<Recall>().HasIndex(x => x.RecallNo).IsUnique(); m.Entity<Recall>().HasIndex(x => new { x.BatchId, x.Status }); m.Entity<Recall>().HasIndex(x => x.BatchId).IsUnique().HasFilter("[Status] = 0").HasDatabaseName("UX_Recalls_BatchId_Active");
        m.Entity<AuditLog>().HasIndex(x => x.CreatedAt); m.Entity<AuditLog>().HasIndex(x => new { x.UserId, x.Action }); m.Entity<AuditLog>().HasIndex(x => x.Result);
        m.Entity<BackupRecord>().HasIndex(x => x.CreatedAt);
        m.Entity<Batch>().Property(x => x.Quantity).HasPrecision(18, 2);
        m.Entity<Product>().Property(x => x.Enabled).HasDefaultValue(true);
        m.Entity<HashChainRecord>().Property(x => x.PayloadVersion).HasDefaultValue(1); m.Entity<HashChainRecord>().Property(x => x.HashFormatVersion).HasDefaultValue(1);
        m.Entity<RecallNotification>().Property(x => x.Channel).HasDefaultValue(NotificationChannel.InApp).HasSentinel((NotificationChannel)0);
        m.Entity<BackupRecord>().Property(x => x.BackupType).HasDefaultValue(BackupType.Full).HasSentinel((BackupType)0);

        Lengths<Role>(m, "Code:32,Name:32,Description:255");
        Lengths<User>(m, "Username:50,PasswordHash:256,RealName:50");
        Lengths<RefreshToken>(m, "CreatedByIp:45,UserAgent:255,RetryRequestId:128");
        Lengths<Subject>(m, "Name:100,LicenseNo:50,Address:255,ContactPhone:20,AuditRemark:255");
        Lengths<SubjectQualification>(m, "OriginalFileName:255,StoredFileName:100,FilePath:500,FileType:20");
        Lengths<ProductCategory>(m, "Name:50,Code:32");
        Lengths<Product>(m, "Name:100,Spec:50,Origin:255,Description:500,ImageUrl:500");
        Lengths<Batch>(m, "BatchNo:50,Unit:10,OriginSnapshot:255,ProductNameSnapshot:100,SpecSnapshot:50");
        Lengths<StageRecord>(m, "Remark:500");
        Lengths<StageAttachment>(m, "OriginalFileName:255,StoredFileName:100,FilePath:500,FileType:20");
        Lengths<HashChainRecord>(m, "EvidenceNo:64"); Lengths<TraceCode>(m, "Code:64,QrContent:500");
        Lengths<QueryRecord>(m, "InputCodeMasked:32,QueryIp:45,UserAgent:255");
        Lengths<InspectionReport>(m, "ReportNo:50,ReportName:100,OriginalFileName:255,StoredFileName:100,FilePath:500,FileType:20,VerifyRemark:255");
        Lengths<Recall>(m, "RecallNo:50,Reason:500"); Lengths<RecallNotification>(m, "TargetContact:100,NotifyContent:500");
        Lengths<AuditLog>(m, "Username:50,Action:50,Module:50,TargetType:50,TargetId:64,ErrorCode:50,Detail:1000,Ip:45,UserAgent:255");
        Lengths<BackupRecord>(m, "BackupName:100,FilePath:500,ErrorMessage:500");
        Hashes<RefreshToken>(m, "TokenHash", "ReplacedByTokenHash"); Hashes<SubjectQualification>(m, "FileHash"); Hashes<StageAttachment>(m, "FileHash");
        Hashes<HashChainRecord>(m, "PayloadHash", "PrevHash", "BlockHash"); Hashes<QueryRecord>(m, "InputCodeHash"); Hashes<InspectionReport>(m, "FileHash"); Hashes<BackupRecord>(m, "Checksum");

        m.Entity<Role>().HasData(new Role { Id = 1, Code = "FARMER", Name = "农户" }, new Role { Id = 2, Code = "ENTERPRISE", Name = "企业" }, new Role { Id = 3, Code = "INSPECTOR", Name = "检测机构" }, new Role { Id = 4, Code = "REGULATOR", Name = "监管人员" }, new Role { Id = 5, Code = "CONSUMER", Name = "消费者" }, new Role { Id = 6, Code = "ADMIN", Name = "管理员" });
        m.Entity<ProductCategory>().HasData(new ProductCategory { Id = 1, Code = "VEG", Name = "蔬菜" }, new ProductCategory { Id = 2, Code = "FRUIT", Name = "水果" }, new ProductCategory { Id = 3, Code = "MEAT", Name = "畜禽" }, new ProductCategory { Id = 4, Code = "FISH", Name = "水产" }, new ProductCategory { Id = 5, Code = "GRAIN", Name = "粮油" });
    }

    private static void Fk<T, TPrincipal>(ModelBuilder m, System.Linq.Expressions.Expression<Func<T, object?>> key, DeleteBehavior behavior = DeleteBehavior.Restrict) where T : class where TPrincipal : class => m.Entity<T>().HasOne<TPrincipal>().WithMany().HasForeignKey(key).OnDelete(behavior);
    private static void Lengths<T>(ModelBuilder m, string definitions) where T : class { foreach (var item in definitions.Split(',')) { var pair = item.Split(':'); m.Entity<T>().Property<string>(pair[0]).HasMaxLength(int.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture)); } }
    private static void Hashes<T>(ModelBuilder m, params string[] names) where T : class { foreach (var name in names) m.Entity<T>().Property<string>(name).HasColumnType("char(64)"); }
}
