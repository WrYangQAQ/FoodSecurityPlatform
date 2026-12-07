<template>
  <div class="fs-page">
    <PageHeader
      title="主体审核"
      subtitle="审核农户、生产企业与检测机构提交的主体资质。审核通过后账号方可登录并开展业务。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无主体记录"
      empty-description="当前筛选条件下没有主体档案。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="主体名称 / 账号" clearable style="width: 220px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="主体类型">
            <el-select v-model="query.subjectType" placeholder="全部类型" clearable style="width: 150px">
              <el-option v-for="option in subjectTypeOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="审核状态">
            <el-select v-model="query.auditStatus" placeholder="全部状态" clearable style="width: 150px">
              <el-option v-for="option in auditStatusOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <div class="tag-row">
          <span class="subtle">审核通过后主体账号立即生效；修改资料会重新进入待审核。</span>
        </div>
      </template>

      <el-table :data="items" stripe row-key="id">
        <el-table-column label="主体名称" min-width="200">
          <template #default="{ row }">
            <div class="subject-cell">
              <strong>{{ row.name }}</strong>
              <span class="subtle mono">@{{ row.username }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="主体类型" width="110">
          <template #default="{ row }">
            <StatusTag kind="subjectType" :value="row.subjectType" :text="row.subjectTypeText" />
          </template>
        </el-table-column>
        <el-table-column label="审核状态" width="110">
          <template #default="{ row }">
            <StatusTag kind="subjectAudit" :value="row.auditStatus" :text="row.auditStatusText" />
          </template>
        </el-table-column>
        <el-table-column label="地址" min-width="200">
          <template #default="{ row }">
            <span>{{ row.address || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="联系方式" width="130">
          <template #default="{ row }">
            <span class="mono">{{ row.contactPhoneMasked || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="资质附件" width="100" align="center">
          <template #default="{ row }">{{ row.qualifications.length }} 个</template>
        </el-table-column>
        <el-table-column label="提交时间" width="160">
          <template #default="{ row }">
            <span class="subtle">{{ formatDateTime(row.createdAt) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="150" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="openDetail(row.id)">详情</el-button>
              <el-button link type="primary" size="small" @click="openAudit(row)">审核</el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <!-- 详情抽屉 -->
    <el-drawer v-model="detailVisible" title="主体详情" size="560px">
      <div v-if="detailLoading" class="drawer-loading"><el-skeleton :rows="7" animated /></div>
      <ErrorState v-else-if="detailError" :message="detailError" @retry="loadDetail" />
      <template v-else-if="detail">
        <div class="detail-head">
          <div>
            <h2>{{ detail.name }}</h2>
            <p class="mono">@{{ detail.username }}</p>
          </div>
          <div class="tag-row">
            <StatusTag kind="subjectType" :value="detail.subjectType" :text="detail.subjectTypeText" size="default" />
            <StatusTag kind="subjectAudit" :value="detail.auditStatus" :text="detail.auditStatusText" size="default" />
          </div>
        </div>

        <div class="kv-grid mt-16">
          <div class="kv-item">
            <div class="kv-item__label">营业执照 / 资质编号</div>
            <div class="kv-item__value mono">{{ detail.licenseNoMasked || '—' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">联系电话</div>
            <div class="kv-item__value mono">{{ detail.contactPhoneMasked || '—' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">主体地址</div>
            <div class="kv-item__value">{{ detail.address || '—' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">提交时间</div>
            <div class="kv-item__value">{{ formatDateTime(detail.createdAt) }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">审核人</div>
            <div class="kv-item__value">{{ detail.auditorName || '—' }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">审核时间</div>
            <div class="kv-item__value">{{ detail.auditedAt ? formatDateTime(detail.auditedAt) : '—' }}</div>
          </div>
        </div>

        <div v-if="detail.auditRemark" class="alert-strip mt-16" :class="detail.auditStatus === 2 ? 'alert-strip--danger' : ''">
          <el-icon class="alert-strip__icon"><ChatLineSquare /></el-icon>
          <div class="alert-strip__body">
            <div class="alert-strip__title">审核意见</div>
            {{ detail.auditRemark }}
          </div>
        </div>

        <div class="section-title mt-24">资质附件</div>
        <div v-if="detail.qualifications.length === 0" class="subtle">该主体尚未上传资质附件。</div>
        <ul v-else class="qualification-list">
          <li v-for="file in detail.qualifications" :key="file.id" class="qualification-item">
            <el-icon><Document /></el-icon>
            <div class="qualification-item__meta">
              <span>{{ file.originalFileName }}</span>
              <span class="subtle">
                {{ file.fileType.replace('.', '').toUpperCase() }} · {{ formatFileSize(file.fileSize) }} · 摘要
                {{ file.fileHashShort }}
              </span>
            </div>
            <el-button link type="primary" :loading="downloadingId === file.id" @click="downloadFile(file.id, file.originalFileName)">
              下载
            </el-button>
          </li>
        </ul>

        <div class="drawer-actions">
          <el-button type="primary" @click="openAudit(detail)">审核该主体</el-button>
        </div>
      </template>
    </el-drawer>

    <!-- 审核对话框 -->
    <el-dialog v-model="auditVisible" width="520px" align-center @closed="resetAuditForm">
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">主体资质审核</span>
          <InfoTip :title="auditForm.approved ? '审核通过说明' : '驳回说明'">
            {{
              auditForm.approved
                ? '审核通过后，该主体关联账号将立即可以登录并开展业务。'
                : '驳回后账号无法登录，主体可修改资料后再次提交审核。'
            }}
          </InfoTip>
        </div>
      </template>
      <div v-if="auditingSubject" class="audit-target">
        <div>
          <strong>{{ auditingSubject.name }}</strong>
          <span class="subtle">{{ auditingSubject.subjectTypeText }} · @{{ auditingSubject.username }}</span>
        </div>
        <StatusTag kind="subjectAudit" :value="auditingSubject.auditStatus" :text="auditingSubject.auditStatusText" />
      </div>

      <el-form ref="auditFormRef" :model="auditForm" :rules="auditRules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="审核结论" prop="approved">
          <el-radio-group v-model="auditForm.approved">
            <el-radio :value="true">审核通过</el-radio>
            <el-radio :value="false">审核驳回</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="审核意见" prop="remark">
          <el-input
            v-model="auditForm.remark"
            type="textarea"
            :rows="3"
            maxlength="255"
            show-word-limit
            :placeholder="auditForm.approved ? '可填写审核说明，如：材料齐全' : '请填写驳回原因，便于主体补充材料'"
          />
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="auditVisible = false">取消</el-button>
        <el-button :type="auditForm.approved ? 'primary' : 'danger'" :loading="auditSubmitting" @click="submitAudit">
          确认{{ auditForm.approved ? '通过' : '驳回' }}
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { ChatLineSquare, Document, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import { subjectApi } from '@/api/subject'
import { resolveErrorMessage, showError } from '@/api/error'
import {
  SubjectAuditStatus,
  type Subject,
  type SubjectAuditRequest,
  type SubjectQuery,
} from '@/api/types'
import { auditStatusOptions, subjectTypeOptions } from '@/constants/enums'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime, formatFileSize } from '@/utils/format'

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
} = usePagedList<Subject, SubjectQuery>(subjectApi.list, {
  pageIndex: 1,
  pageSize: 10,
  keyword: '',
  subjectType: undefined,
  auditStatus: SubjectAuditStatus.Pending,
})

/* ============================== 详情 ============================== */

const detailVisible = ref(false)
const detailLoading = ref(false)
const detailError = ref('')
const detail = ref<Subject | null>(null)
const activeId = ref<number | null>(null)
const downloadingId = ref<number | null>(null)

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
    detail.value = await subjectApi.get(activeId.value)
  } catch (err) {
    detailError.value = resolveErrorMessage(err, '主体详情加载失败')
  } finally {
    detailLoading.value = false
  }
}

async function downloadFile(id: number, fileName: string): Promise<void> {
  downloadingId.value = id
  try {
    await subjectApi.downloadQualification(id, fileName)
  } catch (err) {
    showError(err, '资质附件下载失败')
  } finally {
    downloadingId.value = null
  }
}

/* ============================== 审核 ============================== */

const auditVisible = ref(false)
const auditSubmitting = ref(false)
const auditingSubject = ref<Subject | null>(null)
const auditFormRef = ref<FormInstance>()
const auditForm = reactive<SubjectAuditRequest>({
  approved: true,
  remark: '',
  version: 0,
})

const auditRules: FormRules = {
  remark: [
    {
      validator: (_rule, value: string, callback) => {
        if (!auditForm.approved && !String(value ?? '').trim()) {
          callback(new Error('驳回时请填写审核意见'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
}

function openAudit(subject: Subject): void {
  auditingSubject.value = subject
  auditForm.approved = subject.auditStatus !== SubjectAuditStatus.Approved
  auditForm.remark = subject.auditRemark ?? ''
  auditForm.version = subject.version
  auditVisible.value = true
}

function resetAuditForm(): void {
  auditForm.approved = true
  auditForm.remark = ''
  auditForm.version = 0
  auditFormRef.value?.clearValidate()
}

async function submitAudit(): Promise<void> {
  if (!auditingSubject.value || !auditFormRef.value) {
    return
  }
  const valid = await auditFormRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }

  auditSubmitting.value = true
  try {
    await subjectApi.audit(auditingSubject.value.id, {
      approved: auditForm.approved,
      remark: (auditForm.remark ?? '').trim() || undefined,
      version: auditForm.version,
    })
    ElMessage.success(auditForm.approved ? '主体审核通过' : '主体审核已驳回')
    auditVisible.value = false
    await load()
    if (detailVisible.value) {
      await loadDetail()
    }
  } catch (err) {
    showError(err, '审核操作失败')
    // 资料版本冲突时刷新列表与详情，让监管人员基于最新资料重新审核
    await load()
    if (detailVisible.value) {
      await loadDetail()
    }
  } finally {
    auditSubmitting.value = false
  }
}
</script>

<style scoped>
.subject-cell {
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.subject-cell strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.drawer-loading {
  padding: 10px;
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

.detail-head h2 {
  font-size: 20px;
  color: var(--fs-ink);
  font-weight: 700;
}

.detail-head p {
  margin-top: 2px;
  font-size: 12px;
  color: var(--fs-muted);
}

.mt-16 {
  margin-top: 16px;
}

.mt-24 {
  margin-top: 24px;
}

.qualification-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.qualification-item {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 10px 12px;
  border: 1px solid var(--fs-border);
  border-radius: 9px;
  background: #fbfdfc;
  color: var(--fs-primary);
}

.qualification-item__meta {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.qualification-item__meta span:first-child {
  font-size: 12.5px;
  color: var(--fs-ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.qualification-item__meta .subtle {
  font-size: 11px;
}

.drawer-actions {
  margin-top: 24px;
  padding-top: 16px;
  border-top: 1px solid var(--fs-border);
}

.audit-target {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 12px 14px;
  border: 1px solid var(--fs-border);
  border-radius: 9px;
  background: #f8fbfa;
  margin-bottom: 16px;
}

.audit-target div {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.audit-target strong {
  font-size: 14px;
  color: var(--fs-ink);
}

.audit-target .subtle {
  font-size: 11.5px;
}
</style>
