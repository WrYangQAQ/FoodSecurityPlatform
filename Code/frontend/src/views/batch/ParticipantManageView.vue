<template>
  <div class="fs-page">
    <PageHeader
      title="批次参与方"
      subtitle="为批次授权参与主体并分配批次内角色。参与角色决定该主体可录入的环节类型，撤销后立即失去录入权限。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :disabled="!selectedBatchId" :loading="loading" @click="loadParticipants" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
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
        title="请选择需要管理参与方的批次"
        description="选择批次后可以查看已授权主体、追加授权或撤销授权。"
      >
        <template #action>
          <el-button type="primary" @click="router.push('/batches')">前往批次列表</el-button>
        </template>
      </EmptyState>
    </section>

    <template v-else>
      <div v-if="loadError" class="mt-16"><ErrorState :message="loadError" @retry="loadAll" /></div>

      <div v-else-if="loading && !batchInfo" class="panel mt-16" style="padding: 24px">
        <el-skeleton :rows="4" animated />
      </div>

      <section v-else class="panel mt-16">
        <div class="panel-header">
          <div>
            <div class="panel-title">参与主体授权</div>
            <div class="panel-subtitle">
              共 {{ participants.length }} 个参与方
              <template v-if="batchInfo"> · 生产主体 {{ batchInfo.batch.subjectName }}</template>
            </div>
          </div>
          <div class="flex-gap">
            <InfoTip title="角色与授权说明">
              角色必须与主体类型匹配：农户只能担任农户；企业可担任加工、仓储、物流、销售；检测机构只能担任检测机构。
              参与授权写入后，该主体即可在对应环节录入数据。
            </InfoTip>
            <el-button v-if="canManage" type="primary" size="small" @click="openAdd">
              <el-icon><Plus /></el-icon>
              新增参与方
            </el-button>
          </div>
        </div>

        <div class="panel-body">
          <EmptyState
            v-if="participants.length === 0"
            title="暂无参与方"
            description="生产主体在批次登记时会自动获得授权。可继续授权加工、仓储、物流与检测机构。"
          />

          <el-table v-else :data="participants" stripe class="mt-16">
            <el-table-column prop="subjectName" label="参与主体" min-width="200" />
            <el-table-column label="主体类型" width="110">
              <template #default="{ row }">
                <StatusTag kind="subjectType" :value="row.subjectType" :text="row.subjectTypeText" />
              </template>
            </el-table-column>
            <el-table-column label="批次内角色" width="120">
              <template #default="{ row }">
                <el-tag type="info" effect="plain" size="small">{{ row.roleInBatchText }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="授权状态" width="110">
              <template #default="{ row }">
                <StatusTag kind="participantStatus" :value="row.status" :text="row.statusText" />
              </template>
            </el-table-column>
            <el-table-column label="授权时间" width="160">
              <template #default="{ row }">
                <span class="subtle">{{ row.authorizedAt ? formatDateTime(row.authorizedAt) : '—' }}</span>
              </template>
            </el-table-column>
            <el-table-column label="撤销时间" width="160">
              <template #default="{ row }">
                <span class="subtle">{{ row.revokedAt ? formatDateTime(row.revokedAt) : '—' }}</span>
              </template>
            </el-table-column>
            <el-table-column v-if="canManage" label="操作" width="100" fixed="right">
              <template #default="{ row }">
                <el-button
                  v-if="row.status === 1"
                  link
                  type="danger"
                  size="small"
                  @click="askRevoke(row)"
                >
                  撤销授权
                </el-button>
                <span v-else class="subtle">—</span>
              </template>
            </el-table-column>
          </el-table>
        </div>
      </section>
    </template>

    <el-dialog v-model="addVisible" title="新增批次参与方" width="520px" align-center @closed="resetAddForm">
      <el-form ref="addFormRef" :model="addForm" :rules="addRules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="参与主体" prop="subjectId">
          <SubjectSelect
            v-if="auth.isStaff"
            v-model="addForm.subjectId"
            placeholder="搜索并选择主体"
            @change="handleSubjectPicked"
          />
          <template v-else>
            <el-input-number
              v-model="addForm.subjectId"
              :min="1"
              :controls="false"
              placeholder="请输入参与方主体编号"
              class="w-full"
            />
            <span class="subtle" style="margin-top: 4px; display: block">
              请输入参与方提供的主体编号，或联系管理员协助授权。
            </span>
          </template>
        </el-form-item>

        <el-form-item label="批次内角色" prop="roleInBatch">
          <el-select v-model="addForm.roleInBatch" placeholder="请选择角色" class="w-full">
            <el-option
              v-for="option in availableRoles"
              :key="option.value"
              :label="option.label"
              :value="option.value"
            />
          </el-select>
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="addVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="submitAdd">确认授权</el-button>
      </template>
    </el-dialog>

    <ConfirmDialog
      v-model="revokeVisible"
      title="撤销参与授权"
      :message="`确认撤销「${revokeTarget?.subjectName || ''}」在批次中的授权？撤销后该主体将无法继续录入对应环节。`"
      confirm-text="撤销授权"
      :loading="revoking"
      @confirm="confirmRevoke"
    />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import EmptyState from '@/components/EmptyState.vue'
import ErrorState from '@/components/ErrorState.vue'
import StatusTag from '@/components/StatusTag.vue'
import ConfirmDialog from '@/components/ConfirmDialog.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import SubjectSelect from '@/components/selectors/SubjectSelect.vue'
import { batchApi } from '@/api/batch'
import { resolveErrorMessage, showError } from '@/api/error'
import {
  BatchParticipantRole,
  type BatchDetail,
  type Participant,
  type ParticipantAddRequest,
  type Subject,
} from '@/api/types'
import { participantRoleOptions } from '@/constants/enums'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { formatDateTime } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()

const selectedBatchId = ref<number | undefined>(undefined)
const batchInfo = ref<BatchDetail | null>(null)
const participants = ref<Participant[]>([])
const loading = ref(false)
const loadError = ref('')

const isOwner = computed(
  () => Boolean(batchInfo.value && auth.subject && batchInfo.value.batch.subjectId === auth.subject.id),
)
const canManage = computed(() => can.value.manageParticipants && (isOwner.value || auth.isAdmin))

function readQuery(): void {
  const raw = route.query.batchId
  const value = typeof raw === 'string' ? Number(raw) : NaN
  selectedBatchId.value = Number.isFinite(value) && value > 0 ? value : undefined
}

async function loadAll(): Promise<void> {
  if (!selectedBatchId.value) {
    return
  }
  loading.value = true
  loadError.value = ''
  try {
    const [detail, list] = await Promise.all([
      batchApi.get(selectedBatchId.value),
      batchApi.participants(selectedBatchId.value),
    ])
    batchInfo.value = detail
    participants.value = list
  } catch (error) {
    batchInfo.value = null
    participants.value = []
    loadError.value = resolveErrorMessage(error, '参与方数据加载失败')
  } finally {
    loading.value = false
  }
}

async function loadParticipants(): Promise<void> {
  if (!selectedBatchId.value) {
    return
  }
  try {
    participants.value = await batchApi.participants(selectedBatchId.value)
  } catch (error) {
    showError(error, '参与方列表加载失败')
  }
}

async function handleBatchChange(): Promise<void> {
  batchInfo.value = null
  participants.value = []
  loadError.value = ''
  if (selectedBatchId.value) {
    void router.replace({ path: '/participants', query: { batchId: selectedBatchId.value } })
    await loadAll()
  } else {
    void router.replace({ path: '/participants' })
  }
}

/* ============================== 新增参与方 ============================== */

const addVisible = ref(false)
const submitting = ref(false)
const addFormRef = ref<FormInstance>()
const pickedSubject = ref<Subject | undefined>(undefined)
const addForm = reactive<{ subjectId?: number; roleInBatch?: BatchParticipantRole }>({
  subjectId: undefined,
  roleInBatch: undefined,
})

const availableRoles = computed(() => {
  const type = pickedSubject.value?.subjectType
  if (!type) {
    return participantRoleOptions
  }
  if (type === 1) {
    return participantRoleOptions.filter((item) => item.value === BatchParticipantRole.Farmer)
  }
  if (type === 2) {
    return participantRoleOptions.filter((item) =>
      [
        BatchParticipantRole.Processor,
        BatchParticipantRole.Warehouse,
        BatchParticipantRole.Logistics,
        BatchParticipantRole.Seller,
      ].includes(item.value),
    )
  }
  if (type === 3) {
    return participantRoleOptions.filter((item) => item.value === BatchParticipantRole.InspectionAgency)
  }
  return participantRoleOptions
})

const addRules: FormRules = {
  subjectId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择或填写参与主体编号'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  roleInBatch: [{ required: true, message: '请选择批次内角色', trigger: 'submit' }],
}

function openAdd(): void {
  addForm.subjectId = undefined
  addForm.roleInBatch = undefined
  pickedSubject.value = undefined
  addVisible.value = true
}

function resetAddForm(): void {
  addFormRef.value?.clearValidate()
}

function handleSubjectPicked(subject: Subject | undefined): void {
  pickedSubject.value = subject
  addForm.roleInBatch = undefined
}

async function submitAdd(): Promise<void> {
  if (!addFormRef.value || !selectedBatchId.value) {
    return
  }
  const valid = await addFormRef.value.validate().catch(() => false)
  if (!valid || !addForm.subjectId || !addForm.roleInBatch) {
    return
  }

  submitting.value = true
  try {
    const payload: ParticipantAddRequest = {
      subjectId: addForm.subjectId,
      roleInBatch: addForm.roleInBatch,
    }
    await batchApi.addParticipant(selectedBatchId.value, payload)
    ElMessage.success('参与方授权成功')
    addVisible.value = false
    await loadAll()
  } catch (error) {
    showError(error, '参与方授权失败')
  } finally {
    submitting.value = false
  }
}

/* ============================== 撤销授权 ============================== */

const revokeVisible = ref(false)
const revoking = ref(false)
const revokeTarget = ref<Participant | null>(null)

function askRevoke(participant: Participant): void {
  revokeTarget.value = participant
  revokeVisible.value = true
}

async function confirmRevoke(): Promise<void> {
  if (!revokeTarget.value || !selectedBatchId.value) {
    return
  }
  revoking.value = true
  try {
    await batchApi.revokeParticipant(selectedBatchId.value, revokeTarget.value.id)
    ElMessage.success('参与授权已撤销')
    revokeVisible.value = false
    await loadAll()
  } catch (error) {
    showError(error, '撤销授权失败')
  } finally {
    revoking.value = false
  }
}

watch(
  () => route.query.batchId,
  () => {
    readQuery()
    void loadAll()
  },
)

onMounted(() => {
  readQuery()
  void loadAll()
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

.mt-16 {
  margin-top: 16px;
}
</style>
