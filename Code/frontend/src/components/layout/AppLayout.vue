<template>
  <div class="app-layout">
    <div v-if="mobileOpen" class="app-layout__mask" @click="mobileOpen = false" />

    <aside
      class="app-sidebar"
      :class="{ 'is-collapsed': collapsed, 'is-mobile-open': mobileOpen }"
    >
      <div class="app-sidebar__brand">
        <BrandLogo light :to="homePath" />
      </div>

      <el-scrollbar class="app-sidebar__scroll">
        <nav class="app-nav">
          <div v-for="group in visibleGroups" :key="group.key" class="app-nav__group">
            <p v-if="!collapsed" class="app-nav__group-title">{{ group.title }}</p>
            <div v-else class="app-nav__divider" />
            <router-link
              v-for="item in group.items"
              :key="item.path"
              :to="item.path"
              class="app-nav__item"
              :class="{ 'is-active': isActive(item.path) }"
              :title="navTitle(item, auth.roles)"
            >
              <el-icon :size="17" class="app-nav__icon">
                <component :is="item.icon" />
              </el-icon>
              <span v-if="!collapsed" class="app-nav__label">{{ navTitle(item, auth.roles) }}</span>
              <span
                v-if="!collapsed && item.badge === 'notifications' && notifications.unreadCount > 0"
                class="app-nav__badge"
              >
                {{ notifications.unreadCount > 99 ? '99+' : notifications.unreadCount }}
              </span>
            </router-link>
          </div>
        </nav>
      </el-scrollbar>

      <div v-if="!collapsed" class="app-sidebar__footer">
        <span class="app-sidebar__footer-dot" />
        哈希链存证 · v{{ APP_VERSION }}
      </div>
    </aside>

    <div class="app-main" :class="{ 'is-collapsed': collapsed }">
      <header class="app-header">
        <div class="app-header__left">
          <button class="app-icon-btn" type="button" :aria-label="collapsed ? '展开导航' : '收起导航'" @click="toggleSidebar">
            <el-icon :size="18">
              <Expand v-if="collapsed" />
              <Fold v-else />
            </el-icon>
          </button>
          <el-breadcrumb separator="/" class="app-breadcrumb">
            <el-breadcrumb-item v-if="route.meta.group">{{ route.meta.group }}</el-breadcrumb-item>
            <el-breadcrumb-item>{{ route.meta.title }}</el-breadcrumb-item>
          </el-breadcrumb>
        </div>

        <div class="app-header__right">
          <el-tooltip content="公开溯源查询" placement="bottom">
            <button class="app-icon-btn" type="button" aria-label="公开溯源查询" @click="router.push('/trace')">
              <el-icon :size="17"><Search /></el-icon>
            </button>
          </el-tooltip>

          <el-tooltip content="召回通知" placement="top">
            <span class="app-header__notify">
              <el-popover
                placement="bottom-end"
                :width="360"
                trigger="click"
                popper-class="notify-popover"
                @show="refreshNotifications"
              >
                <template #reference>
                  <button class="app-icon-btn" type="button" aria-label="召回通知">
                    <el-badge :value="notifications.unreadCount" :hidden="notifications.unreadCount === 0" :max="99">
                      <el-icon :size="18"><Bell /></el-icon>
                    </el-badge>
                  </button>
                </template>

                <div class="notify">
                  <div class="notify__head">
                    <div class="notify__title">
                      召回通知
                      <span v-if="notifications.unreadCount > 0" class="notify__unread">
                        {{ notifications.unreadCount }} 条未读
                      </span>
                    </div>
                    <el-button
                      link
                      type="primary"
                      size="small"
                      :disabled="notifications.unreadCount === 0 || markingAll"
                      :loading="markingAll"
                      @click="markAllRead"
                    >
                      全部已读
                    </el-button>
                  </div>

                  <div v-if="notifications.loading" class="notify__placeholder">正在加载通知…</div>
                  <div v-else-if="notifications.error" class="notify__placeholder text-danger">
                    {{ notifications.error }}
                  </div>
                  <div v-else-if="notifications.items.length === 0" class="notify__placeholder">
                    暂无召回通知，保持关注即可。
                  </div>
                  <ul v-else class="notify__list">
                    <li
                      v-for="item in previewItems"
                      :key="item.id"
                      class="notify__item"
                      :class="{ 'is-unread': !item.readAt }"
                      @click="openNotification(item)"
                    >
                      <span class="notify__dot" />
                      <div class="notify__body">
                        <p class="notify__content">{{ item.notifyContent }}</p>
                        <span class="notify__time">{{ relativeTime(item.notifiedAt) }}</span>
                      </div>
                    </li>
                  </ul>

                  <el-button class="notify__more" text type="primary" @click="goNotifications">
                    查看全部通知
                  </el-button>
                </div>
              </el-popover>
            </span>
          </el-tooltip>

          <el-dropdown trigger="click" @command="handleUserCommand">
            <button class="app-user" type="button">
              <span class="app-user__avatar">{{ avatarText }}</span>
              <span class="app-user__meta">
                <strong>{{ auth.displayName }}</strong>
                <em>{{ auth.mainRoleLabel }}</em>
              </span>
              <el-icon :size="12"><ArrowDown /></el-icon>
            </button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item command="account">
                  <el-icon><User /></el-icon>
                  个人中心
                </el-dropdown-item>
                <el-dropdown-item
                  v-if="auth.hasAnyRole([RoleCode.Farmer, RoleCode.Enterprise, RoleCode.Inspector])"
                  command="subject"
                >
                  <el-icon><OfficeBuilding /></el-icon>
                  主体档案
                </el-dropdown-item>
                <el-dropdown-item command="public">
                  <el-icon><Search /></el-icon>
                  公开查询首页
                </el-dropdown-item>
                <el-dropdown-item divided command="logout">
                  <el-icon><SwitchButton /></el-icon>
                  退出登录
                </el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
        </div>
      </header>

      <main class="app-content">
        <router-view />
      </main>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  ArrowDown,
  Bell,
  Expand,
  Fold,
  OfficeBuilding,
  Search,
  SwitchButton,
  User,
} from '@element-plus/icons-vue'
import BrandLogo from './BrandLogo.vue'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notification'
import { navGroups, navTitle } from '@/constants/nav'
import { defaultRouteFor } from '@/router'
import { APP_VERSION } from '@/config'
import { RoleCode, type RecallNotification } from '@/api/types'
import { relativeTime } from '@/utils/format'
import { showLogoutResult } from '@/utils/logout'
import { useConfirm } from '@/composables/useConfirm'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const notifications = useNotificationStore()
const { confirm } = useConfirm()

const collapsed = ref(false)
const mobileOpen = ref(false)
const isMobile = ref(false)
const markingAll = ref(false)

// 顶部通知定时刷新句柄
let notificationTimer: number | null = null

const visibleGroups = computed(() =>
  navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => auth.hasAnyRole(item.roles)) }))
    .filter((group) => group.items.length > 0),
)

const homePath = computed(() => defaultRouteFor(auth.roles))
const avatarText = computed(() => (auth.displayName || '用户').slice(0, 1))
const previewItems = computed(() => {
  const sorted = notifications.items.slice().sort((a, b) => {
    if (!a.readAt && b.readAt) return -1
    if (a.readAt && !b.readAt) return 1
    return (b.notifiedAt ?? '').localeCompare(a.notifiedAt ?? '')
  })
  return sorted.slice(0, 5)
})

function isActive(path: string): boolean {
  if (path === '/') {
    return route.path === '/'
  }
  return route.path === path || route.path.startsWith(`${path}/`)
}

function updateViewport(): void {
  isMobile.value = window.innerWidth < 980
  if (!isMobile.value) {
    mobileOpen.value = false
  }
}

function toggleSidebar(): void {
  if (isMobile.value) {
    mobileOpen.value = !mobileOpen.value
  } else {
    collapsed.value = !collapsed.value
  }
}

onMounted(() => {
  window.addEventListener('resize', updateViewport)
  updateViewport()
  void notifications.fetchMine()
  // 长时间停留在工作台时也定期刷新未读角标
  notificationTimer = window.setInterval(() => {
    void notifications.fetchMine(true)
  }, 60_000)
})

onBeforeUnmount(() => {
  window.removeEventListener('resize', updateViewport)
  if (notificationTimer !== null) {
    window.clearInterval(notificationTimer)
    notificationTimer = null
  }
})

// 打开通知面板时强制获取最新通知
function refreshNotifications(): void {
  void notifications.fetchMine(true)
}

watch(
  () => route.fullPath,
  () => {
    mobileOpen.value = false
  },
)

async function markAllRead(): Promise<void> {
  markingAll.value = true
  try {
    const count = await notifications.markAllRead()
    ElMessage.success(count > 0 ? `已将 ${count} 条通知标记为已读` : '没有未读通知')
  } finally {
    markingAll.value = false
  }
}

async function openNotification(item: RecallNotification): Promise<void> {
  if (!item.readAt) {
    try {
      await notifications.markRead(item.id)
    } catch {
      // 标记失败不阻塞跳转
    }
  }
  await router.push('/notifications')
}

function goNotifications(): void {
  void router.push('/notifications')
}

async function handleUserCommand(command: string): Promise<void> {
  if (command === 'account') {
    void router.push('/account')
    return
  }
  if (command === 'subject') {
    void router.push('/subjects/mine')
    return
  }
  if (command === 'public') {
    void router.push('/')
    return
  }
  if (command === 'logout') {
    const approved = await confirm({
      title: '退出登录',
      message: '确认退出当前账号？退出后所有设备需要重新登录。',
      confirmText: '退出登录',
    })
    if (!approved) {
      return
    }
    const serverConfirmed = await auth.logout()
    notifications.reset()
    showLogoutResult(serverConfirmed)
    void router.push('/login')
  }
}
</script>

<style scoped>
.app-layout {
  min-height: 100vh;
}

/* ============================== 侧边栏 ============================== */

.app-sidebar {
  position: fixed;
  inset: 0 auto 0 0;
  width: 238px;
  z-index: 40;
  display: flex;
  flex-direction: column;
  background: linear-gradient(168deg, #08211f 0%, #0a302c 45%, #0b3a34 100%);
  color: rgba(232, 247, 243, 0.82);
  transition: width 0.22s ease, transform 0.24s ease;
  box-shadow: 8px 0 30px rgba(7, 34, 31, 0.12);
}

.app-sidebar::after {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  background: radial-gradient(circle at 20% 0%, rgba(48, 168, 152, 0.18), transparent 45%);
}

.app-sidebar.is-collapsed {
  width: 74px;
}

.app-sidebar__brand {
  position: relative;
  z-index: 1;
  height: 68px;
  padding: 0 18px;
  display: flex;
  align-items: center;
  border-bottom: 1px solid rgba(255, 255, 255, 0.07);
  overflow: hidden;
}

.app-sidebar.is-collapsed .app-sidebar__brand {
  padding: 0;
  justify-content: center;
}

.app-sidebar.is-collapsed .app-sidebar__brand :deep(.brand__text) {
  display: none;
}

.app-sidebar__scroll {
  position: relative;
  z-index: 1;
  flex: 1;
  padding: 12px 10px 8px;
}

.app-nav__group + .app-nav__group {
  margin-top: 14px;
}

.app-nav__group-title {
  padding: 4px 12px 6px;
  font-size: 10.5px;
  letter-spacing: 1.4px;
  color: rgba(198, 229, 222, 0.4);
  font-weight: 600;
  text-transform: uppercase;
}

.app-nav__divider {
  height: 1px;
  margin: 8px 10px;
  background: rgba(255, 255, 255, 0.08);
}

.app-nav__item {
  position: relative;
  display: flex;
  align-items: center;
  gap: 10px;
  height: 40px;
  padding: 0 12px;
  margin-bottom: 2px;
  border-radius: 9px;
  color: rgba(226, 243, 239, 0.72);
  font-size: 13.5px;
  font-weight: 500;
  transition: background 0.16s ease, color 0.16s ease;
  overflow: hidden;
}

.app-nav__item:hover {
  background: rgba(255, 255, 255, 0.06);
  color: #eafffb;
}

.app-nav__item.is-active {
  background: linear-gradient(90deg, rgba(39, 154, 139, 0.32), rgba(39, 154, 139, 0.1));
  color: #eafffb;
  box-shadow: inset 0 0 0 1px rgba(105, 205, 189, 0.16);
}

.app-nav__item.is-active::before {
  content: '';
  position: absolute;
  left: 0;
  top: 9px;
  bottom: 9px;
  width: 3px;
  border-radius: 0 3px 3px 0;
  background: #6fd2c1;
}

.app-nav__icon {
  flex: 0 0 auto;
  opacity: 0.9;
}

.app-nav__label {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.app-nav__badge {
  margin-left: auto;
  min-width: 18px;
  height: 18px;
  padding: 0 5px;
  border-radius: 9px;
  background: #d95c48;
  color: #fff;
  font-size: 10.5px;
  line-height: 18px;
  text-align: center;
  font-weight: 600;
}

.app-sidebar.is-collapsed .app-nav__item {
  justify-content: center;
  padding: 0;
}

.app-sidebar.is-collapsed .app-nav__group {
  margin-top: 6px;
}

.app-sidebar__footer {
  position: relative;
  z-index: 1;
  padding: 14px 20px 18px;
  border-top: 1px solid rgba(255, 255, 255, 0.07);
  font-size: 11px;
  color: rgba(198, 229, 222, 0.42);
  display: flex;
  align-items: center;
  gap: 7px;
}

.app-sidebar__footer-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #4fc0ac;
  box-shadow: 0 0 0 3px rgba(79, 192, 172, 0.14);
}

/* ============================== 主区域 ============================== */

.app-main {
  min-height: 100vh;
  margin-left: 238px;
  display: flex;
  flex-direction: column;
  transition: margin-left 0.22s ease;
}

.app-main.is-collapsed {
  margin-left: 74px;
}

.app-header {
  position: sticky;
  top: 0;
  z-index: 25;
  height: 64px;
  padding: 0 26px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  background: rgba(255, 255, 255, 0.92);
  backdrop-filter: blur(10px);
  border-bottom: 1px solid var(--fs-border);
}

.app-header__left {
  display: flex;
  align-items: center;
  gap: 14px;
  min-width: 0;
}

.app-breadcrumb {
  font-size: 13px;
}

.app-breadcrumb :deep(.el-breadcrumb__inner) {
  color: var(--fs-muted);
  font-weight: 500;
}

.app-breadcrumb :deep(.el-breadcrumb__item:last-child .el-breadcrumb__inner) {
  color: var(--fs-ink);
  font-weight: 650;
}

.app-header__right {
  display: flex;
  align-items: center;
  gap: 8px;
}

.app-header__notify {
  display: inline-flex;
  align-items: center;
}

.app-icon-btn {
  position: relative;
  width: 36px;
  height: 36px;
  border-radius: 9px;
  border: 1px solid transparent;
  background: transparent;
  color: #526a65;
  display: inline-grid;
  place-items: center;
  cursor: pointer;
  transition: background 0.16s ease, color 0.16s ease, border-color 0.16s ease;
}

.app-icon-btn:hover {
  background: var(--fs-primary-050);
  color: var(--fs-primary);
  border-color: #dcece9;
}

.app-user {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 10px 4px 4px;
  border-radius: 999px;
  border: 1px solid var(--fs-border);
  background: #fff;
  cursor: pointer;
  margin-left: 6px;
}

.app-user:hover {
  border-color: #b9d8d4;
}

.app-user__avatar {
  width: 30px;
  height: 30px;
  border-radius: 50%;
  background: linear-gradient(145deg, #16897e, #0a5953);
  color: #fff;
  display: grid;
  place-items: center;
  font-size: 13px;
  font-weight: 600;
}

.app-user__meta {
  display: flex;
  flex-direction: column;
  line-height: 1.2;
  text-align: left;
}

.app-user__meta strong {
  font-size: 12.5px;
  color: var(--fs-ink);
  font-weight: 600;
  max-width: 110px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.app-user__meta em {
  font-style: normal;
  font-size: 10.5px;
  color: var(--fs-muted);
}

.app-content {
  flex: 1;
  min-width: 0;
}

/* ============================== 通知面板 ============================== */

.notify__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  padding-bottom: 8px;
  border-bottom: 1px solid var(--fs-border);
}

.notify__title {
  font-weight: 650;
  font-size: 14px;
  color: var(--fs-ink);
  display: flex;
  align-items: center;
  gap: 8px;
}

.notify__unread {
  font-size: 11px;
  font-weight: 500;
  color: var(--fs-danger);
  background: var(--fs-danger-soft);
  border-radius: 999px;
  padding: 1px 8px;
}

.notify__placeholder {
  padding: 26px 8px;
  text-align: center;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.notify__list {
  list-style: none;
  margin: 0;
  padding: 4px 0;
  max-height: 320px;
  overflow-y: auto;
}

.notify__item {
  display: flex;
  gap: 9px;
  padding: 9px 6px;
  border-radius: 8px;
  cursor: pointer;
}

.notify__item:hover {
  background: #f6fbfa;
}

.notify__dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #c9d8d5;
  margin-top: 7px;
  flex: 0 0 auto;
}

.notify__item.is-unread .notify__dot {
  background: var(--fs-danger);
}

.notify__body {
  min-width: 0;
}

.notify__content {
  font-size: 12.5px;
  color: var(--fs-text);
  line-height: 1.6;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.notify__item.is-unread .notify__content {
  color: var(--fs-ink);
  font-weight: 500;
}

.notify__time {
  font-size: 11px;
  color: var(--fs-subtle);
  margin-top: 2px;
  display: inline-block;
}

.notify__more {
  width: 100%;
  border-top: 1px solid var(--fs-border);
  border-radius: 0;
  margin-top: 4px;
}

/* ============================== 移动端 ============================== */

.app-layout__mask {
  position: fixed;
  inset: 0;
  z-index: 35;
  background: rgba(8, 30, 28, 0.45);
  backdrop-filter: blur(2px);
}

@media (max-width: 980px) {
  .app-sidebar {
    transform: translateX(-100%);
    width: 250px;
  }

  .app-sidebar.is-mobile-open {
    transform: translateX(0);
    box-shadow: 20px 0 50px rgba(6, 28, 26, 0.35);
  }

  .app-sidebar.is-collapsed {
    width: 250px;
  }

  .app-sidebar.is-collapsed .app-sidebar__brand {
    padding: 0 18px;
    justify-content: flex-start;
  }

  .app-sidebar.is-collapsed .app-sidebar__brand :deep(.brand__text) {
    display: flex;
  }

  .app-sidebar.is-collapsed .app-nav__item {
    justify-content: flex-start;
    padding: 0 12px;
  }

  .app-main,
  .app-main.is-collapsed {
    margin-left: 0;
  }

  .app-header {
    padding: 0 16px;
  }

  .app-user__meta {
    display: none;
  }

  .app-user {
    padding: 4px;
  }

  .app-breadcrumb :deep(.el-breadcrumb__item:first-child) {
    display: none;
  }
}
</style>
