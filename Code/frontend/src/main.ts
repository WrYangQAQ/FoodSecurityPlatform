import { createApp } from 'vue'
import { createPinia } from 'pinia'
import ElementPlus, { ElMessage } from 'element-plus'
import zhCn from 'element-plus/es/locale/lang/zh-cn'
import * as ElementPlusIconsVue from '@element-plus/icons-vue'
import 'element-plus/dist/index.css'
import './styles/index.css'
import App from './App.vue'
import router from './router'
import { setSessionExpiredHandler } from './api/http'
import { getSessionId, readPersistedSession } from './api/tokens'
import { useAuthStore } from './stores/auth'
import { useNotificationStore } from './stores/notification'

const app = createApp(App)
const pinia = createPinia()

app.use(pinia)
app.use(router)
app.use(ElementPlus, { locale: zhCn })

// 注册全部 Element Plus 图标，模板中可直接使用 <el-icon><Refresh /></el-icon>
Object.entries(ElementPlusIconsVue).forEach(([name, component]) => {
  app.component(name, component)
})

// 令牌刷新失败：清空会话与通知，并回到登录页（保留原地址便于登录后返回）
const auth = useAuthStore(pinia)
const notifications = useNotificationStore(pinia)

setSessionExpiredHandler(async (clearedSessionId) => {
  // 只清理被判定失效的那一个会话；期间切到新账号时 clearSession 会拒绝清理
  const cleared = await auth.clearSession(clearedSessionId)
  if (!cleared) {
    return
  }

  // 清理完成后若又登录了新账号，不能再跳登录页或重置其通知
  const persisted = readPersistedSession()
  if (
    (persisted?.sessionId && persisted.sessionId !== clearedSessionId) ||
    (getSessionId() && getSessionId() !== clearedSessionId)
  ) {
    return
  }

  notifications.reset()
  ElMessage.warning({ message: '登录状态已失效，请重新登录', grouping: true })
  const current = router.currentRoute.value
  if (current.meta.requiresAuth) {
    void router.replace({ path: '/login', query: { redirect: current.fullPath } })
  }
})

app.mount('#app')
