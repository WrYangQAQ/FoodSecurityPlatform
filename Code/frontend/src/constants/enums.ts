import {
  AuditResult,
  BatchParticipantRole,
  BatchParticipantStatus,
  ChainBusinessType,
  InspectionConclusion,
  RecallLevel,
  RecallStatus,
  ReportVerifyStatus,
  StageType,
  SubjectAuditStatus,
  SubjectType,
  TraceCodeStatus,
  TraceVerifyResult,
  UserStatus,
} from '@/api/types'
import { RoleCode } from '@/api/types'

export type TagType = 'success' | 'warning' | 'info' | 'danger' | 'primary'

export interface StatusMeta {
  label: string
  type: TagType
}

export interface EnumOption<T = number> {
  label: string
  value: T
}

export const subjectTypeOptions: EnumOption<SubjectType>[] = [
  { label: '农户', value: SubjectType.Farmer },
  { label: '生产企业', value: SubjectType.Enterprise },
  { label: '检测机构', value: SubjectType.InspectionAgency },
]

export const participantRoleOptions: EnumOption<BatchParticipantRole>[] = [
  { label: '农户', value: BatchParticipantRole.Farmer },
  { label: '加工企业', value: BatchParticipantRole.Processor },
  { label: '仓储', value: BatchParticipantRole.Warehouse },
  { label: '物流', value: BatchParticipantRole.Logistics },
  { label: '检测机构', value: BatchParticipantRole.InspectionAgency },
  { label: '销售', value: BatchParticipantRole.Seller },
]

export const stageTypeOptions: EnumOption<StageType>[] = [
  { label: '种植养殖', value: StageType.Farming },
  { label: '施肥用药', value: StageType.AgriculturalInput },
  { label: '加工', value: StageType.Processing },
  { label: '仓储', value: StageType.Storage },
  { label: '物流', value: StageType.Logistics },
]

export const recallLevelOptions: EnumOption<RecallLevel>[] = [
  { label: '一般', value: RecallLevel.General },
  { label: '严重', value: RecallLevel.Serious },
  { label: '紧急', value: RecallLevel.Urgent },
]

export const recallStatusOptions: EnumOption<RecallStatus>[] = [
  { label: '进行中', value: RecallStatus.InProgress },
  { label: '已完成', value: RecallStatus.Completed },
]

export const reportVerifyOptions: EnumOption<ReportVerifyStatus>[] = [
  { label: '待核验', value: ReportVerifyStatus.Pending },
  { label: '核验通过', value: ReportVerifyStatus.Approved },
  { label: '核验驳回', value: ReportVerifyStatus.Rejected },
]

export const conclusionOptions: EnumOption<InspectionConclusion>[] = [
  { label: '合格', value: InspectionConclusion.Qualified },
  { label: '不合格', value: InspectionConclusion.Unqualified },
]

export const userStatusOptions: EnumOption<UserStatus>[] = [
  { label: '待审核', value: UserStatus.PendingReview },
  { label: '正常', value: UserStatus.Active },
  { label: '已禁用', value: UserStatus.Disabled },
  { label: '已锁定', value: UserStatus.Locked },
]

export const auditStatusOptions: EnumOption<SubjectAuditStatus>[] = [
  { label: '待审核', value: SubjectAuditStatus.Pending },
  { label: '审核通过', value: SubjectAuditStatus.Approved },
  { label: '审核驳回', value: SubjectAuditStatus.Rejected },
]

export const auditResultOptions: EnumOption<AuditResult>[] = [
  { label: '成功', value: AuditResult.Success },
  { label: '失败', value: AuditResult.Failed },
  { label: '拒绝访问', value: AuditResult.Forbidden },
  { label: '参数错误', value: AuditResult.InvalidParameter },
]

export const traceVerifyOptions: EnumOption<TraceVerifyResult>[] = [
  { label: '哈希链完整', value: TraceVerifyResult.Valid },
  { label: '哈希链异常', value: TraceVerifyResult.InvalidChain },
  { label: '溯源码无效', value: TraceVerifyResult.InvalidCode },
]

export const roleOptions: EnumOption<string>[] = [
  { label: '农户', value: RoleCode.Farmer },
  { label: '生产企业', value: RoleCode.Enterprise },
  { label: '检测机构', value: RoleCode.Inspector },
  { label: '监管人员', value: RoleCode.Regulator },
  { label: '消费者', value: RoleCode.Consumer },
  { label: '系统管理员', value: RoleCode.Admin },
]

export const subjectAuditMeta: Record<number, StatusMeta> = {
  [SubjectAuditStatus.Pending]: { label: '待审核', type: 'warning' },
  [SubjectAuditStatus.Approved]: { label: '审核通过', type: 'success' },
  [SubjectAuditStatus.Rejected]: { label: '审核驳回', type: 'danger' },
}

export const subjectTypeMeta: Record<number, StatusMeta> = {
  [SubjectType.Farmer]: { label: '农户', type: 'success' },
  [SubjectType.Enterprise]: { label: '生产企业', type: 'primary' },
  [SubjectType.InspectionAgency]: { label: '检测机构', type: 'info' },
}

export const participantStatusMeta: Record<number, StatusMeta> = {
  [BatchParticipantStatus.Pending]: { label: '待授权', type: 'warning' },
  [BatchParticipantStatus.Authorized]: { label: '已授权', type: 'success' },
  [BatchParticipantStatus.Revoked]: { label: '已撤销', type: 'info' },
}

export const stageStatusMeta: Record<number, StatusMeta> = {
  0: { label: '草稿', type: 'info' },
  1: { label: '已存证', type: 'success' },
}

export const stageTypeMeta: Record<number, StatusMeta> = {
  [StageType.Farming]: { label: '种植养殖', type: 'success' },
  [StageType.AgriculturalInput]: { label: '施肥用药', type: 'warning' },
  [StageType.Processing]: { label: '加工', type: 'primary' },
  [StageType.Storage]: { label: '仓储', type: 'info' },
  [StageType.Logistics]: { label: '物流', type: 'primary' },
}

export const chainBizTypeMeta: Record<number, StatusMeta> = {
  [ChainBusinessType.BatchCreated]: { label: '批次创建', type: 'primary' },
  [ChainBusinessType.StageRecord]: { label: '环节记录', type: 'success' },
  [ChainBusinessType.InspectionReport]: { label: '检测报告', type: 'info' },
  [ChainBusinessType.ReportVerification]: { label: '报告核验', type: 'warning' },
  [ChainBusinessType.RecallCreated]: { label: '召回创建', type: 'danger' },
  [ChainBusinessType.RecallCompleted]: { label: '召回完成', type: 'info' },
}

export const traceVerifyMeta: Record<number, StatusMeta> = {
  [TraceVerifyResult.Valid]: { label: '哈希链完整', type: 'success' },
  [TraceVerifyResult.InvalidChain]: { label: '哈希链异常', type: 'danger' },
  [TraceVerifyResult.InvalidCode]: { label: '溯源码无效', type: 'info' },
  [TraceVerifyResult.NotVerified]: { label: '未校验', type: 'info' },
}

export const traceCodeStatusMeta: Record<number, StatusMeta> = {
  [TraceCodeStatus.Inactive]: { label: '未激活', type: 'info' },
  [TraceCodeStatus.Active]: { label: '已激活', type: 'success' },
}

export const inspectionConclusionMeta: Record<number, StatusMeta> = {
  [InspectionConclusion.Pending]: { label: '待判定', type: 'info' },
  [InspectionConclusion.Qualified]: { label: '合格', type: 'success' },
  [InspectionConclusion.Unqualified]: { label: '不合格', type: 'danger' },
}

export const reportVerifyMeta: Record<number, StatusMeta> = {
  [ReportVerifyStatus.Pending]: { label: '待核验', type: 'warning' },
  [ReportVerifyStatus.Approved]: { label: '核验通过', type: 'success' },
  [ReportVerifyStatus.Rejected]: { label: '核验驳回', type: 'danger' },
}

export const recallLevelMeta: Record<number, StatusMeta> = {
  [RecallLevel.General]: { label: '一般', type: 'info' },
  [RecallLevel.Serious]: { label: '严重', type: 'warning' },
  [RecallLevel.Urgent]: { label: '紧急', type: 'danger' },
}

export const recallStatusMeta: Record<number, StatusMeta> = {
  [RecallStatus.InProgress]: { label: '进行中', type: 'danger' },
  [RecallStatus.Completed]: { label: '已完成', type: 'success' },
}

export const userStatusMeta: Record<number, StatusMeta> = {
  [UserStatus.PendingReview]: { label: '待审核', type: 'warning' },
  [UserStatus.Active]: { label: '正常', type: 'success' },
  [UserStatus.Disabled]: { label: '已禁用', type: 'info' },
  [UserStatus.Locked]: { label: '已锁定', type: 'danger' },
}

export const auditResultMeta: Record<number, StatusMeta> = {
  [AuditResult.Success]: { label: '成功', type: 'success' },
  [AuditResult.Failed]: { label: '失败', type: 'danger' },
  [AuditResult.Forbidden]: { label: '拒绝访问', type: 'warning' },
  [AuditResult.InvalidParameter]: { label: '参数错误', type: 'info' },
}

export const roleMeta: Record<string, StatusMeta> = {
  [RoleCode.Farmer]: { label: '农户', type: 'success' },
  [RoleCode.Enterprise]: { label: '生产企业', type: 'primary' },
  [RoleCode.Inspector]: { label: '检测机构', type: 'info' },
  [RoleCode.Regulator]: { label: '监管人员', type: 'warning' },
  [RoleCode.Consumer]: { label: '消费者', type: 'info' },
  [RoleCode.Admin]: { label: '系统管理员', type: 'danger' },
}

/** 按枚举值取展示元数据，找不到时回退为后端文字 */
export function resolveMeta(
  map: Record<number, StatusMeta>,
  value: number | null | undefined,
  fallbackText?: string,
): StatusMeta {
  if (value !== null && value !== undefined && map[value]) {
    return map[value]
  }
  return { label: fallbackText || '未知', type: 'info' }
}
