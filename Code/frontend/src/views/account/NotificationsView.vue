<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="我的召回通知" :subtitle="`登录后自动获取与本人相关的召回站内通知，当前未读 ${notifications.unreadCount} 条。`">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :loading="notifications.loading" @click="refresh" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-tooltip content="全部标记已读" placement="top">
          <el-button
            type="primary"
            plain
            circle
            :disabled="notifications.unreadCount === 0"
            :loading="markingAll"
            aria-label="全部标记已读"
            @click="markAll"
          >
            <el-icon><Brush /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <section class="panel notify-toolbar">
      <el-radio-group v-model="filter" size="small">
        <el-radio-button value="all">全部 {{ notifications.items.length }}</el-radio-button>
        <el-radio-button value="unread">未读 {{ notifications.unreadCount }}</el-radio-button>
        <el-radio-button value="read">已读 {{ notifications.items.length - notifications.unreadCount }}</el-radio-button>
      </el-radio-group>
      <span class="subtle">点击「标记已读」后状态立即同步到服务端</span>
    </section>

    <ErrorState v-if="notifications.error" :message="notifications.error" @retry="refresh" />

    <div v-else-if="notifications.loading && notifications.items.length === 0" class="panel" style="padding: 22px">
      <el-skeleton :rows="5" animated />
    </div>

    <EmptyState
      v-else-if="visibleItems.length === 0"
      :title="filter === 'unread' ? '没有未读通知' : '暂无召回通知'"
      description="当监管人员对您关联的批次发起召回时，这里会收到站内通知。"
    >
      <template #action>
        <el-button v-if="filter !== 'all'" @click="filter = 'all'">查看全部通知</el-button>
        <el-button v-else @click="router.push('/trace')">去溯源查询</el-button>
      </template>
    </EmptyState>

    <div v-else class="notify-list">
      <article
        v-for="item in visibleItems"
        :key="item.id"
        class="notify-card"
        :class="{ 'is-unread': !item.readAt }"
      >
        <div class="notify-card__bar" />
        <div class="notify-card__body">
          <div class="notify-card__head">
            <div class="tag-row">
              <el-tag v-if="!item.readAt" type="danger" effect="light" size="small" round>未读</el-tag>
              <el-tag v-else type="info" effect="plain" size="small" round>已读</el-tag>
              <el-tag type="info" effect="plain" size="small">{{ item.targetTypeText }}</el-tag>
              <el-tag type="info" effect="plain" size="small">{{ item.channelText }}</el-tag>
            </div>
            <span class="subtle">{{ relativeTime(item.notifiedAt) }}</span>
          </div>

          <p class="notify-card__content">{{ item.notifyContent }}</p>

          <div class="notify-card__meta">
            <span v-if="item.targetUserName">接收账号：{{ item.targetUserName }}</span>
            <span v-if="item.targetContactMasked">联系方式：{{ item.targetContactMasked }}</span>
            <span>通知时间：{{ formatDateTime(item.notifiedAt) }}</span>
            <span v-if="item.readAt">已读时间：{{ formatDateTime(item.readAt) }}</span>
            <span>发送状态：{{ item.notifyStatusText }}</span>
          </div>

          <div class="notify-card__actions">
            <el-button v-if="!item.readAt" size="small" type="primary" plain @click="markRead(item)">
              标记已读
            </el-button>
            <el-button size="small" link type="primary" @click="openRecall(item)">
              查看完整召回单
            </el-button>
          </div>
        </div>
      </article>
    </div>

    <el-dialog v-model="recallDialog" title="召回单详情" width="560px" align-center>
      <div v-if="recallLoading" style="padding: 10px"><el-skeleton :rows="4" animated /></div>
      <ErrorState v-else-if="recallError" :message="recallError" @retry="reloadRecall" />
      <div v-else-if="recall">
        <div class="recall-head">
          <div>
            <div class="mono recall-no">{{ recall.recallNo }}</div>
            <div class="subtle">{{ recall.productName }} · {{ recall.batchNo }}</div>
          </div>
          <div class="tag-row">
            <StatusTag kind="recallLevel" :value="recall.level" :text="recall.levelText" />
            <StatusTag kind="recallStatus" :value="recall.status" :text="recall.statusText" />
          </div>
        </div>
        <div class="recall-reason">{{ recall.reason }}</div>
        <div class="kv-grid mt-16">
          <div class="kv-item">
            <div class="kv-item__label">发起人</div>
            <div class="kv-item__value">{{ recall.createdByName }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">发起时间</div>
            <div class="kv-item__value">{{ formatDateTime(recall.createdAt) }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">完成时间</div>
            <div class="kv-item__value">{{ recall.completedAt ? formatDateTime(recall.completedAt) : '尚未完成' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">通知数量</div>
            <div class="kv-item__value">{{ recall.notifications.length }} 条</div>
          </div>
        </div>
        <el-button v-if="canManageRecalls" class="mt-16" link type="primary" @click="router.push('/recalls')">前往召回管理</el-button>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { Brush, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import { recallApi } from '@/api/recall'
import { resolveErrorMessage, showError } from '@/api/error'
import type { Recall, RecallNotification } from '@/api/types'
import { useNotificationStore } from '@/stores/notification'
import { useAuthStore } from '@/stores/auth'
import { formatDateTime, relativeTime } from '@/utils/format'

const router = useRouter()
const notifications = useNotificationStore()
const auth = useAuthStore()

const filter = ref<'all' | 'unread' | 'read'>('all')
const markingAll = ref(false)

const recallDialog = ref(false)
const recallLoading = ref(false)
const recallError = ref('')
const recall = ref<Recall | null>(null)
const activeRecallId = ref<number | null>(null)

const canManageRecalls = computed(() => auth.hasAnyRole(['REGULATOR', 'ADMIN']))

const visibleItems = computed(() => {
  if (filter.value === 'unread') {
    return notifications.items.filter((item) => !item.readAt)
  }
  if (filter.value === 'read') {
    return notifications.items.filter((item) => item.readAt)
  }
  return notifications.items
})

async function refresh(): Promise<void> {
  await notifications.fetchMine(true)
}

async function markAll(): Promise<void> {
  markingAll.value = true
  try {
    const count = await notifications.markAllRead()
    ElMessage.success(count > 0 ? `已将 ${count} 条通知标记为已读` : '没有未读通知')
  } finally {
    markingAll.value = false
  }
}

async function markRead(item: RecallNotification): Promise<void> {
  if (item.readAt) {
    return
  }
  try {
    await notifications.markRead(item.id)
    ElMessage.success('已标记为已读')
  } catch (error) {
    showError(error, '标记已读失败')
  }
}

async function openRecall(item: RecallNotification): Promise<void> {
  activeRecallId.value = item.recallId
  recallDialog.value = true
  await loadRecall()
}

async function loadRecall(): Promise<void> {
  if (!activeRecallId.value) {
    return
  }
  recallLoading.value = true
  recallError.value = ''
  recall.value = null
  try {
    recall.value = await recallApi.get(activeRecallId.value)
  } catch (error) {
    recallError.value = resolveErrorMessage(error, '召回单加载失败')
  } finally {
    recallLoading.value = false
  }
}

function reloadRecall(): void {
  void loadRecall()
}

onMounted(() => {
  void notifications.fetchMine(true)
})
</script>

<style scoped>
.notify-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 14px 18px;
  margin-bottom: 16px;
}

.notify-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.notify-card {
  position: relative;
  display: flex;
  background: #fff;
  border: 1px solid var(--fs-border);
  border-radius: var(--fs-radius);
  box-shadow: var(--fs-shadow);
  overflow: hidden;
}

.notify-card.is-unread {
  border-color: #f0d4ce;
  background: linear-gradient(120deg, #fffafa, #ffffff 55%);
}

.notify-card__bar {
  width: 4px;
  background: #dfe9e6;
  flex: 0 0 auto;
}

.notify-card.is-unread .notify-card__bar {
  background: linear-gradient(180deg, #d95845, #b03427);
}

.notify-card__body {
  flex: 1;
  min-width: 0;
  padding: 16px 18px;
}

.notify-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.notify-card__content {
  margin-top: 10px;
  font-size: 14px;
  line-height: 1.75;
  color: var(--fs-text);
}

.notify-card.is-unread .notify-card__content {
  color: var(--fs-ink);
  font-weight: 500;
}

.notify-card__meta {
  margin-top: 10px;
  display: flex;
  align-items: center;
  gap: 6px 18px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.notify-card__actions {
  margin-top: 12px;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.recall-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding-bottom: 12px;
  border-bottom: 1px solid var(--fs-border);
}

.recall-no {
  font-size: 15px;
  font-weight: 650;
  color: var(--fs-ink);
}

.recall-reason {
  margin-top: 12px;
  padding: 12px 14px;
  border-radius: 9px;
  background: var(--fs-danger-soft);
  border: 1px solid #f1d5d0;
  color: #8a2c22;
  font-size: 13px;
  line-height: 1.75;
}

.mt-16 {
  margin-top: 16px;
}
</style>
