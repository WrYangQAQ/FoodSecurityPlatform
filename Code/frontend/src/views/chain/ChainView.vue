<template>
  <div class="fs-page">
    <PageHeader
      title="哈希链校验"
      subtitle="查看批次全部存证，重算快照摘要与块摘要、校验前后链接与业务快照一致性，可选重算附件文件摘要。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="reload" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <section class="panel batch-picker">
      <InfoTip class="batch-picker__tip" title="批次范围">
        仅可选择当前账号有权访问的批次；监管与管理员可查询全部批次。
      </InfoTip>
      <div class="batch-picker__body">
        <div class="batch-picker__field">
          <span class="batch-picker__label">选择批次</span>
          <BatchSelect v-model="selectedBatchId" placeholder="搜索批次号或产品名称" @change="handleBatchChange" />
        </div>
      </div>
    </section>

    <section v-if="batchInfo" class="batch-info panel mt-16">
      <div class="batch-info__main">
        <div class="mono batch-info__no">{{ batchInfo.batch.batchNo }}</div>
        <h2>{{ batchInfo.batch.productName }}</h2>
        <p class="subtle">
          {{ batchInfo.batch.subjectName }} · 生产日期 {{ formatDate(batchInfo.batch.productionDate) }} ·
          {{ formatQuantity(batchInfo.batch.quantity) }} {{ batchInfo.batch.unit }}
        </p>
      </div>
      <div class="batch-info__stats">
        <div>
          <span>环节记录</span>
          <strong>{{ batchInfo.batch.stageCount }}</strong>
        </div>
        <div>
          <span>存证数量</span>
          <strong>{{ batchInfo.batch.evidenceCount }}</strong>
        </div>
        <div>
          <span>溯源码</span>
          <strong>{{ batchInfo.batch.traceCodeCount }}</strong>
        </div>
      </div>
      <el-tag
        v-if="batchInfo.batch.recalling"
        type="danger"
        effect="dark"
        round
        class="batch-info__recall"
      >
        <el-icon><Warning /></el-icon>
        召回进行中
      </el-tag>
    </section>

    <section v-if="selectedBatchId" class="panel mt-16 chain-panel-wrap">
      <div class="panel-header">
        <div>
          <div class="panel-title">存证与校验</div>
          <div class="panel-subtitle">存证按链内序号升序展示，卡片左侧序号即链上顺序</div>
        </div>
      </div>
      <div class="panel-body">
        <ChainPanel :key="reloadKey" :batch-id="selectedBatchId" />
      </div>
    </section>

    <section v-else class="panel mt-16">
      <EmptyState
        title="请选择需要校验的批次"
        description="选择批次后可查看链上存证并进行完整性与业务快照校验。"
      >
        <template #action>
          <el-button type="primary" @click="router.push('/batches')">前往批次列表</el-button>
        </template>
      </EmptyState>
    </section>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Refresh, Warning } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import ChainPanel from '@/components/ChainPanel.vue'
import EmptyState from '@/components/EmptyState.vue'
import { batchApi } from '@/api/batch'
import { resolveErrorMessage } from '@/api/error'
import type { Batch, BatchDetail } from '@/api/types'
import { formatDate, formatQuantity } from '@/utils/format'

const route = useRoute()
const router = useRouter()

const selectedBatchId = ref<number | undefined>(undefined)
const batchInfo = ref<BatchDetail | null>(null)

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
  } catch (error) {
    batchInfo.value = null
    console.warn(resolveErrorMessage(error, '批次信息加载失败'))
  }
}

function handleBatchChange(batch: Batch | undefined): void {
  batchInfo.value = null
  if (batch) {
    void router.replace({ path: '/chain', query: { batchId: batch.id } })
  } else {
    void router.replace({ path: '/chain' })
  }
}

function reload(): void {
  void loadBatchInfo()
  // 通过 key 触发 ChainPanel 重建
  reloadKey.value += 1
}

const reloadKey = ref(0)

watch(
  () => route.query.batchId,
  () => {
    readQuery()
    void loadBatchInfo()
  },
)

watch(selectedBatchId, () => {
  void loadBatchInfo()
})

onMounted(() => {
  readQuery()
  void loadBatchInfo()
})
</script>

<style scoped>
.batch-picker {
  position: relative;
}

.batch-picker__tip {
  position: absolute;
  top: 14px;
  right: 16px;
  z-index: 1;
}

.batch-picker__body {
  display: flex;
  align-items: center;
  gap: 20px;
  padding: 16px 64px 16px 20px;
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

.batch-picker__hint {
  display: flex;
  align-items: center;
  gap: 5px;
  font-size: 11.5px;
}

.batch-info {
  display: flex;
  align-items: center;
  gap: 24px;
  padding: 18px 22px;
  flex-wrap: wrap;
}

.batch-info__main {
  flex: 1;
  min-width: 240px;
}

.batch-info__no {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.batch-info__main h2 {
  margin-top: 2px;
  font-size: 19px;
  font-weight: 700;
  color: var(--fs-ink);
}

.batch-info__main p {
  margin-top: 3px;
  font-size: 12px;
}

.batch-info__stats {
  display: flex;
  gap: 26px;
}

.batch-info__stats div {
  display: flex;
  flex-direction: column;
  gap: 1px;
  text-align: center;
}

.batch-info__stats span {
  font-size: 11px;
  color: var(--fs-muted);
}

.batch-info__stats strong {
  font-size: 18px;
  color: var(--fs-ink);
  font-family: var(--fs-mono);
}

.batch-info__recall {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.chain-panel-wrap .panel-body {
  padding: 16px 18px 20px;
}

.mt-16 {
  margin-top: 16px;
}
</style>
