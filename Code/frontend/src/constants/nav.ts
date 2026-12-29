import type { Component } from 'vue'
import {
  Bell,
  Box,
  Collection,
  Connection,
  DataLine,
  DocumentChecked,
  FolderOpened,
  Goods,
  Grid,
  List,
  Monitor,
  Odometer,
  OfficeBuilding,
  Stamp,
  Tickets,
  User,
  UserFilled,
  Warning,
  House,
  Search,
  GoodsFilled,
} from '@element-plus/icons-vue'
import { RoleCode } from '@/api/types'

export interface NavItem {
  path: string
  title: string
  /** 不同角色展示不同菜单名 */
  titleByRole?: Partial<Record<string, string>>
  icon: Component
  roles?: string[]
  badge?: 'notifications'
}

export interface NavGroup {
  key: string
  title: string
  items: NavItem[]
}

/**
 * 侧边菜单配置。
 * 角色过滤在 AppLayout 中通过 auth.hasAnyRole 执行，
 * 与路由 meta.roles、按钮级 capabilities 使用同一套角色数据。
 */
export const navGroups: NavGroup[] = [
  {
    key: 'workspace',
    title: '工作台',
    items: [
      { path: '/dashboard', title: '监管驾驶舱', icon: Odometer, roles: [RoleCode.Regulator, RoleCode.Admin] },
    ],
  },
  {
    key: 'profile',
    title: '档案管理',
    items: [
      {
        path: '/subjects/mine',
        title: '主体档案',
        icon: OfficeBuilding,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector],
      },
      { path: '/subjects/audit', title: '主体审核', icon: Stamp, roles: [RoleCode.Regulator, RoleCode.Admin] },
      { path: '/products/manage', title: '产品档案', icon: Goods, roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin] },
      { path: '/categories', title: '分类管理', icon: Grid, roles: [RoleCode.Admin] },
    ],
  },
  {
    key: 'traceability',
    title: '批次与存证',
    items: [
      {
        path: '/batches',
        title: '批次管理',
        titleByRole: {
          [RoleCode.Farmer]: '我的批次',
          [RoleCode.Enterprise]: '我的批次',
          [RoleCode.Regulator]: '批次查询',
          [RoleCode.Admin]: '批次管理',
        },
        icon: Box,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
      },
      {
        path: '/participants',
        title: '批次参与方',
        icon: User,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin],
      },
      {
        path: '/stages/edit',
        title: '环节采集',
        icon: Collection,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin],
      },
      {
        path: '/trace-codes',
        title: '溯源码',
        icon: Tickets,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
      },
      {
        path: '/chain',
        title: '哈希链',
        titleByRole: {
          [RoleCode.Farmer]: '批次哈希链',
          [RoleCode.Enterprise]: '批次哈希链',
          [RoleCode.Regulator]: '链校验',
          [RoleCode.Admin]: '链校验',
        },
        icon: Connection,
        roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
      },
    ],
  },
  {
    key: 'quality',
    title: '质检与召回',
    items: [
      {
        path: '/inspections',
        title: '检测报告',
        titleByRole: {
          [RoleCode.Inspector]: '检测报告',
          [RoleCode.Regulator]: '检测报告核验',
          [RoleCode.Admin]: '检测报告核验',
        },
        icon: DocumentChecked,
        roles: [RoleCode.Inspector, RoleCode.Regulator, RoleCode.Admin],
      },
      {
        path: '/recalls',
        title: '召回管理',
        icon: Warning,
        roles: [RoleCode.Regulator, RoleCode.Admin],
      },
    ],
  },
  {
    key: 'regulation',
    title: '监管协同',
    items: [
      { path: '/query-records', title: '扫码记录', icon: DataLine, roles: [RoleCode.Regulator, RoleCode.Admin] },
      { path: '/audit-logs', title: '审计日志', icon: List, roles: [RoleCode.Regulator, RoleCode.Admin] },
    ],
  },
  {
    key: 'public',
    title: '公众服务',
    items: [
      { path: '/', title: '平台首页', icon: House, roles: [RoleCode.Consumer] },
      { path: '/trace', title: '公开溯源查询', icon: Search, roles: [RoleCode.Consumer] },
      { path: '/products', title: '产品目录', icon: GoodsFilled, roles: [RoleCode.Consumer] },
    ],
  },
  {
    key: 'notification',
    title: '通知中心',
    items: [{ path: '/notifications', title: '我的召回通知', icon: Bell, badge: 'notifications' }],
  },
  {
    key: 'system',
    title: '系统管理',
    items: [
      { path: '/system/users', title: '账号管理', icon: User, roles: [RoleCode.Admin] },
      { path: '/system/backups', title: '数据备份', icon: FolderOpened, roles: [RoleCode.Admin] },
      { path: '/system/info', title: '系统信息', icon: Monitor, roles: [RoleCode.Admin] },
    ],
  },
  {
    key: 'account',
    title: '个人',
    items: [{ path: '/account', title: '个人中心', icon: UserFilled }],
  },
]

/** 根据角色取菜单标题 */
export function navTitle(item: NavItem, roles: string[]): string {
  for (const role of roles) {
    const title = item.titleByRole?.[role]
    if (title) {
      return title
    }
  }
  return item.title
}
