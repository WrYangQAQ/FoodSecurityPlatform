using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FSSystem.Service;

// 批次校验的一致性读快照，存证、环节、报告与召回来自同一数据库时点
public sealed class BatchChainSnapshot
{
    // 批次
    public Batch Batch { get; init; } = null!;

    // 批次存证，按链序号升序
    public List<HashChainRecord> Records { get; init; } = [];

    // 批次产品
    public Product? Product { get; init; }

    // 环节记录，包含草稿
    public List<StageRecord> Stages { get; init; } = [];

    // 环节附件
    public Dictionary<long, List<StageAttachment>> StageAttachments { get; init; } = [];

    // 检测报告
    public List<InspectionReport> Reports { get; init; } = [];

    // 召回单
    public List<Recall> Recalls { get; init; } = [];

    // 主体名称快照，按主体 Id 索引
    public Dictionary<long, string> SubjectNames { get; init; } = new();

    // 用户展示名称快照，按用户 Id 索引
    public Dictionary<long, string> UserNames { get; init; } = new();

    // 分类名称快照，按分类 Id 索引
    public Dictionary<int, string> CategoryNames { get; init; } = new();
}

// 哈希链存证服务：负责快照规范化、摘要计算、链上追加与完整性校验
public class HashChainService
{
    // 存证仓储
    private readonly HashChainRepository _chainRepository;

    // 批次仓储，用于锁定批次行与重建批次快照
    private readonly BatchRepository _batchRepository;

    // 环节记录仓储，用于重建环节快照
    private readonly StageRecordRepository _stageRepository;

    // 检测报告仓储，用于重建报告快照
    private readonly InspectionRepository _inspectionRepository;

    // 召回仓储，用于重建召回快照
    private readonly RecallRepository _recallRepository;

    // 产品仓储，用于补全批次快照中的产品名称
    private readonly ProductRepository _productRepository;

    // 主体仓储，用于在同一快照内补齐主体名称
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储，用于补全存证写入人名称
    private readonly UserRepository _userRepository;

    // 文件存储服务，用于读取附件并重算文件摘要
    private readonly FileStorageService _fileStorage;

    // 创世块的前置摘要，固定为 64 个 0
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public HashChainService(
        HashChainRepository chainRepository,
        BatchRepository batchRepository,
        StageRecordRepository stageRepository,
        InspectionRepository inspectionRepository,
        RecallRepository recallRepository,
        ProductRepository productRepository,
        SubjectRepository subjectRepository,
        UserRepository userRepository,
        FileStorageService fileStorage)
    {
        _chainRepository = chainRepository;
        _batchRepository = batchRepository;
        _stageRepository = stageRepository;
        _inspectionRepository = inspectionRepository;
        _recallRepository = recallRepository;
        _productRepository = productRepository;
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _fileStorage = fileStorage;
    }

    // 在调用方事务内为批次追加一条存证，返回写入的存证记录
    public async Task<HashChainRecord> AppendAsync(long batchId, ChainBusinessType bizType, long bizId,
        IReadOnlyDictionary<string, object?> payload, long createdBy, CancellationToken cancellationToken = default)
    {
        // 始终先锁定批次行，避免并发追加读到同一个链尾
        var batch = await _batchRepository.LockRowAsync(batchId, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        // 读取当前链尾，确定新序号与前序摘要
        var last = await _chainRepository.FindLastAsync(batchId, cancellationToken);
        var seqNo = (last?.SeqNo ?? 0) + 1;
        var prevHash = last?.BlockHash ?? GenesisHash;

        // 规范化快照并计算两级摘要，块摘要与记录使用同一个 PayloadVersion
        var canonical = CanonicalJson.Serialize(payload);
        var payloadHash = HashHelper.Sha256Hex(canonical);
        var blockHash = ComputeBlockHash(batch.Id, seqNo, bizType, bizId, PayloadSchemaVersion, payloadHash, prevHash);

        var record = new HashChainRecord
        {
            BatchId = batch.Id,
            SeqNo = seqNo,
            BizType = bizType,
            BizId = bizId,
            EvidenceNo = BuildEvidenceNo(batch.Id, seqNo),
            CanonicalPayload = canonical,
            PayloadVersion = PayloadSchemaVersion,
            HashFormatVersion = 1,
            PayloadHash = payloadHash,
            PrevHash = prevHash,
            BlockHash = blockHash,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
        };

        try
        {
            await _chainRepository.AddAsync(record, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            // 唯一索引兜底：同一业务记录重复存证或链序号被并发占用时转为业务冲突
            throw new BusinessException("该业务记录已存在存证，请勿重复提交", FSSystem.Enum.ResponseCode.Conflict);
        }

        return record;
    }

    // 计算块摘要：把格式版本、批次、序号、业务类型、业务 Id、快照摘要与前置摘要组成数组后取 SHA-256
    public static string ComputeBlockHash(long batchId, int seqNo, ChainBusinessType bizType, long bizId,
        int payloadVersion, string payloadHash, string prevHash)
    {
        var input = string.Create(CultureInfo.InvariantCulture,
            $"[1,{batchId},{seqNo},{(byte)bizType},{bizId},{payloadVersion},\"{payloadHash}\",\"{prevHash}\"]");
        return HashHelper.Sha256Hex(input);
    }

    // 生成存证编号，批次与序号确定后编号唯一且可读
    public static string BuildEvidenceNo(long batchId, int seqNo)
    {
        return string.Create(CultureInfo.InvariantCulture, $"EV{batchId:D10}{seqNo:D6}");
    }

    // 业务快照结构版本：v2 起批次创建快照包含产品规格，并强制使用批次快照字段
    public const int PayloadSchemaVersion = 2;

    // 构造 v2 批次创建快照，产品名称与规格均使用批次创建时固化的快照
    public static Dictionary<string, object?> BuildBatchPayload(Batch batch, Product product)
    {
        return BuildBatchPayload(batch, product.SubjectId);
    }

    // 构造 v2 批次创建快照，主体 Id 由调用方提供
    public static Dictionary<string, object?> BuildBatchPayload(Batch batch, long subjectId)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["BatchNo"] = batch.BatchNo,
            ["ProductId"] = batch.ProductId,
            ["ProductName"] = batch.ProductNameSnapshot,
            ["Spec"] = batch.SpecSnapshot,
            ["SubjectId"] = subjectId,
            ["ProductionDate"] = batch.ProductionDate,
            ["ExpiryDate"] = batch.ExpiryDate,
            ["Quantity"] = batch.Quantity,
            ["Unit"] = batch.Unit,
            ["OriginSnapshot"] = batch.OriginSnapshot,
            ["CreatedBy"] = batch.CreatedBy,
            ["CreatedAt"] = batch.CreatedAt,
        };
    }

    // 构造 v1 批次创建快照，用于兼容历史存证（历史快照没有规格字段）
    public static Dictionary<string, object?> BuildBatchPayloadV1(Batch batch, string productName, long subjectId)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["BatchNo"] = batch.BatchNo,
            ["ProductId"] = batch.ProductId,
            ["ProductName"] = productName,
            ["SubjectId"] = subjectId,
            ["ProductionDate"] = batch.ProductionDate,
            ["ExpiryDate"] = batch.ExpiryDate,
            ["Quantity"] = batch.Quantity,
            ["Unit"] = batch.Unit,
            ["OriginSnapshot"] = batch.OriginSnapshot,
            ["CreatedBy"] = batch.CreatedBy,
            ["CreatedAt"] = batch.CreatedAt,
        };
    }

    // 构造环节记录的规范化快照，附件按服务端文件名排序后计入摘要
    public static Dictionary<string, object?> BuildStagePayload(StageRecord stage, IReadOnlyCollection<StageAttachment> attachments)
    {
        var files = attachments
            .OrderBy(item => item.StoredFileName, StringComparer.Ordinal)
            .Select(item => new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["StoredFileName"] = item.StoredFileName,
                ["FileHash"] = item.FileHash,
            })
            .ToList();

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["StageRecordId"] = stage.Id,
            ["BatchId"] = stage.BatchId,
            ["StageType"] = (byte)stage.StageType,
            ["RecordTime"] = stage.RecordTime,
            ["OperatorUserId"] = stage.OperatorUserId,
            ["OperatorSubjectId"] = stage.OperatorSubjectId,
            ["PayloadJson"] = CanonicalJson.Normalize(stage.PayloadJson),
            ["Remark"] = stage.Remark,
            ["Attachments"] = files,
            ["CorrectsRecordId"] = stage.CorrectsRecordId,
            ["CreatedAt"] = stage.CreatedAt,
        };
    }

    // 构造检测报告提交的规范化快照
    public static Dictionary<string, object?> BuildReportPayload(InspectionReport report)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ReportId"] = report.Id,
            ["BatchId"] = report.BatchId,
            ["ReportNo"] = report.ReportNo,
            ["ReportName"] = report.ReportName,
            ["InspectionSubjectId"] = report.InspectionSubjectId,
            ["InspectedAt"] = report.InspectedAt,
            ["Conclusion"] = (byte)report.Conclusion,
            ["ItemsJson"] = CanonicalJson.Normalize(report.ItemsJson),
            ["StoredFileName"] = report.StoredFileName,
            ["FileHash"] = report.FileHash,
            ["UploadedBy"] = report.UploadedBy,
            ["UploadedAt"] = report.UploadedAt,
        };
    }

    // 构造报告核验事件的规范化快照
    public static Dictionary<string, object?> BuildReportVerifyPayload(InspectionReport report)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ReportId"] = report.Id,
            ["BatchId"] = report.BatchId,
            ["VerifyStatus"] = (byte)report.VerifyStatus,
            ["VerifyRemark"] = report.VerifyRemark,
            ["VerifiedBy"] = report.VerifiedBy,
            ["VerifiedAt"] = report.VerifiedAt,
        };
    }

    // 构造召回创建事件的规范化快照
    public static Dictionary<string, object?> BuildRecallPayload(Recall recall)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["RecallId"] = recall.Id,
            ["BatchId"] = recall.BatchId,
            ["RecallNo"] = recall.RecallNo,
            ["Reason"] = recall.Reason,
            ["Level"] = (byte)recall.Level,
            ["CreatedBy"] = recall.CreatedBy,
            ["CreatedAt"] = recall.CreatedAt,
        };
    }

    // 构造召回完成事件的规范化快照
    public static Dictionary<string, object?> BuildRecallCompletePayload(Recall recall, long operatorUserId)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["RecallId"] = recall.Id,
            ["BatchId"] = recall.BatchId,
            ["CompletedAt"] = recall.CompletedAt,
            ["OperatorUserId"] = operatorUserId,
        };
    }

    // 读取批次链摘要
    public async Task<ChainSummaryDto> GetSummaryAsync(long batchId, CancellationToken cancellationToken = default)
    {
        var records = await _chainRepository.ListByBatchAsync(batchId, cancellationToken);
        var last = records.LastOrDefault();
        return new ChainSummaryDto
        {
            BatchId = batchId,
            RecordCount = records.Count,
            HeadHash = records.FirstOrDefault()?.BlockHash,
            TailHash = last?.BlockHash,
            LastEvidenceNo = last?.EvidenceNo,
            LastRecordedAt = last?.CreatedAt,
        };
    }

    // 查询批次全部存证
    public async Task<List<ChainRecordDto>> ListRecordsAsync(long batchId, CancellationToken cancellationToken = default)
    {
        var records = await _chainRepository.ListByBatchAsync(batchId, cancellationToken);
        var users = new Dictionary<long, string>();

        var result = new List<ChainRecordDto>(records.Count);
        foreach (var record in records)
        {
            if (!users.TryGetValue(record.CreatedBy, out var creatorName))
            {
                var user = await _userRepository.FindByIdAsync(record.CreatedBy, false, cancellationToken);
                creatorName = user?.RealName ?? user?.Username ?? string.Empty;
                users[record.CreatedBy] = creatorName;
            }

            result.Add(MapRecord(record, creatorName));
        }

        return result;
    }

    // 按存证编号查询单条存证
    public async Task<ChainRecordDto?> FindByEvidenceNoAsync(string evidenceNo, CancellationToken cancellationToken = default)
    {
        var record = await _chainRepository.FindByEvidenceNoAsync(evidenceNo, cancellationToken);
        if (record == null)
        {
            return null;
        }

        var user = await _userRepository.FindByIdAsync(record.CreatedBy, false, cancellationToken);
        return MapRecord(record, user?.RealName ?? user?.Username ?? string.Empty);
    }

    // 把存证实体映射为接口输出模型
    private static ChainRecordDto MapRecord(HashChainRecord record, string createdByName)
    {
        return new ChainRecordDto
        {
            Id = record.Id,
            BatchId = record.BatchId,
            SeqNo = record.SeqNo,
            BizType = record.BizType,
            BizTypeText = EnumText.ChainBusinessType(record.BizType),
            BizId = record.BizId,
            EvidenceNo = record.EvidenceNo,
            CanonicalPayload = record.CanonicalPayload,
            PayloadHash = record.PayloadHash,
            PrevHash = record.PrevHash,
            BlockHash = record.BlockHash,
            CreatedByName = createdByName,
            CreatedAt = record.CreatedAt,
        };
    }

    // 逐条校验批次的哈希链与业务数据一致性
    public async Task<ChainVerifyReportDto> VerifyAsync(long batchId, bool verifyFiles, CancellationToken cancellationToken = default)
    {
        var snapshot = await LoadSnapshotAsync(batchId, cancellationToken);
        return await VerifySnapshotAsync(snapshot, verifyFiles, cancellationToken);
    }

    // 在快照隔离下加载校验所需数据，保证存证与业务记录来自同一时点且不阻塞正常写入
    public Task<BatchChainSnapshot> LoadSnapshotAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return LoadSnapshotAsync(batchId, false, cancellationToken);
    }

    // 可选同时加载主体、操作人与分类名称，供公开溯源在整份响应中保持同一快照
    public async Task<BatchChainSnapshot> LoadSnapshotAsync(long batchId, bool includeReferenceNames, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _chainRepository.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);
        try
        {
            var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");
            var records = await _chainRepository.ListByBatchAsync(batchId, cancellationToken);
            var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
            var stages = await _stageRepository.ListByBatchAsync(batchId, true, cancellationToken);
            var stageAttachments = await _stageRepository.ListAttachmentsByStagesAsync(stages.Select(stage => stage.Id).ToArray(), cancellationToken);
            var reports = await _inspectionRepository.ListByBatchAsync(batchId, cancellationToken);
            var recalls = await _recallRepository.ListByBatchAsync(batchId, cancellationToken);

            // 展示名称与业务记录在同一快照内读取，响应中的名称不会因快照后的改名而变化
            var subjectNames = new Dictionary<long, string>();
            var userNames = new Dictionary<long, string>();
            var categoryNames = new Dictionary<int, string>();
            if (includeReferenceNames)
            {
                var subjectIds = new HashSet<long>();
                if (product != null)
                {
                    subjectIds.Add(product.SubjectId);
                }

                subjectIds.UnionWith(stages.Select(stage => stage.OperatorSubjectId));
                subjectIds.UnionWith(reports.Select(report => report.InspectionSubjectId));

                var userIds = stages.Select(stage => stage.OperatorUserId).ToHashSet();
                var categoryIds = product == null ? new HashSet<int>() : new HashSet<int> { product.CategoryId };

                subjectNames = await _subjectRepository.ListNamesAsync(subjectIds, cancellationToken);
                userNames = await _userRepository.ListDisplayNamesAsync(userIds, cancellationToken);
                categoryNames = await _productRepository.ListCategoryNamesAsync(categoryIds, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return new BatchChainSnapshot
            {
                Batch = batch,
                Records = records,
                Product = product,
                Stages = stages,
                StageAttachments = stageAttachments,
                Reports = reports,
                Recalls = recalls,
                SubjectNames = subjectNames,
                UserNames = userNames,
                CategoryNames = categoryNames,
            };
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    // 校验已经加载的一致快照，文件摘要校验在数据库事务外执行
    public async Task<ChainVerifyReportDto> VerifySnapshotAsync(BatchChainSnapshot snapshot, bool verifyFiles, CancellationToken cancellationToken = default)
    {
        var batch = snapshot.Batch;
        var records = snapshot.Records;
        var product = snapshot.Product;
        var stages = snapshot.Stages;
        var stageAttachments = snapshot.StageAttachments;
        var reports = snapshot.Reports;
        var recalls = snapshot.Recalls;

        var report = new ChainVerifyReportDto
        {
            BatchId = batch.Id,
            ChainValid = true,
            BusinessValid = true,
            FilesChecked = verifyFiles,
            RecordCount = records.Count,
            TailHash = records.LastOrDefault()?.BlockHash,
            CheckedAt = DateTime.UtcNow,
        };

        // 没有任何存证时不能判定为可信，空的链等于没有存证可校验
        if (records.Count == 0)
        {
            report.ChainValid = false;
            report.BusinessValid = false;
            report.Messages = ["该批次没有任何存证，无法验证"];
            return report;
        }

        var messages = new List<string>();

        // 链必须且只能以本批次的创建存证开头，否则视为链不完整
        var batchCreatedRecords = records.Where(record => record.BizType == ChainBusinessType.BatchCreated).ToList();
        var rootValid = batchCreatedRecords.Count == 1
            && batchCreatedRecords[0].Id == records[0].Id
            && batchCreatedRecords[0].BizId == batch.Id;
        if (!rootValid)
        {
            report.ChainValid = false;
            report.BusinessValid = false;
            messages.Add(batchCreatedRecords.Count == 0
                ? "缺少批次创建存证，链不完整"
                : "批次创建存证不是链首或存在重复，链不完整");
        }

        // 核验与召回完成属于历史事件，只取每个业务记录最新一次事件与当前状态比较
        var latestVerificationRecordIds = records
            .Where(record => record.BizType == ChainBusinessType.ReportVerification)
            .GroupBy(record => record.BizId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(record => record.SeqNo).First().Id);
        var latestCompletionRecordIds = records
            .Where(record => record.BizType == ChainBusinessType.RecallCompleted)
            .GroupBy(record => record.BizId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(record => record.SeqNo).First().Id);

        var checks = new List<ChainRecordCheckDto>(records.Count);
        var businessMessages = new List<string>();
        var expectedPrev = GenesisHash;
        var expectedSeq = 1;

        foreach (var record in records)
        {
            var check = new ChainRecordCheckDto
            {
                Id = record.Id,
                SeqNo = record.SeqNo,
                BizType = record.BizType,
                BizTypeText = EnumText.ChainBusinessType(record.BizType),
                EvidenceNo = record.EvidenceNo,
                EvidenceNoValid = record.EvidenceNo == BuildEvidenceNo(record.BatchId, record.SeqNo),
                PayloadHashValid = HashHelper.Sha256Hex(record.CanonicalPayload) == record.PayloadHash,
                BlockHashValid = ComputeBlockHash(record.BatchId, record.SeqNo, record.BizType, record.BizId,
                    record.PayloadVersion, record.PayloadHash, record.PrevHash) == record.BlockHash,
                LinkValid = record.SeqNo == expectedSeq && record.PrevHash == expectedPrev,
                BusinessValid = true,
            };

            if (!check.EvidenceNoValid)
            {
                check.Message = "存证编号与批次及序号推导结果不一致";
            }
            else if (!check.PayloadHashValid)
            {
                check.Message = "快照摘要与内容不匹配";
            }
            else if (!check.BlockHashValid)
            {
                check.Message = "块摘要与重算结果不匹配";
            }
            else if (!check.LinkValid)
            {
                check.Message = "序号或前序摘要不连续";
            }

            // 业务数据校验：不可变字段必须与当前业务记录一致
            var businessMessage = await CheckBusinessAsync(record, batch, product, stages, stageAttachments, reports, recalls,
                latestVerificationRecordIds, latestCompletionRecordIds, verifyFiles, cancellationToken);
            if (businessMessage != null)
            {
                check.BusinessValid = false;
                check.Message = string.IsNullOrEmpty(check.Message) ? businessMessage : check.Message + "；" + businessMessage;

                // 收集具体的业务不一致原因，供公开查询直接展示，而不是只留在逐条记录中
                businessMessages.Add($"{check.BizTypeText}存证 {record.EvidenceNo}：{businessMessage}");
            }

            report.ChainValid &= check.EvidenceNoValid && check.PayloadHashValid && check.BlockHashValid && check.LinkValid;
            report.BusinessValid &= check.BusinessValid;
            checks.Add(check);

            expectedPrev = record.BlockHash;
            expectedSeq = record.SeqNo + 1;
        }

        // 按业务记录 Id 核对存证覆盖关系，缺失任一已确认记录的存证都视为校验失败
        var coverage = CheckCoverage(batch, stages, reports, recalls, records);
        if (!coverage.Valid)
        {
            report.ChainValid = false;
            report.BusinessValid = false;
            messages.AddRange(coverage.Messages);
        }

        // 把逐条比对得到的业务不一致原因汇总到报告级消息，公开查询可直接引用
        if (businessMessages.Count > 0)
        {
            messages.AddRange(businessMessages.Take(10));
        }

        if (report.ChainValid && report.BusinessValid)
        {
            messages.Insert(0, "哈希链完整，业务数据与存证快照一致");
        }
        else if (!report.ChainValid)
        {
            messages.Insert(0, "哈希链校验失败，存证可能被篡改");
        }

        if (!report.BusinessValid)
        {
            messages.Add("业务数据与存证快照存在不一致");
        }

        report.Records = checks;
        report.Messages = messages;
        return report;
    }

    // 按业务记录 Id 核对存证覆盖关系，避免删除链尾存证后仅凭剩余链仍判为有效
    private static (bool Valid, List<string> Messages) CheckCoverage(Batch batch, List<StageRecord> stages,
        List<InspectionReport> reports, List<Recall> recalls, List<HashChainRecord> records)
    {
        var valid = true;
        var messages = new List<string>();

        // 每条已确认环节记录都必须有对应的环节存证
        var stageEvidenceIds = records
            .Where(record => record.BizType == ChainBusinessType.StageRecord)
            .Select(record => record.BizId)
            .ToHashSet();
        var recordedStageIds = stages
            .Where(stage => stage.Status == StageRecordStatus.Recorded)
            .Select(stage => stage.Id)
            .ToList();
        var missingStageIds = recordedStageIds.Where(id => !stageEvidenceIds.Contains(id)).ToList();
        if (missingStageIds.Count > 0)
        {
            valid = false;
            messages.Add($"缺少 {missingStageIds.Count} 条已确认环节记录的存证（记录 Id：{FormatIds(missingStageIds)}）");
        }

        // 有存证但记录被改回草稿，同样属于业务状态与存证不一致
        var revertedStageIds = stages
            .Where(stage => stage.Status != StageRecordStatus.Recorded && stageEvidenceIds.Contains(stage.Id))
            .Select(stage => stage.Id)
            .ToList();
        if (revertedStageIds.Count > 0)
        {
            valid = false;
            messages.Add($"有 {revertedStageIds.Count} 条环节记录已有存证但不是已确认状态（记录 Id：{FormatIds(revertedStageIds)}）");
        }

        // 每份检测报告都必须有提交存证，已核验报告还必须核验存证
        var reportEvidenceIds = records
            .Where(record => record.BizType == ChainBusinessType.InspectionReport)
            .Select(record => record.BizId)
            .ToHashSet();
        var missingReportIds = reports.Where(report => !reportEvidenceIds.Contains(report.Id)).Select(report => report.Id).ToList();
        if (missingReportIds.Count > 0)
        {
            valid = false;
            messages.Add($"缺少 {missingReportIds.Count} 份检测报告的提交存证（报告 Id：{FormatIds(missingReportIds)}）");
        }

        var verifyEvidenceIds = records
            .Where(record => record.BizType == ChainBusinessType.ReportVerification)
            .Select(record => record.BizId)
            .ToHashSet();
        var missingVerifyIds = reports
            .Where(report => report.VerifyStatus != ReportVerifyStatus.Pending && !verifyEvidenceIds.Contains(report.Id))
            .Select(report => report.Id)
            .ToList();
        if (missingVerifyIds.Count > 0)
        {
            valid = false;
            messages.Add($"缺少 {missingVerifyIds.Count} 份检测报告的核验存证（报告 Id：{FormatIds(missingVerifyIds)}）");
        }

        // 每次召回都必须有创建存证，已完成召回还必须完成存证
        var recallCreatedIds = records
            .Where(record => record.BizType == ChainBusinessType.RecallCreated)
            .Select(record => record.BizId)
            .ToHashSet();
        var missingRecallIds = recalls.Where(recall => !recallCreatedIds.Contains(recall.Id)).Select(recall => recall.Id).ToList();
        if (missingRecallIds.Count > 0)
        {
            valid = false;
            messages.Add($"缺少 {missingRecallIds.Count} 次召回的创建存证（召回 Id：{FormatIds(missingRecallIds)}）");
        }

        var recallCompletedIds = records
            .Where(record => record.BizType == ChainBusinessType.RecallCompleted)
            .Select(record => record.BizId)
            .ToHashSet();
        var missingCompleteIds = recalls
            .Where(recall => recall.Status == RecallStatus.Completed && !recallCompletedIds.Contains(recall.Id))
            .Select(recall => recall.Id)
            .ToList();
        if (missingCompleteIds.Count > 0)
        {
            valid = false;
            messages.Add($"缺少 {missingCompleteIds.Count} 次召回的完成存证（召回 Id：{FormatIds(missingCompleteIds)}）");
        }

        // 同一业务记录不允许出现重复存证；核验、召回完成属于可重复追加的事件，不在此列
        var uniqueRecordTypes = new[]
        {
            ChainBusinessType.BatchCreated,
            ChainBusinessType.StageRecord,
            ChainBusinessType.InspectionReport,
            ChainBusinessType.RecallCreated,
        };
        var duplicateKeys = records
            .Where(record => uniqueRecordTypes.Contains(record.BizType))
            .GroupBy(record => (record.BizType, record.BizId))
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.BizType}/{group.Key.BizId}")
            .ToList();
        if (duplicateKeys.Count > 0)
        {
            valid = false;
            messages.Add($"存在重复的业务存证（业务类型/业务 Id：{string.Join(',', duplicateKeys.Take(10))}）");
        }

        return (valid, messages);
    }

    // 格式化业务 Id 列表，避免异常信息过长
    private static string FormatIds(IReadOnlyCollection<long> ids)
    {
        var text = string.Join(',', ids.Take(10));
        return ids.Count > 10 ? text + " 等" : text;
    }

    // 校验单条存证对应的业务数据，返回空表示一致
    private async Task<string?> CheckBusinessAsync(HashChainRecord record, Batch batch, Product? product,
        List<StageRecord> stages, Dictionary<long, List<StageAttachment>> stageAttachments,
        List<InspectionReport> reports, List<Recall> recalls,
        IReadOnlyDictionary<long, long> latestVerificationRecordIds, IReadOnlyDictionary<long, long> latestCompletionRecordIds,
        bool verifyFiles, CancellationToken cancellationToken)
    {
        switch (record.BizType)
        {
            case ChainBusinessType.BatchCreated:
            {
                if (record.BizId != batch.Id)
                {
                    return "批次存证指向的业务 Id 不一致";
                }

                // 历史引用值只用于兼容 v1 快照；v2 起直接比较批次固化的名称与规格快照
                var (storedProductName, storedSubjectId) = ReadBatchReference(record.CanonicalPayload, product);

                if (record.PayloadVersion >= PayloadSchemaVersion)
                {
                    if (string.IsNullOrWhiteSpace(batch.ProductNameSnapshot))
                    {
                        return "批次产品名称快照缺失";
                    }

                    var subjectId = product?.SubjectId ?? storedSubjectId;
                    var expectedV2 = CanonicalJson.Serialize(BuildBatchPayload(batch, subjectId));
                    return expectedV2 == record.CanonicalPayload ? null : "批次产品快照或字段与创建存证不一致";
                }

                // v1 历史快照没有规格；名称必须与创建存证中的历史名称一致，规格快照必须为空
                if (string.IsNullOrWhiteSpace(batch.ProductNameSnapshot))
                {
                    return "批次产品名称快照缺失";
                }

                if (!string.Equals(batch.ProductNameSnapshot, storedProductName, StringComparison.Ordinal))
                {
                    return "批次产品名称快照与创建存证不一致";
                }

                if (batch.SpecSnapshot != null)
                {
                    return "旧版批次规格快照与创建存证不一致（旧版存证未记录规格）";
                }

                var expectedV1 = CanonicalJson.Serialize(BuildBatchPayloadV1(batch, storedProductName, storedSubjectId));
                return expectedV1 == record.CanonicalPayload ? null : "批次字段与创建存证不一致";
            }
            case ChainBusinessType.StageRecord:
            {
                var stage = stages.FirstOrDefault(item => item.Id == record.BizId);
                if (stage == null)
                {
                    return "环节存证对应的记录已不存在";
                }

                if (stage.BatchId != batch.Id)
                {
                    return "环节记录的批次与存证不一致";
                }

                var attachments = stageAttachments.GetValueOrDefault(stage.Id) ?? [];
                string expected;
                try
                {
                    expected = CanonicalJson.Serialize(BuildStagePayload(stage, attachments));
                }
                catch (JsonException)
                {
                    return "环节业务 JSON 已损坏，无法重建快照";
                }

                if (expected != record.CanonicalPayload)
                {
                    return "环节记录字段与存证快照不一致";
                }

                // 校验附件真实内容，防止只改数据库哈希
                if (verifyFiles)
                {
                    foreach (var attachment in attachments)
                    {
                        var actualHash = await _fileStorage.TryComputeHashAsync(attachment.FilePath, cancellationToken);
                        if (actualHash == null)
                        {
                            return $"附件 {attachment.OriginalFileName} 文件缺失";
                        }

                        if (actualHash != attachment.FileHash)
                        {
                            return $"附件 {attachment.OriginalFileName} 内容摘要不一致";
                        }
                    }
                }

                return null;
            }
            case ChainBusinessType.InspectionReport:
            {
                var report = reports.FirstOrDefault(item => item.Id == record.BizId);
                if (report == null)
                {
                    return "检测报告存证对应的报告已不存在";
                }

                if (report.BatchId != batch.Id)
                {
                    return "检测报告的批次与存证不一致";
                }

                string expected;
                try
                {
                    expected = CanonicalJson.Serialize(BuildReportPayload(report));
                }
                catch (JsonException)
                {
                    return "检测报告检测项目 JSON 已损坏，无法重建快照";
                }

                if (expected != record.CanonicalPayload)
                {
                    return "检测报告字段与存证快照不一致";
                }

                if (verifyFiles)
                {
                    var actualHash = await _fileStorage.TryComputeHashAsync(report.FilePath, cancellationToken);
                    if (actualHash == null)
                    {
                        return "检测报告文件缺失";
                    }

                    if (actualHash != report.FileHash)
                    {
                        return "检测报告文件内容摘要不一致";
                    }
                }

                return null;
            }
            case ChainBusinessType.ReportVerification:
            {
                var report = reports.FirstOrDefault(item => item.Id == record.BizId);
                if (report == null)
                {
                    return "报告核验存证对应的报告已不存在";
                }

                if (report.BatchId != batch.Id)
                {
                    return "报告核验存证的批次不一致";
                }

                // 只把最新一次核验事件与报告当前核验状态比较，历史事件保持不可变快照
                if (latestVerificationRecordIds.GetValueOrDefault(report.Id) == record.Id)
                {
                    var expected = CanonicalJson.Serialize(BuildReportVerifyPayload(report));
                    if (expected != record.CanonicalPayload)
                    {
                        return "报告核验状态、核验意见、核验人或核验时间与存证快照不一致";
                    }
                }

                return null;
            }
            case ChainBusinessType.RecallCreated:
            {
                var recall = recalls.FirstOrDefault(item => item.Id == record.BizId);
                if (recall == null)
                {
                    return "召回存证对应的召回单已不存在";
                }

                var expected = CanonicalJson.Serialize(BuildRecallPayload(recall));
                return expected == record.CanonicalPayload ? null : "召回单字段与存证快照不一致";
            }
            case ChainBusinessType.RecallCompleted:
            {
                var recall = recalls.FirstOrDefault(item => item.Id == record.BizId);
                if (recall == null)
                {
                    return "召回完成存证对应的召回单已不存在";
                }

                if (recall.Status != RecallStatus.Completed)
                {
                    return "召回单当前未处于完成状态";
                }

                // 最新一次完成事件才与当前完成时间比较，防止只改完成时间绕过校验
                if (latestCompletionRecordIds.GetValueOrDefault(recall.Id) == record.Id)
                {
                    var snapshotCompletedAt = ReadJsonString(record.CanonicalPayload, "CompletedAt");
                    var currentCompletedAt = recall.CompletedAt.HasValue ? FormatUtc(recall.CompletedAt.Value) : null;
                    if (!string.Equals(snapshotCompletedAt, currentCompletedAt, StringComparison.Ordinal))
                    {
                        return "召回完成时间与存证快照不一致";
                    }
                }

                return null;
            }
            default:
                return null;
        }
    }

    // 从存证快照中读出指定字符串属性
    private static string? ReadJsonString(string canonicalPayload, string propertyName)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalPayload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!document.RootElement.TryGetProperty(propertyName, out var element) ||
                element.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return element.GetString();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    // 按快照规则把时间格式化为 UTC 字符串，用于与存证内容比较
    private static string FormatUtc(DateTime value)
    {
        var utcValue = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };

        return utcValue.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
    }

    // 从存证快照中读出批次创建时的产品名称与主体 Id
    private static (string ProductName, long SubjectId) ReadBatchReference(string canonicalPayload, Product? product)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalPayload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (product?.Name ?? string.Empty, product?.SubjectId ?? 0);
            }

            var productName = document.RootElement.TryGetProperty("ProductName", out var nameElement) &&
                              nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString() ?? product?.Name ?? string.Empty
                : product?.Name ?? string.Empty;

            var subjectId = document.RootElement.TryGetProperty("SubjectId", out var subjectElement) &&
                            subjectElement.ValueKind == JsonValueKind.Number &&
                            subjectElement.TryGetInt64(out var id)
                ? id
                : product?.SubjectId ?? 0;

            return (productName, subjectId);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return (product?.Name ?? string.Empty, product?.SubjectId ?? 0);
        }
    }
}
