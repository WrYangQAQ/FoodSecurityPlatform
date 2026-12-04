<template>
  <div class="chain-panel">
    <div class="chain-toolbar">
      <div class="chain-stats">
        <div class="chain-stat">
          <span>存证条数</span>
          <strong>{{ summary.recordCount }}</strong>
        </div>
        <div class="chain-stat">
          <span>链尾摘要（短码）</span>
          <strong class="mono">{{ shortHash(summary.tailHash, 16) }}</strong>
        </div>
        <div class="chain-stat">
          <span>最新存证编号</span>
          <strong class="mono">{{ summary.lastEvidenceNo || '—' }}</strong>
        </div>
        <div class="chain-stat">
          <span>最近写入</span>
          <strong>{{ summary.lastRecordedAt ? formatDateTime(summary.lastRecordedAt) : '—' }}</strong>
        </div>
      </div>

      <div class="chain-actions">
        <el-checkbox v-model="verifyFiles" :disabled="verifying">
          同时校验附件文件内容
        </el-checkbox>
        <el-button type="primary" :loading="verifying" @click="runVerify">
          <el-icon><Stamp /></el-icon>
          校验哈希链
        </el-button>
        <el-button :loading="loading" @click="loadRecords">
          <el-icon><Refresh /></el-icon>
          刷新
        </el-button>
      </div>
    </div>

    <ErrorState v-if="loadError" :message="loadError" @retry="loadRecords" />

    <div v-else-if="loading" class="chain-loading">
      <el-skeleton :rows="8" animated />
    </div>

    <EmptyState
      v-else-if="records.length === 0"
      title="暂无存证记录"
      description="该批次尚未产生存证。登记批次、采集环节、上传报告或发起召回后会自动写入哈希链。"
    />

    <div v-else class="chain-list">
      <div v-for="(record, index) in records" :key="record.id" class="chain-record">
        <div class="chain-record__rail">
          <span class="chain-record__seq">{{ record.seqNo }}</span>
          <i v-if="index < records.length - 1" class="chain-record__line" />
        </div>
        <div class="chain-record__card">
          <div class="chain-record__head">
            <StatusTag kind="chainBizType" :value="record.bizType" :text="record.bizTypeText" />
            <span class="mono chain-record__evidence">{{ record.evidenceNo }}</span>
            <span class="chain-record__time">{{ formatDateTime(record.createdAt) }}</span>
          </div>

          <div class="hash-rows">
            <div class="hash-row">
              <span class="hash-row__label">快照摘要</span>
              <span class="hash-chip">{{ shortHash(record.payloadHash, 24) }}</span>
            </div>
            <div class="hash-row">
              <span class="hash-row__label">前块摘要</span>
              <span class="hash-chip">{{ record.seqNo === 1 ? '创世块（全零）' : shortHash(record.prevHash, 24) }}</span>
            </div>
            <div class="hash-row">
              <span class="hash-row__label">块摘要</span>
              <span class="hash-chip">{{ shortHash(record.blockHash, 24) }}</span>
            </div>
          </div>

          <div class="chain-record__foot">
            <span>写入人：{{ record.createdByName }}</span>
            <span class="subtle">哈希值已截断展示，完整摘要仅用于后端校验</span>
          </div>
        </div>
      </div>
    </div>

    <ErrorState v-if="verifyError" :message="verifyError" @retry="runVerify" class="mt-16" />

    <section v-if="report" class="verify-report mt-16">
      <div class="verify-report__head">
        <div class="section-title" style="margin-bottom: 0">校验报告</div>
        <span class="subtle">校验时间 {{ formatDateTime(report.checkedAt) }}</span>
      </div>

      <div class="report-metrics">
        <div class="report-metric" :class="report.chainValid ? 'is-ok' : 'is-bad'">
          <span>链完整性 chainValid</span>
          <strong>{{ report.chainValid ? '通过' : '失败' }}</strong>
        </div>
        <div class="report-metric" :class="report.businessValid ? 'is-ok' : 'is-bad'">
          <span>业务快照 businessValid</span>
          <strong>{{ report.businessValid ? '一致' : '不一致' }}</strong>
        </div>
        <div class="report-metric">
          <span>文件校验 filesChecked</span>
          <strong>{{ report.filesChecked ? '已校验' : '未校验' }}</strong>
        </div>
        <div class="report-metric">
          <span>存证条数 recordCount</span>
          <strong>{{ report.recordCount }}</strong>
        </div>
        <div class="report-metric report-metric--wide">
          <span>链尾摘要 tailHash（短码）</span>
          <strong class="mono">{{ shortHash(report.tailHash, 24) }}</strong>
        </div>
      </div>

      <div v-if="report.messages.length" class="report-messages">
        <div
          v-for="message in report.messages"
          :key="message"
          class="alert-strip"
          :class="report.chainValid && report.businessValid ? 'alert-strip--success' : 'alert-strip--danger'"
        >
          <el-icon class="alert-strip__icon"><InfoFilled /></el-icon>
          <div class="alert-strip__body">{{ message }}</div>
        </div>
      </div>

      <el-table :data="report.records" size="small" border stripe class="mt-12">
        <el-table-column prop="seqNo" label="序号" width="60" align="center" />
        <el-table-column prop="bizTypeText" label="业务类型" width="110" />
        <el-table-column prop="evidenceNo" label="存证编号" min-width="165">
          <template #default="{ row }">
            <span class="mono" style="font-size: 12px">{{ row.evidenceNo }}</span>
          </template>
        </el-table-column>
        <el-table-column label="快照摘要" width="82" align="center">
          <template #default="{ row }">
            <el-icon :class="row.payloadHashValid ? 'check-ok' : 'check-bad'">
              <component :is="row.payloadHashValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
            </el-icon>
          </template>
        </el-table-column>
        <el-table-column label="块摘要" width="74" align="center">
          <template #default="{ row }">
            <el-icon :class="row.blockHashValid ? 'check-ok' : 'check-bad'">
              <component :is="row.blockHashValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
            </el-icon>
          </template>
        </el-table-column>
        <el-table-column label="链接" width="68" align="center">
          <template #default="{ row }">
            <el-icon :class="row.linkValid ? 'check-ok' : 'check-bad'">
              <component :is="row.linkValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
            </el-icon>
          </template>
        </el-table-column>
        <el-table-column label="业务数据" width="82" align="center">
          <template #default="{ row }">
            <el-icon :class="row.businessValid ? 'check-ok' : 'check-bad'">
              <component :is="row.businessValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
            </el-icon>
          </template>
        </el-table-column>
        <el-table-column prop="message" label="说明" min-width="150">
          <template #default="{ row }">
            <span :class="row.message ? 'text-danger' : 'subtle'">{{ row.message || '通过' }}</span>
          </template>
        </el-table-column>
      </el-table>
    </section>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { InfoFilled, Refresh, Stamp } from '@element-plus/icons-vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import { chainApi } from '@/api/chain'
import { resolveErrorMessage, showError } from '@/api/error'
import type { ChainRecord, ChainSummary, ChainVerifyReport } from '@/api/types'
import { formatDateTime, shortHash } from '@/utils/format'

const props = defineProps<{ batchId: number }>()

const records = ref<ChainRecord[]>([])
const loading = ref(false)
const loadError = ref('')
const verifying = ref(false)
const verifyFiles = ref(false)
const verifyError = ref('')
const report = ref<ChainVerifyReport | null>(null)

const summary = computed<ChainSummary>(() => {
  const list = records.value
  if (list.length === 0) {
    return { batchId: props.batchId, recordCount: 0, headHash: null, tailHash: null, lastEvidenceNo: null, lastRecordedAt: null }
  }
  const first = list[0]
  const last = list[list.length - 1]
  return {
    batchId: props.batchId,
    recordCount: list.length,
    headHash: first?.blockHash ?? null,
    tailHash: last?.blockHash ?? null,
    lastEvidenceNo: last?.evidenceNo ?? null,
    lastRecordedAt: last?.createdAt ?? null,
  }
})

async function loadRecords(): Promise<void> {
  if (!props.batchId) {
    return
  }
  loading.value = true
  loadError.value = ''
  try {
    records.value = await chainApi.listByBatch(props.batchId)
    report.value = null
    verifyError.value = ''
  } catch (error) {
    records.value = []
    loadError.value = resolveErrorMessage(error, '存证记录加载失败')
  } finally {
    loading.value = false
  }
}

async function runVerify(): Promise<void> {
  if (!props.batchId) {
    return
  }
  verifying.value = true
  verifyError.value = ''
  report.value = null
  try {
    report.value = await chainApi.verify(props.batchId, verifyFiles.value)
    ElMessage[report.value.chainValid ? 'success' : 'error'](
      report.value.chainValid ? '哈希链校验通过' : '哈希链校验未通过，请查看校验报告',
    )
  } catch (error) {
    verifyError.value = resolveErrorMessage(error, '哈希链校验失败')
    showError(error, verifyError.value)
  } finally {
    verifying.value = false
  }
}

watch(
  () => props.batchId,
  () => {
    records.value = []
    report.value = null
    void loadRecords()
  },
  { immediate: true },
)
</script>

<style scoped>
.chain-toolbar {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  padding: 16px 18px;
  border: 1px solid var(--fs-border);
  border-radius: var(--fs-radius);
  background: #fbfdfc;
}

.chain-stats {
  display: flex;
  gap: 26px;
  flex-wrap: wrap;
}

.chain-stat {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.chain-stat span {
  font-size: 11px;
  color: var(--fs-muted);
}

.chain-stat strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.chain-actions {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}

.chain-loading {
  padding: 22px 4px;
}

.chain-list {
  margin-top: 18px;
}

.chain-record {
  display: flex;
  gap: 14px;
}

.chain-record__rail {
  flex: 0 0 auto;
  width: 30px;
  display: flex;
  flex-direction: column;
  align-items: center;
}

.chain-record__seq {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  font-family: var(--fs-mono);
  font-size: 11.5px;
  font-weight: 700;
  color: var(--fs-primary-dark);
  background: var(--fs-primary-050);
  border: 1px solid #cfe7e3;
  z-index: 1;
}

.chain-record__line {
  flex: 1;
  width: 1px;
  min-height: 26px;
  background: repeating-linear-gradient(180deg, #c9ded9 0 4px, transparent 4px 8px);
}

.chain-record__card {
  flex: 1;
  min-width: 0;
  margin-bottom: 14px;
  padding: 14px 16px;
  border: 1px solid var(--fs-border);
  border-radius: 11px;
  background: #fff;
  box-shadow: 0 1px 2px rgba(16, 42, 39, 0.03);
}

.chain-record__head {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}

.chain-record__evidence {
  font-size: 11.5px;
  color: var(--fs-text);
  background: #f4f9f8;
  border-radius: 5px;
  padding: 1px 7px;
}

.chain-record__time {
  margin-left: auto;
  font-size: 11px;
  color: var(--fs-subtle);
}

.hash-rows {
  margin-top: 10px;
  display: flex;
  flex-direction: column;
  gap: 5px;
}

.hash-row {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.hash-row__label {
  flex: 0 0 64px;
  font-size: 11px;
  color: var(--fs-muted);
}

.chain-record__foot {
  margin-top: 10px;
  padding-top: 8px;
  border-top: 1px dashed var(--fs-border);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.verify-report {
  border: 1px solid var(--fs-border);
  border-radius: var(--fs-radius);
  background: #fbfdfc;
  padding: 18px;
}

.verify-report__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.report-metrics {
  margin-top: 14px;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
  gap: 10px;
}

.report-metric {
  display: flex;
  flex-direction: column;
  gap: 3px;
  padding: 11px 13px;
  border-radius: 9px;
  border: 1px solid var(--fs-border);
  background: #fff;
}

.report-metric span {
  font-size: 10.5px;
  color: var(--fs-muted);
}

.report-metric strong {
  font-size: 14px;
  color: var(--fs-ink);
}

.report-metric.is-ok strong {
  color: var(--fs-success);
}

.report-metric.is-bad strong {
  color: var(--fs-danger);
}

.report-metric--wide {
  grid-column: span 2;
}

.report-messages {
  margin-top: 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.check-ok {
  color: var(--fs-success);
  font-size: 16px;
}

.check-bad {
  color: var(--fs-danger);
  font-size: 16px;
}

.mt-12 {
  margin-top: 12px;
}

.mt-16 {
  margin-top: 16px;
}

@media (max-width: 640px) {
  .report-metric--wide {
    grid-column: span 1;
  }

  .chain-record__time {
    margin-left: 0;
  }
}
</style>
