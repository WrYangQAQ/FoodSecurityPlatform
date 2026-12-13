import { RoleCode } from '@/api/types'

export const ROLE_NAMES: Record<string, string> = {
  [RoleCode.Farmer]: '农户',
  [RoleCode.Enterprise]: '生产企业',
  [RoleCode.Inspector]: '检测机构',
  [RoleCode.Regulator]: '监管人员',
  [RoleCode.Consumer]: '消费者',
  [RoleCode.Admin]: '系统管理员',
}

export const STAFF_ROLES: string[] = [RoleCode.Regulator, RoleCode.Admin]

export const SUBJECT_ROLES: string[] = [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector]

export const ALL_ROLES: string[] = [
  RoleCode.Farmer,
  RoleCode.Enterprise,
  RoleCode.Inspector,
  RoleCode.Regulator,
  RoleCode.Consumer,
  RoleCode.Admin,
]

/** 角色优先级，用于多角色账号展示主身份 */
export const ROLE_PRIORITY: string[] = [
  RoleCode.Admin,
  RoleCode.Regulator,
  RoleCode.Inspector,
  RoleCode.Enterprise,
  RoleCode.Farmer,
  RoleCode.Consumer,
]

export function roleName(code: string | null | undefined): string {
  if (!code) {
    return '未知角色'
  }
  return ROLE_NAMES[code] ?? code
}

export function primaryRole(roles: string[]): string {
  return ROLE_PRIORITY.find((role) => roles.includes(role)) ?? roles[0] ?? RoleCode.Consumer
}
