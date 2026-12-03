<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="环节记录详情" subtitle="查看环节业务字段、附件与对应的哈希链存证信息。">
      <template #actions>
        <el-button @click="goBack">
          <el-icon><ArrowLeft /></el-icon>
          返回批次
        </el-button>
        <el-tooltip content="刷新" placement="top">
          <el-button v-if="record" :loading="loading" @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <ErrorState v-if="error" :message="error" :retryable="!notFound" @retry="load">
      <template #action>
        <el-button @click="router.push('/batches')">返回批次列表</el-button>
      </template>
    </ErrorState>

    <div v-else-if="loading && !record" class="panel" style="padding: 24px">
      <el-skeleton :rows="7" animated />
    </div>

    <template v-else-if="record">
      <section class="panel">
        <div class="stage-head">
          <div>
            <div class="tag-row">
              <StatusTag kind="stageType" :value="record.stageType" :text="record.stageTypeText" size="default" />
              <StatusTag kind="stageStatus" :value="record.status" :text="record.statusText" size="default" />
              <el-tag v-if="record.correctsRecordId" type="warning" effect="plain" size="small" round>
                更正记录
              </el-tag>
            </div>
            <h2>{{ record.stageTypeText }}环节</h2>
            <p class="subtle">
              发生时间 {{ formatDateTime(record.recordTime) }} · 录入主体 {{ record.operatorSubjectName }}
            </p>
          </div>
          <div class="stage-head__actions">
            <el-button
              v-if="record.status === 0 && isOwner"
              @click="router.push({ path: '/stages/edit', query: { batchId: record.batchId, recordId: record.id } })"
            >
              编辑草稿
            </el-button>
            <el-button
              v-if="record.status === 0 && isOwner"
              type="primary"
              :loading="submitting"
              @click="submitDraft"
            >
              提交存证
            </el-button>
            <el-button
              v-if="record.status === 1 && canWrite && allowedCorrection"
              type="warning"
              plain
              @click="startCorrection"
            >
              新增更正记录
            </el-button>
          </div>
        </div>

        <div class="panel-body">
          <div class="kv-grid">
            <div class="kv-item">
              <div class="kv-item__label">所属批次</div>
              <div class="kv-item__value">
                <el-button link type="primary" class="mono" @click="router.push(`/batches/${record.batchId}`)">
                  {{ batchNo || `批次 #${record.batchId}` }}
                </el-button>
              </div>
            </div>
            <div class="kv-item">
              <div class="kv-item__label">录入人</div>
              <div class="kv-item__value">{{ record.operatorName }}</div>
            </div>
            <div class="kv-item">
              <div class="kv-item__label">创建时间</div>
              <div class="kv-item__value">{{ formatDateTime(record.createdAt) }}</div>
            </div>
            <div class="kv-item">
              <div class="kv-item__label">更正的原记录</div>
              <div class="kv-item__value">
                <el-button
                  v-if="record.correctsRecordId"
                  link
                  type="primary"
                  @click="router.push(`/stages/${record.correctsRecordId}`)"
                >
                  #{{ record.correctsRecordId }}
                </el-button>
                <span v-else>—</span>
              </div>
            </div>
          </div>

          <div v-if="record.remark" class="remark-box">
            <span class="subtle">备注</span>
            <p>{{ record.remark }}</p>
          </div>

          <div class="section-title mt-24">业务字段</div>
          <PayloadRenderer :payload="record.payload" />

          <div class="section-title mt-24">附件</div>
          <el-table v-if="record.attachments.length" :data="record.attachments" size="small">
            <el-table-column prop="originalFileName" label="文件名" min-width="200" />
            <el-table-column label="类型" width="80">
              <template #default="{ row }">{{ row.fileType.replace('.', '').toUpperCase() }}</template>
            </el-table-column>
            <el-table-column label="大小" width="90">
              <template #default="{ row }">{{ formatFileSize(row.fileSize) }}</template>
            </el-table-column>
            <el-table-column label="摘要" width="150">
              <template #default="{ row }">
                <span class="mono" style="font-size: 11.5px">{{ row.fileHashShort }}</span>
              </template>
            </el-table-column>
            <el-table-column label="上传时间" width="160">
              <template #default="{ row }">{{ formatDateTime(row.uploadedAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="80" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" size="small" @click="download(row.id, row.originalFileName)">
                  下载
                </el-button>
              </template>
            </el-table-column>
          </el-table>
          <p v-else class="subtle">该环节未上传附件。</p>

          <template v-if="record.evidence">
            <div class="section-title mt-24">存证信息</div>
            <div class="evidence-card">
              <div class="evidence-card__row">
                <span>存证编号</span>
                <strong class="mono">{{ record.evidence.evidenceNo }}</strong>
              </div>
              <div class="evidence-card__row">
                <span>链内序号</span>
                <strong class="mono">#{{ record.evidence.seqNo }}</strong>
              </div>
              <div class="evidence-card__row">
                <span>块摘要（短码）</span>
                <strong class="mono">{{ record.evidence.blockHash.slice(0, 24) }}…</strong>
              </div>
              <div class="evidence-card__row">
                <span>写入时间</span>
                <strong>{{ formatDateTime(record.evidence.createdAt) }}</strong>
              </div>
            </div>
            <p class="subtle mt-12">完整哈希值不在页面展示；可在批次哈希链页面执行逐条校验。</p>
          </template>

          <div v-else class="alert-strip alert-strip--warning mt-16">
            <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
            <div class="alert-strip__body">
              该环节仍为草稿，尚未写入哈希链，公开溯源页不会展示此记录。请确认数据后提交存证。
            </div>
          </div>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { ArrowLeft, Refresh, WarningFilled } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import StatusTag from '@/components/StatusTag.vue'
import PayloadRenderer from '@/components/PayloadRenderer.vue'
import ErrorState from '@/components/ErrorState.vue'
import { stageApi } from '@/api/stage'
import { batchApi } from '@/api/batch'
import { ApiError, resolveErrorMessage, showError } from '@/api/error'
import type { StageRecord } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { useConfirm } from '@/composables/useConfirm'
import { formatDateTime, formatFileSize } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()
const { confirm } = useConfirm()

const record = ref<StageRecord | null>(null)
const batchNo = ref('')
const loading = ref(false)
const submitting = ref(false)
const error = ref('')
const notFound = ref(false)

const canWrite = computed(() => can.value.writeStages && !auth.isAdmin)
const isOwner = computed(() => record.value?.operatorUserId === auth.user?.id)
const allowedCorrection = computed(() => canWrite.value && isOwner.value)

const stageId = computed(() => Number(route.params.id))

async function load(): Promise<void> {
  const id = stageId.value
  if (!Number.isFinite(id) || id <= 0) {
    error.value = '环节编号不正确'
    notFound.value = true
    return
  }
  loading.value = true
  error.value = ''
  notFound.value = false
  try {
    record.value = await stageApi.get(id)
    try {
      const batch = await batchApi.get(record.value.batchId)
      batchNo.value = batch.batch.batchNo
    } catch {
      batchNo.value = ''
    }
  } catch (err) {
    record.value = null
    if (err instanceof ApiError && err.isNotFound) {
      notFound.value = true
    }
    error.value = resolveErrorMessage(err, '环节详情加载失败')
  } finally {
    loading.value = false
  }
}

async function submitDraft(): Promise<void> {
  if (!record.value) {
    return
  }
  const approved = await confirm({
    title: '提交环节存证',
    message: '提交后该环节将写入哈希链且不可编辑，确认提交？',
    confirmText: '提交存证',
    danger: false,
  })
  if (!approved) {
    return
  }

  submitting.value = true
  try {
    await stageApi.submit(record.value.id)
    ElMessage.success('环节存证成功')
    await load()
  } catch (err) {
    showError(err, '环节提交存证失败')
  } finally {
    submitting.value = false
  }
}

async function download(attachmentId: number, fileName: string): Promise<void> {
  if (!record.value) {
    return
  }
  try {
    await stageApi.downloadAttachment(record.value.batchId, attachmentId, fileName)
  } catch (err) {
    showError(err, '附件下载失败')
  }
}

function startCorrection(): void {
  if (!record.value) {
    return
  }
  void router.push({
    path: '/stages/edit',
    query: { batchId: record.value.batchId, correctFrom: record.value.id },
  })
}

function goBack(): void {
  if (record.value) {
    void router.push({ path: `/batches/${record.value.batchId}`, query: { tab: 'stages' } })
  } else {
    void router.push('/batches')
  }
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.stage-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 18px;
  flex-wrap: wrap;
  padding: 20px 22px;
  border-bottom: 1px solid var(--fs-border);
  background: linear-gradient(140deg, #f7fcfa, #fff);
}

.stage-head h2 {
  margin-top: 8px;
  font-size: 22px;
  font-weight: 700;
  color: var(--fs-ink);
}

.stage-head p {
  margin-top: 3px;
  font-size: 12px;
}

.stage-head__actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.remark-box {
  margin-top: 16px;
  padding: 10px 14px;
  border-radius: 9px;
  background: #fbfdfc;
  border: 1px solid var(--fs-border);
  font-size: 12.5px;
}

.remark-box p {
  margin-top: 3px;
  color: var(--fs-text);
  line-height: 1.7;
}

.evidence-card {
  border: 1px solid #d5e7e2;
  border-radius: 10px;
  background: #f5fbf9;
  padding: 12px 14px;
  display: flex;
  flex-direction: column;
  gap: 7px;
}

.evidence-card__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12.5px;
}

.evidence-card__row span {
  color: var(--fs-muted);
}

.evidence-card__row strong {
  color: var(--fs-ink);
  font-weight: 600;
  word-break: break-all;
  text-align: right;
}

.mt-12 {
  margin-top: 12px;
}

.mt-24 {
  margin-top: 24px;
}
</style>
