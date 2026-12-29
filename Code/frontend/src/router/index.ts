import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { RoleCode } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { APP_NAME } from '@/config'

declare module 'vue-router' {
  interface RouteMeta {
    title?: string
    /** 页面分组，用于面包屑 */
    group?: string
    requiresAuth?: boolean
    /** 允许访问的角色；为空表示所有登录用户 */
    roles?: string[]
    /** 公开页面（登录与否都可访问） */
    public?: boolean
    /** 仅未登录用户可访问（登录页 / 注册页） */
    guestOnly?: boolean
  }
}

const PublicLayout = () => import('@/components/layout/PublicLayout.vue')
const AppLayout = () => import('@/components/layout/AppLayout.vue')

const routes: RouteRecordRaw[] = [
  /* ============================== 公开门户 ============================== */
  {
    path: '/',
    component: PublicLayout,
    children: [
      {
        path: '',
        name: 'home',
        component: () => import('@/views/public/HomeView.vue'),
        meta: { title: '平台首页', public: true },
      },
      {
        path: 'trace',
        name: 'trace-query',
        component: () => import('@/views/public/TraceQueryView.vue'),
        meta: { title: '溯源查询', public: true },
      },
      {
        path: 'products',
        name: 'public-products',
        component: () => import('@/views/public/PublicProductListView.vue'),
        meta: { title: '产品目录', public: true },
      },
      {
        path: 'products/:id(\\d+)',
        name: 'public-product-detail',
        component: () => import('@/views/public/PublicProductDetailView.vue'),
        meta: { title: '产品详情', public: true },
      },
    ],
  },

  /* ============================== 认证 ============================== */
  {
    path: '/login',
    name: 'login',
    component: () => import('@/views/auth/LoginView.vue'),
    meta: { title: '登录', guestOnly: true, public: true },
  },
  {
    path: '/register',
    name: 'register',
    component: () => import('@/views/auth/RegisterView.vue'),
    meta: { title: '注册', guestOnly: true, public: true },
  },

  /* ============================== 工作台 ============================== */
  {
    path: '/',
    component: AppLayout,
    children: [
      {
        path: 'dashboard',
        name: 'dashboard',
        component: () => import('@/views/regulation/DashboardView.vue'),
        meta: {
          title: '监管驾驶舱',
          group: '工作台',
          requiresAuth: true,
          roles: [RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'account',
        name: 'account',
        component: () => import('@/views/account/ProfileView.vue'),
        meta: { title: '个人中心', group: '个人', requiresAuth: true },
      },
      {
        path: 'notifications',
        name: 'notifications',
        component: () => import('@/views/account/NotificationsView.vue'),
        meta: { title: '我的召回通知', group: '通知中心', requiresAuth: true },
      },
      {
        path: 'subjects/mine',
        name: 'subject-mine',
        component: () => import('@/views/account/SubjectProfileView.vue'),
        meta: {
          title: '主体档案',
          group: '档案管理',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector],
        },
      },
      {
        path: 'subjects/audit',
        name: 'subject-audit',
        component: () => import('@/views/regulation/SubjectAuditView.vue'),
        meta: {
          title: '主体审核',
          group: '档案管理',
          requiresAuth: true,
          roles: [RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'products/manage',
        name: 'product-manage',
        component: () => import('@/views/product/ProductManageView.vue'),
        meta: {
          title: '产品档案',
          group: '档案管理',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin],
        },
      },
      {
        path: 'categories',
        name: 'category-manage',
        component: () => import('@/views/product/CategoryManageView.vue'),
        meta: { title: '分类管理', group: '档案管理', requiresAuth: true, roles: [RoleCode.Admin] },
      },
      {
        path: 'batches',
        name: 'batch-list',
        component: () => import('@/views/batch/BatchListView.vue'),
        meta: {
          title: '批次管理',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'participants',
        name: 'participants-manage',
        component: () => import('@/views/batch/ParticipantManageView.vue'),
        meta: {
          title: '批次参与方',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin],
        },
      },
      {
        path: 'batches/:id(\\d+)',
        name: 'batch-detail',
        component: () => import('@/views/batch/BatchDetailView.vue'),
        meta: {
          title: '批次详情',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'stages/edit',
        name: 'stage-editor',
        component: () => import('@/views/stage/StageEditorView.vue'),
        meta: {
          title: '环节采集',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Admin],
        },
      },
      {
        path: 'stages/:id(\\d+)',
        name: 'stage-detail',
        component: () => import('@/views/stage/StageDetailView.vue'),
        meta: {
          title: '环节详情',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'trace-codes',
        name: 'trace-codes',
        component: () => import('@/views/trace/TraceCodeView.vue'),
        meta: {
          title: '溯源码',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'chain',
        name: 'chain',
        component: () => import('@/views/chain/ChainView.vue'),
        meta: {
          title: '哈希链校验',
          group: '批次与存证',
          requiresAuth: true,
          roles: [RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'inspections',
        name: 'inspections',
        component: () => import('@/views/inspection/InspectionListView.vue'),
        meta: {
          title: '检测报告',
          group: '质检与召回',
          requiresAuth: true,
          roles: [RoleCode.Inspector, RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'inspections/new',
        name: 'inspection-create',
        component: () => import('@/views/inspection/InspectionCreateView.vue'),
        meta: {
          title: '上传检测报告',
          group: '质检与召回',
          requiresAuth: true,
          roles: [RoleCode.Inspector],
        },
      },
      {
        path: 'recalls',
        name: 'recalls',
        component: () => import('@/views/recall/RecallManageView.vue'),
        meta: {
          title: '召回管理',
          group: '质检与召回',
          requiresAuth: true,
          roles: [RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'query-records',
        name: 'query-records',
        component: () => import('@/views/regulation/QueryRecordsView.vue'),
        meta: {
          title: '扫码记录',
          group: '监管协同',
          requiresAuth: true,
          roles: [RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'audit-logs',
        name: 'audit-logs',
        component: () => import('@/views/regulation/AuditLogsView.vue'),
        meta: {
          title: '审计日志',
          group: '监管协同',
          requiresAuth: true,
          roles: [RoleCode.Regulator, RoleCode.Admin],
        },
      },
      {
        path: 'system/users',
        name: 'system-users',
        component: () => import('@/views/system/UserManageView.vue'),
        meta: { title: '账号管理', group: '系统管理', requiresAuth: true, roles: [RoleCode.Admin] },
      },
      {
        path: 'system/backups',
        name: 'system-backups',
        component: () => import('@/views/system/BackupManageView.vue'),
        meta: { title: '数据备份', group: '系统管理', requiresAuth: true, roles: [RoleCode.Admin] },
      },
      {
        path: 'system/info',
        name: 'system-info',
        component: () => import('@/views/system/SystemInfoView.vue'),
        meta: { title: '系统信息', group: '系统管理', requiresAuth: true, roles: [RoleCode.Admin] },
      },
    ],
  },

  /* ============================== 异常页 ============================== */
  {
    path: '/403',
    name: 'forbidden',
    component: () => import('@/views/error/ForbiddenView.vue'),
    meta: { title: '无访问权限', public: true },
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/error/NotFoundView.vue'),
    meta: { title: '页面不存在', public: true },
  },
]

const router = createRouter({
  history: createWebHistory(),
  routes,
  scrollBehavior(to, from, savedPosition) {
    if (savedPosition) {
      return savedPosition
    }
    if (to.hash) {
      return { el: to.hash, behavior: 'smooth' }
    }
    return { top: 0 }
  },
})

/** 按角色给出登录后的默认落地页 */
export function defaultRouteFor(roles: string[]): string {
  if (roles.includes(RoleCode.Admin) || roles.includes(RoleCode.Regulator)) {
    return '/dashboard'
  }
  if (roles.includes(RoleCode.Inspector)) {
    return '/inspections'
  }
  if (roles.includes(RoleCode.Farmer) || roles.includes(RoleCode.Enterprise)) {
    return '/batches'
  }
  if (roles.includes(RoleCode.Consumer)) {
    return '/account'
  }
  return '/'
}

router.beforeEach(async (to) => {
  const auth = useAuthStore()

  // 首次进入或刷新页面时恢复会话（令牌 → /api/auth/me）
  if (!auth.initialized) {
    await auth.ensureInitialized()
  }

  if (to.meta.guestOnly && auth.isLoggedIn) {
    return defaultRouteFor(auth.roles)
  }

  if (to.meta.requiresAuth && !auth.isLoggedIn) {
    return { path: '/login', query: { redirect: to.fullPath } }
  }

  if (to.meta.roles && to.meta.roles.length > 0 && !auth.hasAnyRole(to.meta.roles)) {
    return { path: '/403', query: { from: to.fullPath } }
  }

  return true
})

router.afterEach((to) => {
  const title = to.meta.title ? `${to.meta.title} · ${APP_NAME}` : appTitleFallback()
  document.title = title
})

function appTitleFallback(): string {
  return `${APP_NAME} · 食品安全溯源平台`
}

export default router
