/**
 * 与后端 DTO 一一对应的类型定义。
 * 所有日期字段均为后端 ISO 字符串（camelCase 输出）。
 */

/* ============================== 通用 ============================== */

export interface ApiResponse<T = unknown> {
  success: boolean
  message: string
  data: T
  code: number
}

export interface PagedResult<T> {
  items: T[]
  total: number
  pageIndex: number
  pageSize: number
  totalPages: number
}

export interface PageQuery {
  pageIndex: number
  pageSize: number
}

/* ============================== 枚举 ============================== */

export enum RoleCode {
  Farmer = 'FARMER',
  Enterprise = 'ENTERPRISE',
  Inspector = 'INSPECTOR',
  Regulator = 'REGULATOR',
  Consumer = 'CONSUMER',
  Admin = 'ADMIN',
}

export enum UserStatus {
  PendingReview = 0,
  Active = 1,
  Disabled = 2,
  Locked = 3,
}

export enum SubjectType {
  Farmer = 1,
  Enterprise = 2,
  InspectionAgency = 3,
}

export enum SubjectAuditStatus {
  Pending = 0,
  Approved = 1,
  Rejected = 2,
}

export enum BatchParticipantRole {
  Farmer = 1,
  Processor = 2,
  Warehouse = 3,
  Logistics = 4,
  InspectionAgency = 5,
  Seller = 6,
}

export enum BatchParticipantStatus {
  Pending = 0,
  Authorized = 1,
  Revoked = 2,
}

export enum StageType {
  Farming = 1,
  AgriculturalInput = 2,
  Processing = 3,
  Storage = 4,
  Logistics = 5,
}

export enum StageRecordStatus {
  Draft = 0,
  Recorded = 1,
}

export enum ChainBusinessType {
  BatchCreated = 1,
  StageRecord = 2,
  InspectionReport = 3,
  ReportVerification = 4,
  RecallCreated = 5,
  RecallCompleted = 6,
}

export enum TraceVerifyResult {
  NotVerified = 0,
  Valid = 1,
  InvalidChain = 2,
  InvalidCode = 3,
}

export enum TraceCodeStatus {
  Inactive = 0,
  Active = 1,
}

export enum InspectionConclusion {
  Pending = 0,
  Qualified = 1,
  Unqualified = 2,
}

export enum ReportVerifyStatus {
  Pending = 0,
  Approved = 1,
  Rejected = 2,
}

export enum RecallLevel {
  General = 1,
  Serious = 2,
  Urgent = 3,
}

export enum RecallStatus {
  InProgress = 0,
  Completed = 1,
}

export enum NotificationTargetType {
  Enterprise = 1,
  Distributor = 2,
  Consumer = 3,
}

export enum NotificationChannel {
  InApp = 1,
  Sms = 2,
  Email = 3,
}

export enum NotificationStatus {
  Pending = 0,
  Sent = 1,
  Failed = 2,
}

export enum AuditResult {
  Success = 0,
  Failed = 1,
  Forbidden = 2,
  InvalidParameter = 3,
}

export enum BackupType {
  Full = 1,
}

/* ============================== 认证 ============================== */

export interface CaptchaResponse {
  captchaId: string
  image: string
  expiresIn: number
}

export interface LoginRequest {
  userName: string
  password: string
  captchaId: string
  captchaCode: string
}

export interface RefreshRequest {
  refreshToken: string
}

export interface LogoutRequest {
  refreshToken?: string
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
  confirmPassword: string
}

export interface RegisterRequest {
  userName: string
  password: string
  confirmPassword: string
  realName?: string
}

export interface RegisterSubjectRequest extends RegisterRequest {
  subjectType: SubjectType
  subjectName: string
  licenseNo?: string
  address?: string
  contactPhone?: string
}

export interface SubjectBrief {
  id: number
  name: string
  subjectType: SubjectType
  subjectTypeText: string
  auditStatus: SubjectAuditStatus
  auditStatusText: string
}

export interface UserProfile {
  id: number
  username: string
  realName: string | null
  status: UserStatus
  statusText: string
  roles: string[]
  subject: SubjectBrief | null
}

export interface TokenResult {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  user: UserProfile
}

export interface RegisterResult {
  userId: number
}

export interface ResetPasswordResult {
  userId: number
  newPassword: string
}

/* ============================== 主体 ============================== */

export interface Qualification {
  id: number
  originalFileName: string
  fileType: string
  fileSize: number
  fileHashShort: string
  uploadedAt: string
  downloadUrl: string
}

export interface Subject {
  id: number
  userId: number
  username: string
  subjectType: SubjectType
  subjectTypeText: string
  name: string
  licenseNoMasked: string | null
  address: string | null
  contactPhoneMasked: string | null
  auditStatus: SubjectAuditStatus
  auditStatusText: string
  version: number
  auditRemark: string | null
  auditorName: string | null
  auditedAt: string | null
  createdAt: string
  qualifications: Qualification[]
}

export interface SubjectUpdateRequest {
  name: string
  licenseNo?: string
  address?: string
  contactPhone?: string
}

export interface SubjectAuditRequest {
  approved: boolean
  remark?: string
  version: number
}

export interface SubjectQuery extends PageQuery {
  keyword?: string
  subjectType?: SubjectType
  auditStatus?: SubjectAuditStatus
}

/* ============================== 分类与产品 ============================== */

export interface Category {
  id: number
  parentId: number | null
  name: string
  code: string
  sortOrder: number
  productCount: number
}

export interface CategorySaveRequest {
  name: string
  code: string
  parentId?: number | null
  sortOrder: number
}

export interface Product {
  id: number
  subjectId: number
  subjectName: string
  categoryId: number
  categoryName: string
  name: string
  spec: string | null
  origin: string | null
  description: string | null
  imageUrl: string | null
  enabled: boolean
  createdAt: string
  batchCount: number
}

export interface ProductSaveRequest {
  subjectId?: number
  categoryId: number
  name: string
  spec?: string
  origin?: string
  description?: string
  imageUrl?: string
}

export interface ProductQuery extends PageQuery {
  keyword?: string
  categoryId?: number
  subjectId?: number
  enabled?: boolean
}

/* ============================== 批次 ============================== */

export interface BatchCreateRequest {
  productId: number
  batchNo?: string
  productionDate: string
  expiryDate?: string
  quantity: number
  unit: string
  originSnapshot?: string
}

export interface Batch {
  id: number
  batchNo: string
  productId: number
  productName: string
  spec: string | null
  categoryName: string
  subjectId: number
  subjectName: string
  productionDate: string
  expiryDate: string | null
  quantity: number
  unit: string
  originSnapshot: string
  createdByName: string
  createdAt: string
  stageCount: number
  evidenceCount: number
  traceCodeCount: number
  recalling: boolean
  recalledHistory: boolean
}

export interface BatchDetail {
  batch: Batch
  participants: Participant[]
  chain: ChainSummary
  inspections: InspectionSummary[]
  recall: RecallBrief | null
}

export interface BatchQuery extends PageQuery {
  keyword?: string
  productId?: number
  subjectId?: number
  recalling?: boolean
}

export interface Participant {
  id: number
  subjectId: number
  subjectName: string
  subjectType: SubjectType
  subjectTypeText: string
  roleInBatch: BatchParticipantRole
  roleInBatchText: string
  status: BatchParticipantStatus
  statusText: string
  authorizedAt: string | null
  revokedAt: string | null
}

export interface ParticipantAddRequest {
  subjectId: number
  roleInBatch: BatchParticipantRole
}

/* ============================== 环节 ============================== */

export interface StageRecordCreateRequest {
  batchId: number
  stageType: StageType
  recordTime: string
  payloadJson: string
  remark?: string
  correctsRecordId?: number | null
  submit: boolean
}

export interface StageRecordUpdateRequest {
  stageType?: StageType
  recordTime?: string
  payloadJson?: string
  remark?: string
}

export interface StageAttachment {
  id: number
  originalFileName: string
  fileType: string
  fileSize: number
  fileHashShort: string
  uploadedAt: string
  downloadUrl: string
}

export interface StageEvidence {
  evidenceNo: string
  seqNo: number
  blockHash: string
  createdAt: string
}

export interface StageRecord {
  id: number
  batchId: number
  stageType: StageType
  stageTypeText: string
  recordTime: string
  operatorUserId: number
  operatorName: string
  operatorSubjectId: number
  operatorSubjectName: string
  payload: Record<string, unknown> | unknown[] | string | number | boolean | null
  payloadJson: string
  status: StageRecordStatus
  statusText: string
  correctsRecordId: number | null
  remark: string | null
  createdAt: string
  attachments: StageAttachment[]
  evidence: StageEvidence | null
}

/* ============================== 哈希链 ============================== */

export interface ChainRecord {
  id: number
  batchId: number
  seqNo: number
  bizType: ChainBusinessType
  bizTypeText: string
  bizId: number
  evidenceNo: string
  canonicalPayload: string
  payloadHash: string
  prevHash: string
  blockHash: string
  createdByName: string
  createdAt: string
}

export interface ChainSummary {
  batchId: number
  recordCount: number
  headHash: string | null
  tailHash: string | null
  lastEvidenceNo: string | null
  lastRecordedAt: string | null
}

export interface ChainRecordCheck {
  id: number
  seqNo: number
  bizType: ChainBusinessType
  bizTypeText: string
  evidenceNo: string
  payloadHashValid: boolean
  blockHashValid: boolean
  linkValid: boolean
  businessValid: boolean
  message: string | null
}

export interface ChainVerifyReport {
  batchId: number
  chainValid: boolean
  businessValid: boolean
  filesChecked: boolean
  recordCount: number
  tailHash: string | null
  checkedAt: string
  records: ChainRecordCheck[]
  messages: string[]
}

/* ============================== 溯源 ============================== */

export interface TraceCode {
  id: number
  batchId: number
  code: string
  qrContent: string
  status: TraceCodeStatus
  statusText: string
  createdAt: string
}

export interface TraceCodeGenerateRequest {
  count: number
}

export interface TraceAttachment {
  fileName: string
  fileType: string
  fileHashShort: string
}

export interface TimelineItem {
  stageType: StageType
  stageTypeText: string
  recordTime: string
  subjectName: string
  operatorNameMasked: string | null
  payload: Record<string, unknown> | unknown[] | string | number | boolean | null
  remark: string | null
  isCorrection: boolean
  attachments: TraceAttachment[]
  evidenceNo: string | null
  blockHashShort: string | null
}

export interface TraceView {
  code: string
  codeStatusText: string
  batchNo: string
  productName: string
  spec: string | null
  categoryName: string
  subjectName: string
  origin: string
  productionDate: string
  expiryDate: string | null
  quantity: number
  unit: string
  verifyResult: TraceVerifyResult
  verifyResultText: string
  chainValid: boolean
  evidenceCount: number
  tailHashShort: string | null
  queriedAt: string
  inspections: InspectionSummary[]
  recall: RecallBrief | null
  timeline: TimelineItem[]
}

export interface QueryRecord {
  id: number
  inputCodeMasked: string | null
  batchId: number | null
  verifyResult: TraceVerifyResult
  verifyResultText: string
  queryIp: string | null
  queryTime: string
}

export interface QueryRecordQuery extends PageQuery {
  verifyResult?: TraceVerifyResult
  batchId?: number
  startTime?: string
  endTime?: string
}

/* ============================== 检测报告 ============================== */

export interface InspectionSummary {
  id: number
  reportNo: string
  reportName: string
  agencyName: string
  inspectedAt: string
  conclusion: InspectionConclusion
  conclusionText: string
  verifyStatus: ReportVerifyStatus
  verifyStatusText: string
}

export interface InspectionReport {
  id: number
  batchId: number
  batchNo: string
  productName: string
  reportNo: string
  reportName: string
  inspectionSubjectId: number
  agencyName: string
  inspectedAt: string
  conclusion: InspectionConclusion
  conclusionText: string
  itemsJson: string | null
  originalFileName: string
  fileType: string
  fileSize: number
  fileHashShort: string
  uploadedByName: string
  uploadedAt: string
  verifyStatus: ReportVerifyStatus
  verifyStatusText: string
  verifyRemark: string | null
  verifiedByName: string | null
  verifiedAt: string | null
  downloadUrl: string
  evidenceNo: string | null
}

export interface InspectionSubmitFields {
  batchId: number
  reportNo: string
  reportName: string
  inspectedAt: string
  conclusion: InspectionConclusion
  itemsJson?: string
}

export interface InspectionVerifyRequest {
  approved: boolean
  remark?: string
}

export interface InspectionQuery extends PageQuery {
  batchId?: number
  inspectionSubjectId?: number
  verifyStatus?: ReportVerifyStatus
  keyword?: string
}

/* ============================== 召回与通知 ============================== */

export interface RecallBrief {
  id: number
  recallNo: string
  reason: string
  level: RecallLevel
  levelText: string
  status: RecallStatus
  statusText: string
  createdAt: string
  completedAt: string | null
}

export interface RecallNotification {
  id: number
  recallId: number
  targetType: NotificationTargetType
  targetTypeText: string
  targetUserName: string | null
  targetContactMasked: string | null
  channel: NotificationChannel
  channelText: string
  notifyContent: string
  notifyStatus: NotificationStatus
  notifyStatusText: string
  notifiedAt: string | null
  readAt: string | null
}

export interface Recall {
  id: number
  batchId: number
  batchNo: string
  productName: string
  recallNo: string
  reason: string
  level: RecallLevel
  levelText: string
  status: RecallStatus
  statusText: string
  createdByName: string
  createdAt: string
  completedAt: string | null
  notificationCount: number
  notifications: RecallNotification[]
}

export interface RecallCreateRequest {
  batchId: number
  reason: string
  level: RecallLevel
  notifyParticipants: boolean
}

export interface RecallQuery extends PageQuery {
  batchId?: number
  status?: RecallStatus
  level?: RecallLevel
  keyword?: string
}

/* ============================== 统计 ============================== */

export interface Dashboard {
  batchCount: number
  productCount: number
  subjectCount: number
  pendingSubjectCount: number
  stageRecordCount: number
  chainRecordCount: number
  queryCount: number
  todayQueryCount: number
  activeRecallCount: number
  inspectionCount: number
  pendingInspectionCount: number
  qualifiedRate: number
  generatedAt: string
}

export interface TrendPoint {
  date: string
  count: number
}

export interface CategoryDistribution {
  categoryId: number
  categoryName: string
  batchCount: number
}

export interface SubjectActivity {
  subjectId: number
  subjectName: string
  subjectType: SubjectType
  subjectTypeText: string
  stageCount: number
  batchCount: number
  lastActiveAt: string | null
}

/* ============================== 系统管理 ============================== */

export interface AuditLog {
  id: number
  userId: number | null
  username: string | null
  action: string
  module: string
  targetType: string | null
  targetId: string | null
  result: AuditResult
  resultText: string
  errorCode: string | null
  detail: string | null
  ip: string | null
  userAgent: string | null
  createdAt: string
}

export interface AuditLogQuery extends PageQuery {
  action?: string
  module?: string
  result?: AuditResult
  userId?: number
  startTime?: string
  endTime?: string
}

export interface UserAdmin {
  id: number
  username: string
  realName: string | null
  status: UserStatus
  statusText: string
  roles: string[]
  roleNames: string[]
  failedLoginCount: number
  lockoutEnd: string | null
  lastLoginAt: string | null
  createdAt: string
  subjectName: string | null
}

export interface UserAdminQuery extends PageQuery {
  keyword?: string
  role?: string
  status?: UserStatus
}

export interface AssignRolesRequest {
  roles: string[]
}

export interface UserStatusRequest {
  status: UserStatus
  reason?: string
}

export interface Backup {
  id: number
  backupName: string
  backupType: BackupType
  backupTypeText: string
  fileSize: number | null
  checksum: string | null
  success: boolean
  errorMessage: string | null
  restoreVerified: boolean
  restoreVerifiedAt: string | null
  integrityVerified: boolean
  integrityVerifiedAt: string | null
  createdByName: string
  createdAt: string
}

export interface SystemInfo {
  name: string
  version: string
  serverTime: string
  databaseAvailable: boolean
  storageRoot: string
  fileCount: number
  chainRecordCount: number
}
