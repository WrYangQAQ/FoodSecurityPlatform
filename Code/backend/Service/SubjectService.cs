using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;

namespace FSSystem.Service;

// 主体档案服务：资料维护、资质上传、监管审核与列表查询
public class SubjectService
{
    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储
    private readonly UserRepository _userRepository;

    // 文件存储服务
    private readonly FileStorageService _fileStorage;

    // 审计日志服务
    private readonly AuditService _auditService;

    // 单个主体允许上传的资质附件数量上限
    private const int MaxQualifications = 5;

    public SubjectService(SubjectRepository subjectRepository, UserRepository userRepository,
        FileStorageService fileStorage, AuditService auditService)
    {
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _fileStorage = fileStorage;
        _auditService = auditService;
    }

    // 查询当前登录账号关联的主体档案
    public async Task<SubjectDto> GetMineAsync(long userId, CancellationToken cancellationToken = default)
    {
        var subject = await GetOwnSubjectAsync(userId, cancellationToken);
        return await MapAsync(subject, cancellationToken);
    }

    // 监管人员按 Id 查询主体档案
    public async Task<SubjectDto> GetByIdAsync(long subjectId, CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.FindByIdAsync(subjectId, false, cancellationToken)
            ?? throw BusinessException.NotFound("主体不存在");

        return await MapAsync(subject, cancellationToken);
    }

    // 获取当前账号的主体实体，供其他服务做归属校验
    public async Task<Subject> GetOwnSubjectAsync(long userId, CancellationToken cancellationToken = default)
    {
        return await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
    }

    // 修改主体资料，已审核通过的主体修改后需要重新审核
    public async Task UpdateMineAsync(long userId, SubjectUpdateRequest request, CancellationToken cancellationToken = default)
    {
        // 与审核操作共用主体行锁，防止“先读到待审核、审核通过后再写入新资料”绕过审核
        await using var transaction = await _subjectRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var name = request.Name.Trim();
            // null 表示本次未修改并保留原值，空字符串才表示明确清空
            var licenseNo = request.LicenseNo == null ? subject.LicenseNo : NormalizeOptional(request.LicenseNo);
            var address = NormalizeOptional(request.Address);
            var contactPhone = request.ContactPhone == null ? subject.ContactPhone : NormalizeOptional(request.ContactPhone);
            var changed = subject.Name != name
                || subject.LicenseNo != licenseNo
                || subject.Address != address
                || subject.ContactPhone != contactPhone;

            subject.Name = name;
            subject.LicenseNo = licenseNo;
            subject.Address = address;
            subject.ContactPhone = contactPhone;

            // 资料确有变化时递增版本，并回到待审核
            if (changed)
            {
                subject.Version++;

                if (subject.AuditStatus != SubjectAuditStatus.Pending)
                {
                    subject.AuditStatus = SubjectAuditStatus.Pending;
                    subject.AuditRemark = "主体资料发生变更，等待重新审核";
                    subject.AuditedBy = null;
                    subject.AuditedAt = null;
                }
            }

            await _subjectRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(userId, null, "UPDATE_SUBJECT", "Subject", "Subject", subject.Id.ToString(), $"修改主体资料：{subject.Name}");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 上传主体资质附件，先整体校验再写入，失败时回滚数据库并清理已保存文件
    public async Task<List<QualificationDto>> UploadQualificationsAsync(long userId, IFormFileCollection files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            throw new BusinessException("请选择需要上传的资质文件");
        }

        // 先确认账号关联主体并完成全部文件校验，避免部分写入
        var subjectSnapshot = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

        foreach (var file in files)
        {
            await _fileStorage.ValidateAsync(file, FileCategory.Any, cancellationToken);
        }

        var savedPaths = new List<string>();
        var uploaded = new List<QualificationDto>();
        await using var transaction = await _subjectRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 锁主体行后重新读取并复核数量，避免与审核或并发上传交错
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var existing = await _subjectRepository.ListQualificationsAsync(subject.Id, cancellationToken);
            if (existing.Count + files.Count > MaxQualifications)
            {
                throw new BusinessException($"资质附件最多保留 {MaxQualifications} 个");
            }

            foreach (var file in files)
            {
                var stored = await _fileStorage.SaveAsync(file, FileCategory.Any, cancellationToken);
                savedPaths.Add(stored.RelativePath);

                var qualification = new SubjectQualification
                {
                    SubjectId = subject.Id,
                    OriginalFileName = stored.OriginalFileName,
                    StoredFileName = stored.StoredFileName,
                    FilePath = stored.RelativePath,
                    FileType = stored.FileType,
                    FileSize = stored.FileSize,
                    FileHash = stored.FileHash,
                    UploadedAt = DateTime.UtcNow,
                };

                await _subjectRepository.AddQualificationAsync(qualification, cancellationToken);
                uploaded.Add(MapQualification(qualification));
            }

            // 资质附件变化后递增版本，并回到待审核，避免审核绑定到旧材料
            subject.Version++;

            if (subject.AuditStatus != SubjectAuditStatus.Pending)
            {
                subject.AuditStatus = SubjectAuditStatus.Pending;
                subject.AuditRemark = "补充资质材料，等待重新审核";
                subject.AuditedBy = null;
                subject.AuditedAt = null;
            }

            await _subjectRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch
        {
            if (!committed)
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch
                {
                    // 回滚异常仍需继续清理本次已保存的资质文件
                }

                foreach (var path in savedPaths)
                {
                    _fileStorage.Delete(path);
                }
            }

            throw;
        }

        await _auditService.SuccessAsync(userId, null, "UPLOAD_QUALIFICATION", "Subject", "Subject", subjectSnapshot.Id.ToString(), $"上传 {uploaded.Count} 个资质附件");
        return uploaded;
    }

    // 删除主体资质附件，同时清理磁盘文件，并像修改资料一样回到待审核
    public async Task DeleteQualificationAsync(long userId, long qualificationId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _subjectRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 锁主体行后重新读取，避免与审核或其他资质变更并发覆盖
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var qualification = await _subjectRepository.FindQualificationAsync(qualificationId, true, cancellationToken)
                ?? throw BusinessException.NotFound("资质附件不存在");

            if (qualification.SubjectId != subject.Id)
            {
                await _auditService.ForbiddenAsync(userId, null, "DELETE_QUALIFICATION", "Subject", "Qualification", qualificationId.ToString(), "尝试删除其他主体的资质附件");
                throw BusinessException.Forbidden("无权删除其他主体的资质附件");
            }

            await _subjectRepository.RemoveQualificationAsync(qualification, cancellationToken);

            // 删除资质后递增版本并回到待审核，避免资质缺失仍继续业务
            subject.Version++;

            if (subject.AuditStatus != SubjectAuditStatus.Pending)
            {
                subject.AuditStatus = SubjectAuditStatus.Pending;
                subject.AuditRemark = "删除资质附件，等待重新审核";
                subject.AuditedBy = null;
                subject.AuditedAt = null;
            }

            await _subjectRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            _fileStorage.Delete(qualification.FilePath);
            await _auditService.SuccessAsync(userId, null, "DELETE_QUALIFICATION", "Subject", "Qualification", qualificationId.ToString(), "删除资质附件，主体转为待审核");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 监管人员审核主体资质，通过后账号可以正常登录
    public async Task AuditAsync(long regulatorId, string? regulatorName, long subjectId, SubjectAuditRequest request, CancellationToken cancellationToken = default)
    {
        var snapshot = await _subjectRepository.FindByIdAsync(subjectId, false, cancellationToken)
            ?? throw BusinessException.NotFound("主体不存在");

        // 统一按“用户行 → 主体行”的顺序加锁，避免与登录（用户锁后读主体）形成死锁
        await using var transaction = await _subjectRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 审核结论必须显式提供，不能把遗漏字段当成驳回
            var approved = request.Approved
                ?? throw new BusinessException("请选择审核结论");

            _ = await _userRepository.LockUserRowAsync(snapshot.UserId, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");
            _ = await _subjectRepository.LockByIdAsync(subjectId, cancellationToken)
                ?? throw BusinessException.NotFound("主体不存在");

            // 持锁后重新读取主体，审核结论基于最新资料
            var subject = await _subjectRepository.FindByIdAsync(subjectId, true, cancellationToken)
                ?? throw BusinessException.NotFound("主体不存在");

            // 审核请求必须绑定监管人员查看的资料版本，版本变化后拒绝审核
            if (subject.Version != request.Version)
            {
                throw BusinessException.Conflict("主体资料已更新，请刷新后重新审核");
            }

            if (subject.AuditStatus == SubjectAuditStatus.Approved && approved)
            {
                throw BusinessException.Conflict("该主体已审核通过");
            }

            subject.AuditStatus = approved ? SubjectAuditStatus.Approved : SubjectAuditStatus.Rejected;
            subject.AuditRemark = NormalizeOptional(request.Remark);
            subject.AuditedBy = regulatorId;
            subject.AuditedAt = DateTime.UtcNow;

            // 审核通过后同步放开账号登录限制
            var user = await _userRepository.FindByIdAsync(subject.UserId, true, cancellationToken);
            if (user != null)
            {
                if (approved && user.Status == UserStatus.PendingReview)
                {
                    user.Status = UserStatus.Active;
                }

                user.UpdatedAt = DateTime.UtcNow;
            }

            await _subjectRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            var action = approved ? "APPROVE_SUBJECT" : "REJECT_SUBJECT";
            await _auditService.SuccessAsync(regulatorId, regulatorName, action, "Subject", "Subject", subject.Id.ToString(),
                $"{subject.Name} 审核结果：{EnumText.SubjectAuditStatus(subject.AuditStatus)}");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 下载资质附件，主体本人与监管人员可访问
    public async Task<(Stream Stream, string FileName, string ContentType)> DownloadQualificationAsync(long qualificationId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var qualification = await _subjectRepository.FindQualificationAsync(qualificationId, false, cancellationToken)
            ?? throw BusinessException.NotFound("资质附件不存在");

        if (!isStaff)
        {
            var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
            if (subject == null || subject.Id != qualification.SubjectId)
            {
                await _auditService.ForbiddenAsync(userId, null, "DOWNLOAD_QUALIFICATION", "Subject", "Qualification", qualificationId.ToString(), "尝试下载其他主体的资质附件");
                throw BusinessException.Forbidden("无权下载其他主体的资质附件");
            }
        }

        var (stream, _) = _fileStorage.OpenRead(qualification.FilePath);
        return (stream, qualification.OriginalFileName, GetContentType(qualification.FileType));
    }

    // 根据扩展名返回下载内容类型
    private static string GetContentType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream",
        };
    }

    // 分页查询主体列表，供监管端审核管理
    public async Task<PagedResult<SubjectDto>> ListAsync(SubjectQuery query, CancellationToken cancellationToken = default)
    {
        var (subjects, usernames, total) = await _subjectRepository.ListAsync(query, cancellationToken);
        var items = new List<SubjectDto>(subjects.Count);

        foreach (var subject in subjects)
        {
            items.Add(await MapAsync(subject, cancellationToken, usernames.GetValueOrDefault(subject.UserId)));
        }

        return PagedResult<SubjectDto>.Create(items, total, query);
    }

    // 把主体实体映射为接口输出模型，敏感字段脱敏
    private async Task<SubjectDto> MapAsync(Subject subject, CancellationToken cancellationToken, string? username = null)
    {
        if (username == null)
        {
            var user = await _userRepository.FindByIdAsync(subject.UserId, false, cancellationToken);
            username = user?.Username;
        }

        string? auditorName = null;
        if (subject.AuditedBy.HasValue)
        {
            var auditor = await _userRepository.FindByIdAsync(subject.AuditedBy.Value, false, cancellationToken);
            auditorName = auditor?.RealName ?? auditor?.Username;
        }

        var qualifications = await _subjectRepository.ListQualificationsAsync(subject.Id, cancellationToken);

        return new SubjectDto
        {
            Id = subject.Id,
            UserId = subject.UserId,
            Username = username ?? string.Empty,
            SubjectType = subject.SubjectType,
            SubjectTypeText = EnumText.SubjectType(subject.SubjectType),
            Name = subject.Name,
            LicenseNoMasked = MaskHelper.License(subject.LicenseNo),
            Address = subject.Address,
            ContactPhoneMasked = MaskHelper.Phone(subject.ContactPhone),
            AuditStatus = subject.AuditStatus,
            AuditStatusText = EnumText.SubjectAuditStatus(subject.AuditStatus),
            Version = subject.Version,
            AuditRemark = subject.AuditRemark,
            AuditorName = auditorName,
            AuditedAt = subject.AuditedAt,
            CreatedAt = subject.CreatedAt,
            Qualifications = qualifications.Select(MapQualification).ToList(),
        };
    }

    // 映射资质附件信息
    private static QualificationDto MapQualification(SubjectQualification qualification)
    {
        return new QualificationDto
        {
            Id = qualification.Id,
            OriginalFileName = qualification.OriginalFileName,
            FileType = qualification.FileType,
            FileSize = qualification.FileSize,
            FileHashShort = MaskHelper.ShortHash(qualification.FileHash, 12) ?? string.Empty,
            UploadedAt = qualification.UploadedAt,
            DownloadUrl = $"/api/subjects/qualifications/{qualification.Id}/file",
        };
    }

    // 可选字段做去空格与空值规范化
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
