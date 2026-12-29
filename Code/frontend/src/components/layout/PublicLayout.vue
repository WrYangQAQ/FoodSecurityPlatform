<template>
  <div class="public-layout">
    <header class="public-header">
      <div class="public-header__inner">
        <BrandLogo />

        <nav class="public-nav">
          <router-link to="/" class="public-nav__link" :class="{ 'is-active': route.path === '/' }">
            平台首页
          </router-link>
          <router-link to="/trace" class="public-nav__link" :class="{ 'is-active': route.path === '/trace' }">
            溯源查询
          </router-link>
          <router-link to="/products" class="public-nav__link" :class="{ 'is-active': route.path.startsWith('/products') }">
            产品目录
          </router-link>
        </nav>

        <div class="public-header__right">
          <template v-if="auth.isLoggedIn">
            <el-tooltip content="我的召回通知" placement="bottom">
              <button class="public-icon-btn" type="button" @click="router.push('/notifications')">
                <el-badge :value="notifications.unreadCount" :hidden="notifications.unreadCount === 0" :max="99">
                  <el-icon :size="18"><Bell /></el-icon>
                </el-badge>
              </button>
            </el-tooltip>

            <el-dropdown trigger="click" @command="handleCommand">
              <button class="public-user" type="button">
                <span class="public-user__avatar">{{ avatarText }}</span>
                <span class="public-user__name">{{ auth.displayName }}</span>
                <el-icon :size="12"><ArrowDown /></el-icon>
              </button>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item command="workspace">
                    <el-icon><Odometer /></el-icon>
                    进入工作台
                  </el-dropdown-item>
                  <el-dropdown-item command="account">
                    <el-icon><User /></el-icon>
                    个人中心
                  </el-dropdown-item>
                  <el-dropdown-item divided command="logout">
                    <el-icon><SwitchButton /></el-icon>
                    退出登录
                  </el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </template>

          <template v-else>
            <el-button text @click="goLogin">登录</el-button>
            <el-button type="primary" @click="router.push('/register')">注册账号</el-button>
          </template>
        </div>
      </div>
    </header>

    <main class="public-main">
      <router-view />
    </main>

    <footer class="public-footer">
      <div class="public-footer__inner">
        <div class="public-footer__brand">
          <BrandLogo light />
          <p>以哈希链存证为核心，连接生产、加工、仓储、物流与监管，让每一份食品都有据可查。</p>
        </div>
        <div class="public-footer__links">
          <router-link to="/trace">溯源查询</router-link>
          <router-link to="/products">产品目录</router-link>
          <router-link to="/login">工作人员登录</router-link>
          <router-link to="/register">主体入驻</router-link>
        </div>
        <div class="public-footer__meta">
          <span>课程设计演示系统 · {{ APP_VERSION }}</span>
          <span>来源可查 · 过程可追溯 · 信息有保障</span>
        </div>
      </div>
    </footer>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ArrowDown, Bell, Odometer, SwitchButton, User } from '@element-plus/icons-vue'
import BrandLogo from './BrandLogo.vue'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notification'
import { defaultRouteFor } from '@/router'
import { APP_VERSION } from '@/config'
import { showLogoutResult } from '@/utils/logout'
import { useConfirm } from '@/composables/useConfirm'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const notifications = useNotificationStore()
const { confirm } = useConfirm()

const avatarText = computed(() => (auth.displayName || '用户').slice(0, 1))

onMounted(() => {
  if (auth.isLoggedIn) {
    void notifications.fetchMine()
  }
})

function goLogin(): void {
  void router.push({ path: '/login', query: route.path === '/' ? undefined : { redirect: route.fullPath } })
}

async function handleCommand(command: string): Promise<void> {
  if (command === 'workspace') {
    void router.push(defaultRouteFor(auth.roles))
    return
  }
  if (command === 'account') {
    void router.push('/account')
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
    void router.push('/')
  }
}
</script>

<style scoped>
.public-layout {
  min-height: 100vh;
  display: flex;
  flex-direction: column;
  background: var(--fs-bg);
}

.public-header {
  position: sticky;
  top: 0;
  z-index: 30;
  background: rgba(255, 255, 255, 0.92);
  backdrop-filter: blur(12px);
  border-bottom: 1px solid rgba(223, 233, 230, 0.9);
}

.public-header__inner {
  max-width: 1280px;
  margin: 0 auto;
  height: 68px;
  padding: 0 28px;
  display: flex;
  align-items: center;
  gap: 36px;
}

.public-nav {
  display: flex;
  align-items: center;
  gap: 4px;
  flex: 1;
}

.public-nav__link {
  padding: 7px 14px;
  border-radius: 8px;
  color: #4a615c;
  font-size: 14px;
  font-weight: 500;
  transition: background 0.18s ease, color 0.18s ease;
}

.public-nav__link:hover {
  color: var(--fs-primary);
  background: var(--fs-primary-050);
}

.public-nav__link.is-active {
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  font-weight: 650;
}

.public-header__right {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-left: auto;
}

.public-icon-btn {
  border: 1px solid var(--fs-border);
  background: #fff;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  display: grid;
  place-items: center;
  cursor: pointer;
  color: #4d6661;
  transition: border-color 0.18s ease, color 0.18s ease;
}

.public-icon-btn:hover {
  color: var(--fs-primary);
  border-color: #b9d8d4;
}

.public-user {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  border: 1px solid var(--fs-border);
  background: #fff;
  border-radius: 999px;
  padding: 4px 12px 4px 4px;
  cursor: pointer;
  color: var(--fs-text);
}

.public-user__avatar {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: linear-gradient(145deg, #16897e, #0a5953);
  color: #fff;
  display: grid;
  place-items: center;
  font-size: 13px;
  font-weight: 600;
}

.public-user__name {
  font-size: 13px;
  max-width: 96px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.public-main {
  flex: 1;
}

.public-footer {
  margin-top: 40px;
  background: linear-gradient(160deg, #0a2522, #0b3b35 60%, #0d443d);
  color: rgba(231, 246, 242, 0.78);
}

.public-footer__inner {
  max-width: 1280px;
  margin: 0 auto;
  padding: 40px 28px 30px;
  display: grid;
  grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr) minmax(0, 1fr);
  gap: 32px;
}

.public-footer__brand p {
  margin-top: 14px;
  font-size: 12.5px;
  line-height: 1.8;
  max-width: 420px;
  color: rgba(226, 244, 240, 0.6);
}

.public-footer__links {
  display: flex;
  flex-direction: column;
  gap: 9px;
  font-size: 13px;
}

.public-footer__links a {
  color: rgba(226, 244, 240, 0.72);
}

.public-footer__links a:hover {
  color: #b9f0e6;
}

.public-footer__meta {
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 12px;
  color: rgba(226, 244, 240, 0.48);
  justify-self: end;
  text-align: right;
}

@media (max-width: 900px) {
  .public-header__inner {
    padding: 0 16px;
    gap: 16px;
  }

  .public-nav {
    gap: 0;
  }

  .public-nav__link {
    padding: 6px 9px;
    font-size: 13px;
  }

  .public-footer__inner {
    grid-template-columns: 1fr;
    gap: 22px;
    padding: 30px 18px 24px;
  }

  .public-footer__meta {
    justify-self: start;
    text-align: left;
  }
}

@media (max-width: 640px) {
  .public-header__inner {
    height: 60px;
    flex-wrap: nowrap;
  }

  .brand :deep(.brand__text em) {
    display: none;
  }

  .public-header__right .el-button {
    padding: 8px 10px;
  }

  .public-user__name {
    display: none;
  }

  .public-nav__link {
    padding: 6px 7px;
    font-size: 12.5px;
  }
}
</style>
