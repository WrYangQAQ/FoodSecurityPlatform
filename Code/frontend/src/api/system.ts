import { get, post, put } from './http'
import type {
  AssignRolesRequest,
  AuditLog,
  AuditLogQuery,
  Backup,
  PagedResult,
  ResetPasswordResult,
  SystemInfo,
  UserAdmin,
  UserAdminQuery,
  UserStatusRequest,
} from './types'

/** 系统管理接口：账号、审计日志、备份与运行信息 */
export const systemApi = {
  /** 账号分页列表（管理员） */
  users(query: UserAdminQuery): Promise<PagedResult<UserAdmin>> {
    return get<PagedResult<UserAdmin>>('/api/system/users', { ...query })
  },

  /** 分配角色，角色变化会让目标账号重新登录 */
  assignRoles(id: number, payload: AssignRolesRequest): Promise<void> {
    return put<void>(`/api/system/users/${id}/roles`, payload)
  },

  /** 启用 / 禁用账号 */
  setStatus(id: number, payload: UserStatusRequest): Promise<void> {
    return put<void>(`/api/system/users/${id}/status`, payload)
  },

  /** 重置密码，返回仅展示一次的新密码 */
  resetPassword(id: number): Promise<ResetPasswordResult> {
    return post<ResetPasswordResult>(`/api/system/users/${id}/reset-password`)
  },

  /** 审计日志分页（监管 / 管理员） */
  auditLogs(query: AuditLogQuery): Promise<PagedResult<AuditLog>> {
    return get<PagedResult<AuditLog>>('/api/system/audit-logs', { ...query })
  },

  /** 备份记录列表 */
  backups(): Promise<Backup[]> {
    return get<Backup[]>('/api/system/backups')
  },

  /** 执行全量备份 */
  createBackup(): Promise<{ id: number }> {
    return post<{ id: number }>('/api/system/backups')
  },

  /** 校验备份完整性 */
  verifyBackup(id: number): Promise<void> {
    return post<void>(`/api/system/backups/${id}/verify`)
  },

  /** 系统运行信息 */
  info(): Promise<SystemInfo> {
    return get<SystemInfo>('/api/system/info')
  },
}
