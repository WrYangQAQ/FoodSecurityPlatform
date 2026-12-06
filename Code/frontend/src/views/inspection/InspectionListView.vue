<template>
  <div class="fs-page">
    <PageHeader
      :title="pageTitle"
      subtitle="检测机构上传报告并写入存证；监管人员核验通过后，报告摘要才会在公开溯源页展示。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button v-if="can.uploadInspection" type="primary" @click="router.push('/inspections/new')">
          <el-icon><Plus /></el-icon>
          上传检测报告
        </el-button>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无检测报告"
      empty-description="当前筛选条件下没有检测报告记录。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="报告编号 / 名称" clearable style="width: 200px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="批次">
            <div style="width: 230px">
              <BatchSelect v-model="query.batchId" placeholder="全部批次" />
            </div>
          </el-form-item>
          <el-form-item label="核验状态">
            <el-select v-model="query.verifyStatus" placeholder="全部状态" clearable style="width: 140px">
              <el-option v-for="option in reportVerifyOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <span class="subtle">
          {{ auth.isStaff ? '监管与管理员可查看全部报告并进行核验' : `当前仅展示本机构（${auth.subject?.name || '检测机构'}）出具的报告` }}
        </span>
      </template>

      <el-table :data="items" stripe row-key="id">
        <el-table-column label="报告" min-width="220">
          <template #default="{ row }">
            <div class="report-cell">
              <strong>{{ row.reportName }}</strong>
              <span class="mono subtle">{{ row.reportNo }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="批次 / 产品" min-width="190">
          <template #default="{ row }">
            <div class="report-cell">
              <span class="mono" style="font-size: 12px">{{ row.batchNo }}</span>
              <span class="subtle">{{ row.productName }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="agencyName" label="检测机构" min-width="150" />
        <el-table-column label="检测时间" width="160">
          <template #default="{ row }">{{ formatDateTime(row.inspectedAt) }}</template>
        </el-table-column>
        <el-table-column label="结论" width="95">
          <template #default="{ row }">
            <StatusTag kind="conclusion" :value="row.conclusion" :text="row.conclusionText" />
          </template>
        </el-table-column>
        <el-table-column label="核验状态" width="110">
          <template #default="{ row }">
            <StatusTag kind="reportVerify" :value="row.verifyStatus" :text="row.verifyStatusText" />
          </template>
        </el-table-column>
        <el-table-column label="上传时间" width="160">
          <template #default="{ row }">
            <span class="subtle">{{ formatDateTime(row.uploadedAt) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="openDetail(row.id)">详情</el-button>
              <el-button link type="primary" size="small" @click="downloadReport(row)">下载</el-button>
              <el-button
                v-if="can.verifyInspection && row.verifyStatus === 0"
                link
                type="success"
                size="small"
                @click="openVerify(row)"
              >
                核验
              </el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <!-- 详情 -->
    <el-drawer v-model="detailVisible" title="检测报告详情" size="640px">
      <div v-if="detailLoading" style="padding: 8px"><el-skeleton :rows="7" animated /></div>
      <ErrorState v-else-if="detailError" :message="detailError" @retry="loadDetail" />
      <template v-else-if="detail">
        <div class="detail-head">
          <div>
            <div class="mono detail-no">{{ detail.reportNo }}</div>
            <h2>{{ detail.reportName }}</h2>
            <p class="subtle">{{ detail.agencyName }} · {{ formatDateTime(detail.inspectedAt) }}</p>
          </div>
          <div class="tag-row">
            <StatusTag kind="conclusion" :value="detail.conclusion" :text="detail.conclusionText" size="default" />
            <StatusTag kind="reportVerify" :value="detail.verifyStatus" :text="detail.verifyStatusText" size="default" />
          </div>
        </div>

        <div class="kv-grid mt-16">
          <div class="kv-item">
            <div class="kv-item__label">批次</div>
            <div class="kv-item__value">
              <el-button link type="primary" class="mono" @click="router.push(`/batches/${detail.batchId}`)">
                {{ detail.batchNo }}
              </el-button>
            </div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">产品</div>
            <div class="kv-item__value">{{ detail.productName }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">上传人</div>
            <div class="kv-item__value">{{ detail.uploadedByName }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">上传时间</div>
            <div class="kv-item__value">{{ formatDateTime(detail.uploadedAt) }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">核验人</div>
            <div class="kv-item__value">{{ detail.verifiedByName || '—' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">核验时间</div>
            <div class="kv-item__value">{{ detail.verifiedAt ? formatDateTime(detail.verifiedAt) : '—' }}</div>
          </div>
        </div>

        <div v-if="detail.verifyRemark" class="alert-strip mt-12" :class="detail.verifyStatus === 2 ? 'alert-strip--danger' : 'alert-strip--success'">
          <el-icon class="alert-strip__icon"><ChatLineSquare /></el-icon>
          <div class="alert-strip__body">
            <div class="alert-strip__title">核验意见</div>
            {{ detail.verifyRemark }}
          </div>
        </div>

        <div class="section-title mt-24">检测项目</div>
        <PayloadRenderer v-if="parsedItems" :payload="parsedItems" />
        <pre v-else-if="detail.itemsJson" class="raw-json">{{ detail.itemsJson }}</pre>
        <p v-else class="subtle">未填写检测项目明细。</p>

        <div class="section-title mt-24">报告文件</div>
        <div class="file-row">
          <el-icon><Document /></el-icon>
          <div class="file-row__meta">
            <span>{{ detail.originalFileName }}</span>
            <span class="subtle">
              {{ detail.fileType.replace('.', '').toUpperCase() }} · {{ formatFileSize(detail.fileSize) }} · 摘要
              {{ detail.fileHashShort }}
            </span>
          </div>
          <el-button link type="primary" @click="downloadReport(detail)">下载报告</el-button>
        </div>

        <div v-if="detail.evidenceNo" class="evidence-line">
          <span>存证编号</span>
          <span class="hash-chip">{{ detail.evidenceNo }}</span>
        </div>

        <div class="drawer-actions">
          <el-button
            v-if="can.verifyInspection && detail.verifyStatus === 0"
            type="primary"
            @click="openVerify(detail)"
          >
            核验该报告
          </el-button>
          <el-button v-if="can.uploadInspection" @click="router.push('/inspections/new')">上传新报告</el-button>
        </div>
      </template>
    </el-drawer>

    <!-- 核验 -->
    <el-dialog v-model="verifyVisible" width="520px" align-center>
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">检测报告核验</span>
          <InfoTip title="核验说明">
            核验操作会写入召回同级的业务存证，且每份报告仅允许核验一次，请确认结论。
          </InfoTip>
        </div>
      </template>
      <div v-if="verifyTarget" class="verify-target">
        <strong>{{ verifyTarget.reportName }}</strong>
        <span class="subtle mono">{{ verifyTarget.reportNo }}</span>
      </div>
      <el-form label-position="top">
        <el-form-item label="核验结论">
          <el-radio-group v-model="verifyApproved">
            <el-radio :value="true">核验通过</el-radio>
            <el-radio :value="false">驳回报告</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="核验意见">
          <el-input
            v-model="verifyRemark"
            type="textarea"
            :rows="3"
            maxlength="255"
            show-word-limit
            placeholder="可填写核验说明或驳回原因"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="verifyVisible = false">取消</el-button>
        <el-button :type="verifyApproved ? 'primary' : 'danger'" :loading="verifying" @click="submitVerify">
          确认{{ verifyApproved ? '通过' : '驳回' }}
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { ChatLineSquare, Document, Plus, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import PayloadRenderer from '@/components/PayloadRenderer.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import { inspectionApi } from '@/api/inspection'
import { resolveErrorMessage, showError } from '@/api/error'
import type {
  InspectionQuery,
  InspectionReport,
} from '@/api/types'
import { reportVerifyOptions } from '@/constants/enums'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime, formatFileSize } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()

const pageTitle = computed(() => (auth.hasRole('INSPECTOR') ? '检测报告' : '检测报告核验'))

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
} = usePagedList<InspectionReport, InspectionQuery>(
  inspectionApi.list,
  {
    pageIndex: 1,
    pageSize: 10,
    keyword: '',
    batchId: undefined,
    verifyStatus: undefined,
  },
  { immediate: false },
)

const parsedItems = computed(() => {
  if (!detail.value?.itemsJson) {
    return null
  }
  try {
    const parsed = JSON.parse(detail.value.itemsJson)
    return parsed && typeof parsed === 'object' ? parsed : null
  } catch {
    return null
  }
})

/* ============================== 详情 ============================== */

const detailVisible = ref(false)
const detailLoading = ref(false)
const detailError = ref('')
const detail = ref<InspectionReport | null>(null)
const activeId = ref<number | null>(null)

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
    detail.value = await inspectionApi.get(activeId.value)
  } catch (err) {
    detailError.value = resolveErrorMessage(err, '检测报告加载失败')
  } finally {
    detailLoading.value = false
  }
}

async function downloadReport(report: InspectionReport): Promise<void> {
  try {
    await inspectionApi.download(report.id, report.originalFileName)
  } catch (err) {
    showError(err, '报告下载失败')
  }
}

/* ============================== 核验 ============================== */

const verifyVisible = ref(false)
const verifying = ref(false)
const verifyApproved = ref(true)
const verifyRemark = ref('')
const verifyTarget = ref<InspectionReport | null>(null)

function openVerify(report: InspectionReport): void {
  verifyTarget.value = report
  verifyApproved.value = true
  verifyRemark.value = ''
  verifyVisible.value = true
}

async function submitVerify(): Promise<void> {
  if (!verifyTarget.value) {
    return
  }
  verifying.value = true
  try {
    await inspectionApi.verify(verifyTarget.value.id, {
      approved: verifyApproved.value,
      remark: verifyRemark.value.trim() || undefined,
    })
    ElMessage.success(verifyApproved.value ? '报告核验通过' : '报告已驳回')
    verifyVisible.value = false
    await load()
    if (detailVisible.value) {
      await loadDetail()
    }
  } catch (err) {
    showError(err, '报告核验失败')
  } finally {
    verifying.value = false
  }
}

onMounted(() => {
  const raw = route.query.batchId
  const batchId = typeof raw === 'string' ? Number(raw) : NaN
  if (Number.isFinite(batchId) && batchId > 0) {
    query.batchId = batchId
  }
  void load()
})
</script>

<style scoped>
.report-cell {
  display: flex;
  flex-direction: column;
  gap: 1px;
  min-width: 0;
}

.report-cell strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.report-cell .mono {
  font-size: 11.5px;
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

.mt-12 {
  margin-top: 12px;
}

.mt-16 {
  margin-top: 16px;
}

.mt-24 {
  margin-top: 24px;
}

.raw-json {
  margin: 0;
  padding: 12px 14px;
  border-radius: 9px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
  font-family: var(--fs-mono);
  font-size: 11.5px;
  line-height: 1.7;
  color: var(--fs-text);
  white-space: pre-wrap;
  word-break: break-all;
}

.file-row {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px 14px;
  border: 1px solid var(--fs-border);
  border-radius: 9px;
  background: #fbfdfc;
  color: var(--fs-primary);
}

.file-row__meta {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.file-row__meta span:first-child {
  font-size: 12.5px;
  color: var(--fs-ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.file-row__meta .subtle {
  font-size: 11px;
}

.evidence-line {
  margin-top: 16px;
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.drawer-actions {
  margin-top: 24px;
  padding-top: 16px;
  border-top: 1px solid var(--fs-border);
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.verify-target {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 12px 14px;
  border-radius: 9px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
  margin-bottom: 16px;
}

.verify-target strong {
  font-size: 14px;
  color: var(--fs-ink);
}

.verify-target .subtle {
  font-size: 11.5px;
}
</style>
