import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { recallApi } from '@/api/recall'
import { resolveErrorMessage } from '@/api/error'
import type { RecallNotification } from '@/api/types'
import { useAuthStore } from './auth'

/**
 * 召回通知状态：登录后拉取“我的通知”，提供未读数与标记已读。
 */
export const useNotificationStore = defineStore('notification', () => {
  const auth = useAuthStore()

  const items = ref<RecallNotification[]>([])
  const loading = ref(false)
  const error = ref('')
  const loaded = ref(false)

  const unreadItems = computed(() => items.value.filter((item) => !item.readAt))
  const unreadCount = computed(() => unreadItems.value.length)

  async function fetchMine(force = false): Promise<void> {
    if (!auth.hasToken) {
      reset()
      return
    }
    if (loaded.value && !force) {
      return
    }

    loading.value = true
    error.value = ''
    try {
      items.value = await recallApi.myNotifications()
      loaded.value = true
    } catch (err) {
      error.value = resolveErrorMessage(err, '通知加载失败')
    } finally {
      loading.value = false
    }
  }

  async function markRead(id: number): Promise<void> {
    const target = items.value.find((item) => item.id === id)
    if (!target || target.readAt) {
      return
    }
    await recallApi.markRead(id)
    target.readAt = new Date().toISOString()
  }

  async function markAllRead(): Promise<number> {
    const pending = unreadItems.value.slice()
    let count = 0
    for (const item of pending) {
      try {
        await recallApi.markRead(item.id)
        item.readAt = new Date().toISOString()
        count += 1
      } catch {
        // 单条失败不影响其他通知
      }
    }
    return count
  }

  function reset(): void {
    items.value = []
    loaded.value = false
    error.value = ''
    loading.value = false
  }

  return {
    items,
    loading,
    error,
    loaded,
    unreadItems,
    unreadCount,
    fetchMine,
    markRead,
    markAllRead,
    reset,
  }
})
