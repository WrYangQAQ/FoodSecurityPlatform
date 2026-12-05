<template>
  <div class="fs-page">
    <PageHeader title="溯源码管理" subtitle="为批次批量生成一物一码的溯源码，打印二维码并贴附到商品包装，消费者扫码即可查询。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :disabled="!selectedBatchId" :loading="codesLoading" @click="loadCodes" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button
          v-if="can.generateTraceCodes && selectedBatchId"
          type="primary"
          @click="openGenerate"
        >
          <el-icon><Plus /></el-icon>
          批量生成
        </el-button>
      </template>
    </PageHeader>

    <section class="panel batch-picker">
      <div class="batch-picker__row">
        <div class="batch-picker__field">
          <span class="batch-picker__label">选择批次</span>
          <BatchSelect v-model="selectedBatchId" placeholder="搜索批次号或产品名称" @change="handleBatchChange" />
        </div>
        <div v-if="batchInfo" class="batch-picker__info">
          <span class="mono">{{ batchInfo.batch.batchNo }}</span>
          <span>{{ batchInfo.batch.productName }}</span>
          <span class="subtle">{{ batchInfo.batch.subjectName }}</span>
        </div>
      </div>
    </section>

    <section v-if="!selectedBatchId" class="panel mt-16">
      <EmptyState
        title="请选择批次"
        description="溯源码按批次生成。选择批次后可查看已生成代码或继续批量生成。"
      >
        <template #action>
          <el-button type="primary" @click="router.push('/batches')">前往批次列表</el-button>
        </template>
      </EmptyState>
    </section>

    <template v-else>
      <section class="panel mt-16">
        <div class="panel-header">
          <div>
            <div class="panel-title">溯源码列表</div>
            <div class="panel-subtitle">
              共 {{ codes.length }} 个 · 单次最多生成 500 个 · 使用前请确认二维码可正常打开溯源页面
            </div>
          </div>
          <div class="tag-row">
            <el-tag type="success" effect="plain" size="small">已激活 {{ activeCount }}</el-tag>
            <el-tag type="info" effect="plain" size="small" v-if="inactiveCount > 0">未激活 {{ inactiveCount }}</el-tag>
          </div>
        </div>

        <ErrorState v-if="codesError" :message="codesError" @retry="loadCodes" />

        <div v-else-if="codesLoading" class="loading-block">
          <el-skeleton :rows="6" animated />
        </div>

        <EmptyState
          v-else-if="codes.length === 0"
          title="尚未生成溯源码"
          description="生成后可下载二维码并印刷到商品包装上。"
        >
          <template #action>
            <el-button v-if="can.generateTraceCodes" type="primary" @click="openGenerate">批量生成溯源码</el-button>
            <span v-else class="subtle">只有批次归属主体或管理员可以生成溯源码</span>
          </template>
        </EmptyState>

        <div v-else class="table-wrap">
          <el-table :data="codes" stripe>
            <el-table-column label="溯源码" min-width="210">
              <template #default="{ row }">
                <span class="mono code-text">{{ row.code }}</span>
              </template>
            </el-table-column>
            <el-table-column label="状态" width="110">
              <template #default="{ row }">
                <StatusTag kind="traceCodeStatus" :value="row.status" :text="row.statusText" />
              </template>
            </el-table-column>
            <el-table-column label="创建时间" width="170">
              <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="280" fixed="right">
              <template #default="{ row }">
                <div class="table-actions">
                  <el-button link type="primary" size="small" @click="showQr(row)">二维码</el-button>
                  <el-button link type="primary" size="small" @click="copyLink(row)">复制链接</el-button>
                  <el-button link type="info" size="small" @click="openTrace(row)">打开溯源页</el-button>
                </div>
              </template>
            </el-table-column>
          </el-table>
        </div>
      </section>
    </template>

    <el-dialog v-model="generateVisible" width="440px" align-center>
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">批量生成溯源码</span>
          <InfoTip title="生成说明">
            生成记录会写入审计日志。溯源码一经生成即为“已激活”状态，可用于印刷与查询。
          </InfoTip>
        </div>
      </template>
      <el-form label-position="top">
        <el-form-item label="生成数量（1~500）">
          <el-input-number v-model="generateCount" :min="1" :max="500" controls-position="right" class="w-full" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="generateVisible = false">取消</el-button>
        <el-button type="primary" :loading="generating" @click="generate">生成</el-button>
      </template>
    </el-dialog>

    <QrCodeDialog
      v-model="qrVisible"
      :content="qrContent"
      :code="qrCode"
      subtitle="扫码打开公开溯源页面，可直接下载二维码图片用于印刷"
    />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { Plus, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import QrCodeDialog from '@/components/QrCodeDialog.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import StatusTag from '@/components/StatusTag.vue'
import { batchApi } from '@/api/batch'
import { traceApi } from '@/api/trace'
import { resolveErrorMessage, showError } from '@/api/error'
import { TraceCodeStatus, type BatchDetail, type TraceCode } from '@/api/types'
import { usePermission } from '@/composables/usePermission'
import { copyText, formatDateTime } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const { can } = usePermission()

const selectedBatchId = ref<number | undefined>(undefined)
const batchInfo = ref<BatchDetail | null>(null)
const codes = ref<TraceCode[]>([])
const codesLoading = ref(false)
const codesError = ref('')

const generateVisible = ref(false)
const generateCount = ref(1)
const generating = ref(false)

const qrVisible = ref(false)
const qrContent = ref('')
const qrCode = ref('')

const activeCount = computed(() => codes.value.filter((item) => item.status === TraceCodeStatus.Active).length)
const inactiveCount = computed(() => codes.value.filter((item) => item.status !== TraceCodeStatus.Active).length)

function readQuery(): void {
  const raw = route.query.batchId
  const value = typeof raw === 'string' ? Number(raw) : NaN
  selectedBatchId.value = Number.isFinite(value) && value > 0 ? value : undefined
}

async function loadBatchInfo(): Promise<void> {
  if (!selectedBatchId.value) {
    batchInfo.value = null
    return
  }
  try {
    batchInfo.value = await batchApi.get(selectedBatchId.value)
  } catch {
    batchInfo.value = null
  }
}

async function loadCodes(): Promise<void> {
  if (!selectedBatchId.value) {
    codes.value = []
    return
  }
  codesLoading.value = true
  codesError.value = ''
  try {
    codes.value = await traceApi.listCodes(selectedBatchId.value)
  } catch (err) {
    codes.value = []
    codesError.value = resolveErrorMessage(err, '溯源码加载失败')
  } finally {
    codesLoading.value = false
  }
}

async function handleBatchChange(): Promise<void> {
  codes.value = []
  if (selectedBatchId.value) {
    void router.replace({ path: '/trace-codes', query: { batchId: selectedBatchId.value } })
    await Promise.all([loadBatchInfo(), loadCodes()])
  } else {
    void router.replace({ path: '/trace-codes' })
    batchInfo.value = null
  }
}

function openGenerate(): void {
  generateCount.value = 1
  generateVisible.value = true
}

async function generate(): Promise<void> {
  if (!selectedBatchId.value) {
    return
  }
  generating.value = true
  try {
    const result = await traceApi.generateCodes(selectedBatchId.value, generateCount.value)
    ElMessage.success(`已生成 ${result.length} 个溯源码`)
    generateVisible.value = false
    codes.value = [...result, ...codes.value]
  } catch (err) {
    showError(err, '溯源码生成失败')
  } finally {
    generating.value = false
  }
}

function showQr(code: TraceCode): void {
  qrContent.value = code.qrContent
  qrCode.value = code.code
  qrVisible.value = true
}

async function copyLink(code: TraceCode): Promise<void> {
  // 复制前端可访问的公开溯源地址，便于在浏览器中直接打开
  const link = `${window.location.origin}/trace?code=${encodeURIComponent(code.code)}`
  const ok = await copyText(link)
  ElMessage[ok ? 'success' : 'error'](ok ? '溯源链接已复制' : '复制失败，请手动复制')
}

function openTrace(code: TraceCode): void {
  const href = router.resolve({ path: '/trace', query: { code: code.code } }).href
  window.open(href, '_blank', 'noopener')
}

watch(
  () => route.query.batchId,
  () => {
    readQuery()
    void loadBatchInfo()
    void loadCodes()
  },
)

onMounted(async () => {
  readQuery()
  await loadBatchInfo()
  await loadCodes()
})
</script>

<style scoped>
.batch-picker__row {
  display: flex;
  align-items: center;
  gap: 20px;
  padding: 16px 20px;
  flex-wrap: wrap;
}

.batch-picker__field {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 340px;
  flex: 1;
}

.batch-picker__label {
  font-size: 12.5px;
  color: var(--fs-muted);
  white-space: nowrap;
}

.batch-picker__info {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 12px;
  color: var(--fs-text);
}

.loading-block {
  padding: 20px;
}

.table-wrap {
  padding: 6px 8px 12px;
}

.code-text {
  font-size: 13px;
  letter-spacing: 0.3px;
  color: var(--fs-ink);
}

.mt-16 {
  margin-top: 16px;
}
</style>
