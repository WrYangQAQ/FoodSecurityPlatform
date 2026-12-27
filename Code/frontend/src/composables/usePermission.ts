import { computed } from 'vue'
import { RoleCode } from '@/api/types'
import { useAuthStore } from '@/stores/auth'

/**
 * 按钮 / 区块级能力判断。
 * 与路由 meta.roles、侧边菜单 roles 共用同一角色来源，后端仍是最终鉴权方。
 */
export function usePermission() {
  const auth = useAuthStore()

  const can = computed(() => ({
    // 产品与分类
    manageProducts: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin]),
    manageCategories: auth.hasRole(RoleCode.Admin),
    // 批次
    createBatch: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin]),
    manageParticipants: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin]),
    // 环节：后端只允许 FARMER / ENTERPRISE / ADMIN 调用写接口
    writeStages: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin]),
    // 溯源码
    generateTraceCodes: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin]),
    // 检测
    uploadInspection: auth.hasRole(RoleCode.Inspector),
    verifyInspection: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    // 监管
    auditSubjects: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    manageRecalls: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    viewDashboard: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    viewQueryRecords: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    viewAuditLogs: auth.hasAnyRole([RoleCode.Regulator, RoleCode.Admin]),
    viewChain: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin]),
    // 系统管理
    manageUsers: auth.hasRole(RoleCode.Admin),
    manageBackups: auth.hasRole(RoleCode.Admin),
    viewSystemInfo: auth.hasRole(RoleCode.Admin),
    // 档案
    editSubject: auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector]),
    isConsumer: auth.hasRole(RoleCode.Consumer),
    isInspector: auth.hasRole(RoleCode.Inspector),
  }))

  return { can, hasRole: auth.hasRole, hasAnyRole: auth.hasAnyRole }
}
