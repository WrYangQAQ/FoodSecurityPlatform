<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader
      :title="pageTitle"
      subtitle="环节数据提交后会写入哈希链，用于消费者公开查询与监管校验。草稿可反复修改，已存证记录不可编辑。"
    >
      <template #actions>
        <el-button @click="goBack">
          <el-icon><ArrowLeft /></el-icon>
          返回
        </el-button>
      </template>
    </PageHeader>

    <ErrorState v-if="contextError" :message="contextError" @retry="loadContext" />

    <div v-else-if="contextLoading" class="panel" style="padding: 24px">
      <el-skeleton :rows="6" animated />
    </div>

    <template v-else>
      <div v-if="auth.isAdmin" class="alert-strip alert-strip--warning">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          <div class="alert-strip__title">管理员账号无法代为录入环节</div>
          环节录入需要由获得批次授权的农户或企业完成。管理员可查看记录和存证。
        </div>
      </div>

      <div v-if="permissionHint" class="alert-strip alert-strip--danger mt-12">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">{{ permissionHint }}</div>
      </div>

      <!-- 已存证只读 -->
      <template v-if="existing && existing.status === StageRecordStatus.Recorded">
        <section class="panel mt-16">
          <div class="panel-header">
            <div>
              <div class="panel-title">已存证环节</div>
              <div class="panel-subtitle">该记录已写入哈希链，不可编辑。如需修正请新增更正记录。</div>
            </div>
            <StatusTag kind="stageStatus" :value="existing.status" :text="existing.statusText" size="default" />
          </div>
          <div class="panel-body">
            <div class="kv-grid">
              <div class="kv-item">
                <div class="kv-item__label">批次</div>
                <div class="kv-item__value mono">{{ batchInfo?.batch.batchNo || `#${existing.batchId}` }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">环节类型</div>
                <div class="kv-item__value">{{ existing.stageTypeText }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">发生时间</div>
                <div class="kv-item__value">{{ formatDateTime(existing.recordTime) }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">录入主体</div>
                <div class="kv-item__value">{{ existing.operatorSubjectName }}</div>
              </div>
            </div>

            <div class="section-title mt-24">业务字段</div>
            <PayloadRenderer :payload="existing.payload" />

            <p v-if="existing.remark" class="existing-remark">备注：{{ existing.remark }}</p>

            <div v-if="existing.evidence" class="evidence-card mt-16">
              <div class="evidence-card__row">
                <span>存证编号</span>
                <strong class="mono">{{ existing.evidence.evidenceNo }}</strong>
              </div>
              <div class="evidence-card__row">
                <span>链内序号</span>
                <strong class="mono">#{{ existing.evidence.seqNo }}</strong>
              </div>
              <div class="evidence-card__row">
                <span>块摘要（短码）</span>
                <strong class="mono">{{ existing.evidence.blockHash.slice(0, 24) }}…</strong>
              </div>
              <div class="evidence-card__row">
                <span>写入时间</span>
                <strong>{{ formatDateTime(existing.evidence.createdAt) }}</strong>
              </div>
            </div>

            <div class="readonly-actions">
              <el-button type="primary" @click="router.push(`/stages/${existing.id}`)">查看详情</el-button>
              <el-button
                v-if="canCreateCorrection"
                @click="startCorrection"
              >
                新增更正记录
              </el-button>
              <el-button @click="goBack">返回批次</el-button>
            </div>
          </div>
        </section>
      </template>

      <!-- 录入 / 编辑草稿 -->
      <template v-else>
        <section v-if="!form.batchId" class="panel mt-16">
          <div class="panel-body">
            <div class="batch-select-block">
              <div class="section-title">选择批次</div>
              <p class="subtle">环节必须归属某个批次。请选择本人主体已获授权的批次。</p>
              <div class="batch-select-block__field">
                <BatchSelect v-model="selectedBatchId" placeholder="搜索批次号或产品名称" @change="handleBatchPicked" />
              </div>
            </div>
            <EmptyState
              v-if="!selectedBatchId"
              title="尚未选择批次"
              description="选择批次后即可录入种植、加工、仓储或物流环节。"
            >
              <template #action>
                <el-button @click="router.push('/batches')">前往批次列表</el-button>
              </template>
            </EmptyState>
          </div>
        </section>

        <template v-else>
          <section class="panel mt-16">
            <div class="panel-header">
              <div>
                <div class="panel-title">环节信息</div>
                <div class="panel-subtitle">批次信息自动带出；环节类型依据当前主体在本批次中的授权角色展示</div>
              </div>
              <div class="tag-row">
                <el-tag v-if="batchInfo" type="info" effect="plain" size="small" class="mono">
                  {{ batchInfo.batch.batchNo }}
                </el-tag>
                <el-tag v-if="correctsRecordId" type="warning" effect="plain" size="small">更正记录</el-tag>
                <InfoTip v-if="correctsRecordId" title="更正记录说明">
                  当前正在创建一条更正记录，将关联原存证记录 #{{ correctsRecordId }}。原记录不会被修改，公开时间线会标记为“更正记录”。
                </InfoTip>
              </div>
            </div>

            <div class="panel-body">
              <div v-if="batchInfo" class="batch-brief">
                <div class="batch-brief__main">
                  <h3>{{ batchInfo.batch.productName }}</h3>
                  <p class="subtle">
                    {{ batchInfo.batch.subjectName }} · 生产日期 {{ formatDate(batchInfo.batch.productionDate) }} ·
                    {{ formatQuantity(batchInfo.batch.quantity) }} {{ batchInfo.batch.unit }}
                  </p>
                </div>
                <div class="batch-brief__roles">
                  <span class="subtle">本主体授权角色</span>
                  <div class="tag-row">
                    <el-tag v-for="role in myRoles" :key="role.value" type="success" effect="plain" size="small">
                      {{ role.label }}
                    </el-tag>
                    <span v-if="myRoles.length === 0" class="text-warning">未获得本批次授权</span>
                  </div>
                </div>
              </div>

              <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top" class="mt-16">
                <div class="form-grid">
                  <el-form-item label="批次" prop="batchId">
                    <el-select v-model="form.batchId" disabled class="w-full">
                      <el-option
                        v-if="batchInfo"
                        :label="`${batchInfo.batch.batchNo} · ${batchInfo.batch.productName}`"
                        :value="batchInfo.batch.id"
                      />
                    </el-select>
                  </el-form-item>
                  <el-form-item label="环节类型" prop="stageType">
                    <el-select
                      v-model="form.stageType"
                      placeholder="请选择环节类型"
                      :disabled="!canWrite || allowedStageTypes.length === 0"
                      class="w-full"
                    >
                      <el-option
                        v-for="option in allowedStageTypes"
                        :key="option.value"
                        :label="option.label"
                        :value="option.value"
                      />
                    </el-select>
                  </el-form-item>
                  <el-form-item label="环节发生时间" prop="recordTime">
                    <el-date-picker
                      v-model="form.recordTime"
                      type="datetime"
                      value-format="YYYY-MM-DD HH:mm:ss"
                      placeholder="选择环节发生时间"
                      :disabled="!canWrite"
                      class="w-full"
                    />
                  </el-form-item>
                </div>

                <el-form-item label="环节业务数据" prop="payloadJson">
                  <JsonPayloadEditor
                    v-model="form.payloadJson"
                    :stage-type="form.stageType"
                    :disabled="!canWrite"
                    @update:valid="payloadValid = $event"
                  />
                </el-form-item>

                <el-form-item label="备注" prop="remark">
                  <el-input
                    v-model="form.remark"
                    type="textarea"
                    :rows="2"
                    maxlength="500"
                    show-word-limit
                    :disabled="!canWrite"
                    placeholder="选填，例如：移栽定植完成、温控记录正常"
                    @input="remarkTouched = true"
                  />
                </el-form-item>
              </el-form>
            </div>
          </section>

          <section class="panel mt-16">
            <div class="panel-header">
              <div>
                <div class="panel-title">环节附件</div>
                <div class="panel-subtitle">先保存草稿后即可上传附件；已存证记录的附件不可再变更</div>
              </div>
            </div>
            <div class="panel-body">
              <FileUploader
                v-if="formRecordId"
                :files="attachmentFiles"
                label="环节附件"
                :max-count="5"
                :can-upload="canWrite"
                :can-delete="canWrite"
                :upload="uploadAttachment"
                :remove="removeAttachment"
                :download="downloadAttachment"
                hint="支持 jpg / jpeg / png / webp / pdf，最多 5 个；附件摘要会写入存证校验"
                @uploaded="reloadExisting"
                @removed="reloadExisting"
              />
              <div v-else class="attachment-placeholder">
                <el-icon><Paperclip /></el-icon>
                <span>保存草稿后可上传现场照片、检测单据等附件</span>
              </div>
            </div>
          </section>

          <section class="form-actions-bar">
            <div class="form-actions-bar__hint subtle">
              <el-icon><Lock /></el-icon>
              提交存证后不可编辑，请确认业务数据准确
            </div>
            <div class="form-actions-bar__buttons">
              <el-button @click="goBack">取消</el-button>
              <el-button :disabled="!canWrite" :loading="savingDraft" @click="saveDraft">保存草稿</el-button>
              <el-button
                type="primary"
                :disabled="!canWrite || !payloadValid"
                :loading="submitting"
                @click="submitStage"
              >
                提交存证
              </el-button>
            </div>
          </section>
        </template>
      </template>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import {
  ArrowLeft,
  Lock,
  Paperclip,
  WarningFilled,
} from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import PayloadRenderer from '@/components/PayloadRenderer.vue'
import JsonPayloadEditor from '@/components/JsonPayloadEditor.vue'
import FileUploader, { type UploadFileItem } from '@/components/FileUploader.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import StatusTag from '@/components/StatusTag.vue'
import { batchApi } from '@/api/batch'
import { stageApi } from '@/api/stage'
import { resolveErrorMessage, showError } from '@/api/error'
import {
  BatchParticipantRole,
  BatchParticipantStatus,
  StageRecordStatus,
  StageType,
  type BatchDetail,
  type Participant,
  type StageRecord,
} from '@/api/types'
import { participantRoleOptions, stageTypeOptions } from '@/constants/enums'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { useConfirm } from '@/composables/useConfirm'
import { formatDate, formatDateTime, formatQuantity, toLocalInput } from '@/utils/format'
import { validatePayloadJson } from '@/utils/validate'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()
const { confirm } = useConfirm()

const contextLoading = ref(false)
const contextError = ref('')
const batchInfo = ref<BatchDetail | null>(null)
const existing = ref<StageRecord | null>(null)
const formRecordId = ref<number | null>(null)
const selectedBatchId = ref<number | undefined>(undefined)
const correctsRecordId = ref<number | null>(null)
const savingDraft = ref(false)
const submitting = ref(false)
const payloadValid = ref(true)
const permissionHint = ref('')
const formRef = ref<FormInstance>()
const remarkTouched = ref(false)

const form = reactive<{
  batchId?: number
  stageType?: StageType
  recordTime: string
  payloadJson: string
  remark: string
}>({
  batchId: undefined,
  stageType: undefined,
  recordTime: '',
  payloadJson: '{}',
  remark: '',
})

const canWrite = computed(
  () => can.value.writeStages && !auth.isAdmin && allowedStageTypes.value.length > 0,
)

const pageTitle = computed(() => {
  if (existing.value?.status === StageRecordStatus.Recorded) {
    return '环节记录详情'
  }
  if (formRecordId.value) {
    return '编辑环节草稿'
  }
  if (correctsRecordId.value) {
    return '新增更正记录'
  }
  return '环节采集'
})

const myParticipant = computed<Participant | undefined>(() => {
  const subjectId = auth.subject?.id
  if (!subjectId || !batchInfo.value) {
    return undefined
  }
  return batchInfo.value.participants.find(
    (item) => item.subjectId === subjectId && item.status === BatchParticipantStatus.Authorized,
  )
})

const myRoles = computed(() => {
  const subjectId = auth.subject?.id
  if (!subjectId || !batchInfo.value) {
    return []
  }
  return batchInfo.value.participants
    .filter((item) => item.subjectId === subjectId && item.status === BatchParticipantStatus.Authorized)
    .map((item) => ({
      value: item.roleInBatch,
      label: item.roleInBatchText,
    }))
})

const allowedStageTypes = computed(() => {
  const roles = myRoles.value.map((item) => item.value)
  if (roles.length === 0) {
    return auth.isAdmin ? stageTypeOptions : []
  }
  const allowed: StageType[] = []
  if (roles.includes(BatchParticipantRole.Farmer)) {
    allowed.push(StageType.Farming, StageType.AgriculturalInput)
  }
  if (roles.includes(BatchParticipantRole.Processor)) {
    allowed.push(StageType.Processing)
  }
  if (roles.includes(BatchParticipantRole.Warehouse)) {
    allowed.push(StageType.Storage)
  }
  if (roles.includes(BatchParticipantRole.Logistics)) {
    allowed.push(StageType.Logistics)
  }
  return stageTypeOptions.filter((option) => allowed.includes(option.value))
})

const canCreateCorrection = computed(
  () => can.value.writeStages && !auth.isAdmin && allowedStageTypes.value.length > 0,
)

const attachmentFiles = computed<UploadFileItem[]>(() =>
  (existing.value?.attachments ?? []).map((item) => ({
    id: item.id,
    name: item.originalFileName,
    fileType: item.fileType,
    fileSize: item.fileSize,
    fileHashShort: item.fileHashShort,
    uploadedAt: item.uploadedAt,
    downloadUrl: item.downloadUrl,
  })),
)

const rules: FormRules = {
  stageType: [{ required: true, message: '请选择环节类型', trigger: 'submit' }],
  recordTime: [{ required: true, message: '请选择环节发生时间', trigger: 'submit' }],
  payloadJson: [
    {
      validator: (_rule, value: string, callback) => {
        const message = validatePayloadJson(String(value ?? ''))
        if (message) {
          callback(new Error(message))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  remark: [{ max: 500, message: '备注不能超过 500 个字符', trigger: 'submit' }],
}

function readQuery(): void {
  const batchRaw = route.query.batchId
  const recordRaw = route.query.recordId
  const correctRaw = route.query.correctFrom
  const batch = typeof batchRaw === 'string' ? Number(batchRaw) : NaN
  const record = typeof recordRaw === 'string' ? Number(recordRaw) : NaN
  const correct = typeof correctRaw === 'string' ? Number(correctRaw) : NaN
  selectedBatchId.value = Number.isFinite(batch) && batch > 0 ? batch : undefined
  formRecordId.value = Number.isFinite(record) && record > 0 ? record : null
  correctsRecordId.value = Number.isFinite(correct) && correct > 0 ? correct : null
}

async function loadBatchContext(batchId: number): Promise<void> {
  batchInfo.value = await batchApi.get(batchId)
  form.batchId = batchId
  selectedBatchId.value = batchId
}

async function loadExisting(): Promise<void> {
  if (!formRecordId.value) {
    return
  }
  const record = await stageApi.get(formRecordId.value)
  existing.value = record
  form.batchId = record.batchId
  selectedBatchId.value = record.batchId
  form.stageType = record.stageType
  form.recordTime = toLocalInput(record.recordTime)
  form.payloadJson = record.payloadJson ? JSON.stringify(JSON.parse(record.payloadJson), null, 2) : '{}'
  form.remark = record.remark ?? ''
  remarkTouched.value = false
  if (record.status === StageRecordStatus.Recorded) {
    formRef.value?.clearValidate()
  }
}

async function loadContext(): Promise<void> {
  contextLoading.value = true
  contextError.value = ''
  try {
    if (formRecordId.value) {
      await loadExisting()
      if (existing.value) {
        await loadBatchContext(existing.value.batchId)
      }
    } else {
      if (selectedBatchId.value) {
        await loadBatchContext(selectedBatchId.value)
      }
      if (correctsRecordId.value) {
        const original = await stageApi.get(correctsRecordId.value)
        form.stageType = original.stageType
        form.payloadJson = original.payloadJson
          ? JSON.stringify(JSON.parse(original.payloadJson), null, 2)
          : '{}'
        form.recordTime = toLocalInput(new Date().toISOString())
        form.remark = ''
        remarkTouched.value = false
        if (original.batchId !== selectedBatchId.value) {
          contextError.value = '更正记录必须与原记录属于同一批次'
        }
      }
    }

    if (!form.recordTime) {
      form.recordTime = toLocalInput(new Date().toISOString())
    }

    // 新建录入时默认选中当前角色允许的第一个环节类型
    if (!form.stageType && allowedStageTypes.value.length > 0) {
      form.stageType = allowedStageTypes.value[0]?.value
    }

    if (!auth.isAdmin && batchInfo.value && myRoles.value.length === 0) {
      permissionHint.value =
        '当前主体未获得该批次的参与授权，无法录入环节。请联系批次归属主体在“参与主体”中添加授权，或联系监管人员协助处理。'
    } else if (!auth.isAdmin && form.stageType && !allowedStageTypes.value.some((item) => item.value === form.stageType)) {
      permissionHint.value = `当前主体在本批次的授权角色不支持「${
        stageTypeOptions.find((item) => item.value === form.stageType)?.label ?? '该'
      }」环节，请选择允许的环节类型。`
    }
  } catch (err) {
    contextError.value = resolveErrorMessage(err, '环节上下文加载失败')
  } finally {
    contextLoading.value = false
  }
}

async function handleBatchPicked(): Promise<void> {
  contextError.value = ''
  permissionHint.value = ''
  batchInfo.value = null
  existing.value = null
  formRecordId.value = null
  if (!selectedBatchId.value) {
    form.batchId = undefined
    form.stageType = undefined
    return
  }
  void router.replace({ path: '/stages/edit', query: { batchId: selectedBatchId.value } })
  contextLoading.value = true
  try {
    await loadBatchContext(selectedBatchId.value)
    form.stageType = allowedStageTypes.value[0]?.value
    if (!auth.isAdmin && myRoles.value.length === 0) {
      permissionHint.value = '当前主体未获得该批次的参与授权，无法录入环节。请联系批次归属主体授权。'
    }
  } catch (err) {
    contextError.value = resolveErrorMessage(err, '批次信息加载失败')
  } finally {
    contextLoading.value = false
  }
}

function toUtcIso(local: string): string {
  if (!local) {
    return new Date().toISOString()
  }
  const normalized = local.includes('T') ? local : local.replace(' ', 'T')
  const date = new Date(normalized)
  return Number.isNaN(date.getTime()) ? new Date().toISOString() : date.toISOString()
}

async function validateForm(): Promise<boolean> {
  if (!formRef.value) {
    return false
  }
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return false
  }
  const payloadError = validatePayloadJson(form.payloadJson)
  if (payloadError) {
    ElMessage.warning(payloadError)
    return false
  }
  return true
}

async function ensureSaved(): Promise<number | null> {
  if (!form.batchId || !form.stageType) {
    return null
  }
  const payload: { stageType: StageType; recordTime: string; payloadJson: string; remark?: string } = {
    stageType: form.stageType,
    recordTime: toUtcIso(form.recordTime),
    payloadJson: form.payloadJson,
  }
  // 未修改备注时不发送，后端保留原值；明确删除后发送空字符串
  if (remarkTouched.value) {
    payload.remark = form.remark.trim()
  }

  if (formRecordId.value) {
    await stageApi.update(formRecordId.value, payload)
    return formRecordId.value
  }

  const result = await stageApi.create({
    batchId: form.batchId,
    ...payload,
    correctsRecordId: correctsRecordId.value,
    submit: false,
  })
  formRecordId.value = result.id
  await router.replace({ path: '/stages/edit', query: { batchId: form.batchId, recordId: result.id } })
  await loadExisting()
  return result.id
}

async function saveDraft(): Promise<void> {
  if (!canWrite.value) {
    return
  }
  if (!payloadValid.value) {
    ElMessage.warning('业务数据存在错误，请先修正后再保存')
    return
  }
  if (!(await validateForm())) {
    return
  }
  savingDraft.value = true
  try {
    const id = await ensureSaved()
    if (id) {
      ElMessage.success('草稿已保存，可继续上传附件或提交存证')
    }
  } catch (err) {
    handleWriteError(err, '草稿保存失败')
  } finally {
    savingDraft.value = false
  }
}

async function submitStage(): Promise<void> {
  if (!canWrite.value) {
    return
  }
  if (!payloadValid.value) {
    ElMessage.warning('业务数据存在错误，请先修正后再提交')
    return
  }
  if (!(await validateForm())) {
    return
  }
  const approved = await confirm({
    title: '提交环节存证',
    message: '提交后环节数据将写入哈希链且不可编辑，确认提交？',
    confirmText: '提交存证',
    danger: false,
  })
  if (!approved) {
    return
  }

  submitting.value = true
  try {
    if (formRecordId.value) {
      await ensureSaved()
      await stageApi.submit(formRecordId.value)
    } else if (form.batchId && form.stageType) {
      const createPayload: {
        batchId: number
        stageType: StageType
        recordTime: string
        payloadJson: string
        remark?: string
        correctsRecordId: number | null
        submit: boolean
      } = {
        batchId: form.batchId,
        stageType: form.stageType,
        recordTime: toUtcIso(form.recordTime),
        payloadJson: form.payloadJson,
        correctsRecordId: correctsRecordId.value,
        submit: true,
      }
      if (remarkTouched.value) {
        createPayload.remark = form.remark.trim()
      }
      await stageApi.create(createPayload)
    }
    ElMessage.success('环节已提交存证')
    await goBack()
  } catch (err) {
    handleWriteError(err, '环节提交存证失败')
  } finally {
    submitting.value = false
  }
}

function handleWriteError(error: unknown, fallback: string): void {
  const message = resolveErrorMessage(error, fallback)
  if (message.includes('未获得') || message.includes('权限') || message.includes('授权')) {
    permissionHint.value = message
  }
  showError(error, fallback)
}

async function uploadAttachment(file: File, onProgress: (percent: number) => void): Promise<void> {
  if (!formRecordId.value) {
    throw new Error('请先保存草稿')
  }
  await stageApi.uploadAttachment(formRecordId.value, file, onProgress)
}

async function removeAttachment(file: UploadFileItem): Promise<void> {
  if (!formRecordId.value) {
    return
  }
  await stageApi.deleteAttachment(formRecordId.value, Number(file.id))
}

async function downloadAttachment(file: UploadFileItem): Promise<void> {
  if (!formRecordId.value) {
    return
  }
  await stageApi.downloadAttachment(formRecordId.value, Number(file.id), file.name)
}

async function reloadExisting(): Promise<void> {
  if (formRecordId.value) {
    existing.value = await stageApi.get(formRecordId.value)
  }
}

function startCorrection(): void {
  if (!existing.value) {
    return
  }
  void router.push({
    path: '/stages/edit',
    query: { batchId: existing.value.batchId, correctFrom: existing.value.id },
  })
}

function goBack(): void {
  if (batchInfo.value) {
    void router.push({ path: `/batches/${batchInfo.value.batch.id}`, query: { tab: 'stages' } })
  } else if (form.batchId) {
    void router.push(`/batches/${form.batchId}`)
  } else {
    void router.push('/batches')
  }
}

watch(
  () => route.query,
  () => {
    const previousRecord = formRecordId.value
    const previousCorrect = correctsRecordId.value
    readQuery()
    if (formRecordId.value !== previousRecord || correctsRecordId.value !== previousCorrect) {
      existing.value = null
      form.stageType = undefined
      form.payloadJson = '{}'
      void loadContext()
    }
  },
)

onMounted(() => {
  readQuery()
  void loadContext()
})
</script>

<style scoped>
.mt-12 {
  margin-top: 12px;
}

.mt-16 {
  margin-top: 16px;
}

.mt-24 {
  margin-top: 24px;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

.batch-brief {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 18px;
  flex-wrap: wrap;
  padding: 12px 16px;
  border-radius: 10px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
}

.batch-brief__main h3 {
  font-size: 15px;
  color: var(--fs-ink);
  font-weight: 650;
}

.batch-brief__main p {
  margin-top: 2px;
  font-size: 11.5px;
}

.batch-brief__roles {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.batch-select-block__field {
  margin-top: 12px;
  max-width: 460px;
}

.attachment-placeholder {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 18px;
  border: 1px dashed var(--fs-border-strong);
  border-radius: 9px;
  color: var(--fs-subtle);
  font-size: 12.5px;
  background: #fbfdfc;
}

.existing-remark {
  margin-top: 14px;
  font-size: 12.5px;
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

.readonly-actions {
  margin-top: 20px;
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.form-actions-bar {
  position: sticky;
  bottom: 12px;
  z-index: 10;
  margin-top: 16px;
  padding: 14px 18px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  flex-wrap: wrap;
  background: rgba(255, 255, 255, 0.96);
  border: 1px solid var(--fs-border);
  border-radius: var(--fs-radius);
  box-shadow: 0 12px 34px rgba(16, 42, 39, 0.1);
  backdrop-filter: blur(8px);
}

.form-actions-bar__hint {
  display: flex;
  align-items: center;
  gap: 5px;
  font-size: 11.5px;
}

.form-actions-bar__buttons {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

@media (max-width: 640px) {
  .form-grid {
    grid-template-columns: 1fr;
  }

  .form-actions-bar {
    position: static;
  }
}
</style>
