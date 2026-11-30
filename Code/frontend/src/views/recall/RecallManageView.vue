<template>
  <div class="fs-page">
    <PageHeader title="召回管理" subtitle="对存在食品安全风险的批次发起召回，系统会自动向参与主体发送站内通知并写入召回存证。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="refresh" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button type="danger" plain @click="openCreate">
          <el-icon><Warning /></el-icon>
          发起召回
        </el-button>
      </template>
    </PageHeader>

    <div v-if="activeCount > 0" class="alert-strip alert-strip--danger" style="margin-bottom: 16px">
      <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
      <div class="alert-strip__body">
        <div class="alert-strip__title">当前有 {{ activeCount }} 个批次处于召回进行中</div>
        请持续跟进处置进度，完成召回后及时点击「完成召回」并写入召回完成存证。
      </div>
    </div>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无召回单"
      empty-description="当前筛选条件下没有召回记录。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="召回编号 / 批次号" clearable style="width: 200px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="召回状态">
            <el-select v-model="query.status" placeholder="全部状态" clearable style="width: 140px">
              <el-option v-for="option in recallStatusOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="召回级别">
            <el-select v-model="query.level" placeholder="全部级别" clearable style="width: 130px">
              <el-option v-for="option in recallLevelOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <span class="subtle">进行中的召回以醒目警示色标记；同一批次同时最多一个进行中召回单。</span>
      </template>

      <el-table :data="items" stripe row-key="id" :row-class-name="rowClassName">
        <el-table-column label="召回编号" width="175">
          <template #default="{ row }">
            <el-button link type="primary" class="mono" @click="openDetail(row.id)">{{ row.recallNo }}</el-button>
          </template>
        </el-table-column>
        <el-table-column label="批次 / 产品" min-width="200">
          <template #default="{ row }">
            <div class="recall-cell">
              <span class="mono" style="font-size: 12px">{{ row.batchNo }}</span>
              <span class="subtle">{{ row.productName }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="级别" width="90">
          <template #default="{ row }">
            <StatusTag kind="recallLevel" :value="row.level" :text="row.levelText" />
          </template>
        </el-table-column>
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <StatusTag kind="recallStatus" :value="row.status" :text="row.statusText" />
          </template>
        </el-table-column>
        <el-table-column prop="reason" label="召回原因" min-width="230" show-overflow-tooltip />
        <el-table-column label="通知" width="80" align="center">
          <template #default="{ row }">{{ row.notificationCount }}</template>
        </el-table-column>
        <el-table-column label="发起时间" width="160">
          <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="190" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="openDetail(row.id)">详情</el-button>
              <el-button
                v-if="row.status === RecallStatus.InProgress"
                link
                type="danger"
                size="small"
                @click="askComplete(row)"
              >
                完成召回
              </el-button>
              <el-button
                v-if="row.status === RecallStatus.Completed"
                link
                type="info"
                size="small"
                @click="openDetail(row.id)"
              >
                通知记录
              </el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <!-- 发起召回 -->
    <el-dialog v-model="createVisible" title="发起召回" width="600px" align-center @closed="resetCreateForm">
      <div class="alert-strip alert-strip--danger" style="margin-bottom: 16px">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          发起召回会写入哈希链存证，并向批次参与主体发送站内通知。请确保召回原因真实、准确。
        </div>
      </div>

      <el-form ref="createFormRef" :model="createForm" :rules="createRules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="召回批次" prop="batchId">
          <BatchSelect v-model="createForm.batchId" placeholder="搜索需要召回的批次" />
        </el-form-item>

        <el-form-item label="召回级别" prop="level">
          <el-radio-group v-model="createForm.level">
            <el-radio v-for="option in recallLevelOptions" :key="option.value" :value="option.value">
              {{ option.label }}
            </el-radio>
          </el-radio-group>
        </el-form-item>

        <el-form-item label="召回原因" prop="reason">
          <el-input
            v-model="createForm.reason"
            type="textarea"
            :rows="4"
            maxlength="500"
            show-word-limit
            placeholder="请说明召回原因，例如：抽检发现农残超标，涉及批次需全部下架召回"
          />
        </el-form-item>

        <el-form-item label="通知参与主体">
          <el-switch v-model="createForm.notifyParticipants" active-text="发送站内通知" inactive-text="不通知" />
          <span class="subtle" style="margin-left: 10px">通知将展示在参与方账号的“我的召回通知”中</span>
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="createVisible = false">取消</el-button>
        <el-button type="danger" :loading="creating" @click="createRecall">确认发起召回</el-button>
      </template>
    </el-dialog>

    <!-- 详情 -->
    <el-drawer v-model="detailVisible" title="召回单详情" size="640px">
      <div v-if="detailLoading" style="padding: 8px"><el-skeleton :rows="7" animated /></div>
      <ErrorState v-else-if="detailError" :message="detailError" @retry="loadDetail" />
      <template v-else-if="detail">
        <div class="detail-head">
          <div>
            <div class="mono detail-no">{{ detail.recallNo }}</div>
            <h2>{{ detail.productName }}</h2>
            <p class="subtle">批次 {{ detail.batchNo }} · 发起人 {{ detail.createdByName }}</p>
          </div>
          <div class="tag-row">
            <StatusTag kind="recallLevel" :value="detail.level" :text="detail.levelText" size="default" />
            <StatusTag kind="recallStatus" :value="detail.status" :text="detail.statusText" size="default" />
          </div>
        </div>

        <div class="reason-box">
          <span class="subtle">召回原因</span>
          <p>{{ detail.reason }}</p>
        </div>

        <div class="kv-grid mt-16">
          <div class="kv-item">
            <div class="kv-item__label">发起时间</div>
            <div class="kv-item__value">{{ formatDateTime(detail.createdAt) }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">完成时间</div>
            <div class="kv-item__value">{{ detail.completedAt ? formatDateTime(detail.completedAt) : '尚未完成' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">通知数量</div>
            <div class="kv-item__value">{{ detail.notifications.length }} 条</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">已读数量</div>
            <div class="kv-item__value">{{ readCount }} 条</div>
          </div>
        </div>

        <div class="section-title mt-24">通知投递与阅读状态</div>
        <EmptyState
          v-if="detail.notifications.length === 0"
          title="未发送通知"
          description="发起召回时未选择通知参与主体，或无可通知账号。"
        />
        <el-table v-else :data="detail.notifications" size="small">
          <el-table-column prop="targetTypeText" label="对象类型" width="90" />
          <el-table-column label="接收方" min-width="150">
            <template #default="{ row }">
              <span v-if="row.targetUserName">{{ row.targetUserName }}</span>
              <span v-else class="mono">{{ row.targetContactMasked || '—' }}</span>
            </template>
          </el-table-column>
          <el-table-column prop="channelText" label="渠道" width="70" />
          <el-table-column prop="notifyStatusText" label="发送" width="85" />
          <el-table-column label="阅读状态" width="105">
            <template #default="{ row }">
              <el-tag :type="row.readAt ? 'success' : 'warning'" effect="plain" size="small" round>
                {{ row.readAt ? '已读' : '未读' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="通知时间" width="150">
            <template #default="{ row }">
              <span class="subtle">{{ row.notifiedAt ? formatDateTime(row.notifiedAt) : '—' }}</span>
            </template>
          </el-table-column>
        </el-table>

        <div class="drawer-actions">
          <el-button
            v-if="detail.status === RecallStatus.InProgress"
            type="danger"
            @click="askComplete(detail)"
          >
            完成召回
          </el-button>
          <el-button @click="router.push(`/batches/${detail.batchId}`)">查看批次详情</el-button>
        </div>
      </template>
    </el-drawer>

    <ConfirmDialog
      v-model="completeVisible"
      title="完成召回"
      :message="`确认将召回「${completeTarget?.recallNo || ''}」标记为已完成？完成后会写入召回完成存证，不可撤销。`"
      confirm-text="完成召回"
      :loading="completing"
      @confirm="confirmComplete"
    />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Refresh, Warning, WarningFilled } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import ConfirmDialog from '@/components/ConfirmDialog.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import { recallApi } from '@/api/recall'
import { statisticsApi } from '@/api/statistics'
import { resolveErrorMessage, showError } from '@/api/error'
import {
  RecallLevel,
  RecallStatus,
  type Recall,
  type RecallQuery,
} from '@/api/types'
import { recallLevelOptions, recallStatusOptions } from '@/constants/enums'
import { usePagedList } from '@/composables/usePagedList'
import { useNotificationStore } from '@/stores/notification'
import { formatDateTime } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const notifications = useNotificationStore()

const {
  query,
  items,
  total,
  pageIndex,
  pageSize,
  loading,
  error,
  load,
  search,
  reset,
  changePage,
  changeSize,
} = usePagedList<Recall, RecallQuery>(
  recallApi.list,
  {
    pageIndex: 1,
    pageSize: 10,
    keyword: '',
    status: undefined,
    level: undefined,
  },
  { immediate: false },
)

const activeCount = ref(0)

// 进行中召回数量取全局统计，不能只统计当前页
async function loadActiveCount(): Promise<void> {
  try {
    const dashboard = await statisticsApi.dashboard()
    activeCount.value = dashboard.activeRecallCount
  } catch {
    // 统计失败时不展示可能误导的当前页计数
    activeCount.value = 0
  }
}

// 手动刷新同时更新列表与顶部全局进行中数量
async function refresh(): Promise<void> {
  await Promise.all([load(), loadActiveCount()])
}

function rowClassName({ row }: { row: Recall }): string {
  return row.status === RecallStatus.InProgress ? 'row-active-recall' : ''
}

/* ============================== 发起召回 ============================== */

const createVisible = ref(false)
const creating = ref(false)
const createFormRef = ref<FormInstance>()
const createForm = reactive<{
  batchId?: number
  level?: RecallLevel
  reason: string
  notifyParticipants: boolean
}>({
  batchId: undefined,
  level: RecallLevel.General,
  reason: '',
  notifyParticipants: true,
})

const createRules: FormRules = {
  batchId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择召回批次'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  level: [{ required: true, message: '请选择召回级别', trigger: 'submit' }],
  reason: [
    { required: true, message: '请输入召回原因', trigger: 'submit' },
    { min: 5, max: 500, message: '召回原因长度需在 5~500 个字符之间', trigger: 'submit' },
  ],
}

function openCreate(): void {
  createForm.batchId = undefined
  createForm.level = RecallLevel.General
  createForm.reason = ''
  createForm.notifyParticipants = true
  createVisible.value = true
}

function resetCreateForm(): void {
  createFormRef.value?.clearValidate()
}

async function createRecall(): Promise<void> {
  if (!createFormRef.value) {
    return
  }
  const valid = await createFormRef.value.validate().catch(() => false)
  if (!valid || !createForm.batchId || !createForm.level) {
    return
  }

  creating.value = true
  try {
    await recallApi.create({
      batchId: createForm.batchId,
      reason: createForm.reason.trim(),
      level: createForm.level,
      notifyParticipants: createForm.notifyParticipants,
    })
    ElMessage.success('召回已发起并写入存证')
    createVisible.value = false
    await load()
    await loadActiveCount()
    void notifications.fetchMine(true)
  } catch (err) {
    showError(err, '召回发起失败')
  } finally {
    creating.value = false
  }
}

/* ============================== 详情 ============================== */

const detailVisible = ref(false)
const detailLoading = ref(false)
const detailError = ref('')
const detail = ref<Recall | null>(null)
const activeId = ref<number | null>(null)

const readCount = computed(() => detail.value?.notifications.filter((item) => item.readAt).length ?? 0)

async function openDetail(id: number): Promise<void> {
  activeId.value = id
  detailVisible.value = true
  await loadDetail()
}

async function loadDetail(): Promise<void> {
  if (!activeId.value) {
    return
  }
  detailLoading.value = true
  detailError.value = ''
  detail.value = null
  try {
    detail.value = await recallApi.get(activeId.value)
  } catch (err) {
    detailError.value = resolveErrorMessage(err, '召回单详情加载失败')
  } finally {
    detailLoading.value = false
  }
}

/* ============================== 完成召回 ============================== */

const completeVisible = ref(false)
const completing = ref(false)
const completeTarget = ref<Recall | null>(null)

function askComplete(recall: Recall): void {
  completeTarget.value = recall
  completeVisible.value = true
}

async function confirmComplete(): Promise<void> {
  if (!completeTarget.value) {
    return
  }
  completing.value = true
  try {
    await recallApi.complete(completeTarget.value.id)
    ElMessage.success('召回已完成并写入存证')
    completeVisible.value = false
    await load()
    await loadActiveCount()
    if (detailVisible.value) {
      await loadDetail()
    }
  } catch (err) {
    showError(err, '完成召回失败')
  } finally {
    completing.value = false
  }
}

onMounted(() => {
  const raw = route.query.status
  const status = typeof raw === 'string' ? Number(raw) : NaN
  if (status === RecallStatus.InProgress || status === RecallStatus.Completed) {
    query.status = status
  }
  void load()
  void loadActiveCount()
})
</script>

<style scoped>
.recall-cell {
  display: flex;
  flex-direction: column;
  gap: 1px;
  min-width: 0;
}

.detail-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  padding-bottom: 14px;
  border-bottom: 1px solid var(--fs-border);
}

.detail-no {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.detail-head h2 {
  margin-top: 2px;
  font-size: 20px;
  font-weight: 700;
  color: var(--fs-ink);
}

.detail-head p {
  margin-top: 3px;
  font-size: 12px;
}

.reason-box {
  margin-top: 14px;
  padding: 12px 14px;
  border-radius: 9px;
  background: var(--fs-danger-soft);
  border: 1px solid #f0d3cc;
}

.reason-box p {
  margin-top: 3px;
  color: #8a2c22;
  font-size: 13px;
  line-height: 1.75;
}

.mt-16 {
  margin-top: 16px;
}

.mt-24 {
  margin-top: 24px;
}

.drawer-actions {
  margin-top: 24px;
  padding-top: 16px;
  border-top: 1px solid var(--fs-border);
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

:deep(.el-table .row-active-recall) {
  --el-table-tr-bg-color: #fff7f5;
}

:deep(.el-table .row-active-recall:hover > td.el-table__cell) {
  background: #fff0ec !important;
}
</style>
