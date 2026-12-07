<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader
      title="主体档案"
      subtitle="维护主体基本信息与资质附件。审核通过的主体修改资料后将重新进入待审核状态。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :loading="loading" @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <ErrorState v-if="error" :message="error" @retry="load" />

    <div v-else-if="loading && !subject" class="panel" style="padding: 24px">
      <el-skeleton :rows="7" animated />
    </div>

    <EmptyState
      v-else-if="!subject"
      title="当前账号未关联主体档案"
      description="该功能仅对农户、生产企业与检测机构账号开放。如账号角色有误，请联系管理员调整。"
    >
      <template #action>
        <el-button type="primary" @click="router.push('/account')">返回个人中心</el-button>
      </template>
    </EmptyState>

    <template v-else>
      <section class="subject-hero panel">
        <div class="subject-hero__main">
          <div class="tag-row">
            <StatusTag kind="subjectType" :value="subject.subjectType" :text="subject.subjectTypeText" size="default" />
            <StatusTag kind="subjectAudit" :value="subject.auditStatus" :text="subject.auditStatusText" size="default" />
          </div>
          <h2>{{ subject.name }}</h2>
          <p class="mono">{{ subject.username }}</p>
          <p class="subject-hero__id">
            <span>主体编号</span>
            <strong class="mono">{{ subject.id }}</strong>
            <el-button link type="primary" size="small" @click="copySubjectId">复制</el-button>
          </p>
        </div>
        <div class="subject-hero__meta">
          <div v-if="subject.auditorName">
            <span>审核人</span>
            <strong>{{ subject.auditorName }}</strong>
          </div>
          <div v-if="subject.auditedAt">
            <span>审核时间</span>
            <strong>{{ formatDateTime(subject.auditedAt) }}</strong>
          </div>
          <div>
            <span>创建时间</span>
            <strong>{{ formatDateTime(subject.createdAt) }}</strong>
          </div>
          <div>
            <span>资质附件</span>
            <strong>{{ subject.qualifications.length }} 个</strong>
          </div>
        </div>
      </section>

      <div
        v-if="subject.auditStatus === SubjectAuditStatus.Rejected"
        class="alert-strip alert-strip--danger mt-16"
      >
        <el-icon class="alert-strip__icon"><CircleCloseFilled /></el-icon>
        <div class="alert-strip__body">
          <div class="alert-strip__title">主体审核未通过</div>
          <p>{{ subject.auditRemark || '审核意见未填写，请补充资质材料后联系监管人员复核。' }}</p>
        </div>
      </div>

      <div
        v-else-if="subject.auditStatus === SubjectAuditStatus.Pending"
        class="alert-strip alert-strip--warning mt-16"
      >
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          <div class="alert-strip__title">主体正在等待审核</div>
          <p>审核通过前将无法新增产品、批次等业务数据。请确认资质附件完整、清晰。</p>
        </div>
      </div>

      <section class="panel mt-16">
        <div class="panel-header">
          <div>
            <div class="panel-title">基本信息</div>
            <div class="panel-subtitle">联系电话与证照编号已作部分隐藏</div>
          </div>
          <InfoTip title="敏感信息说明">
            为保护信息安全，证照编号和联系电话不会完整显示。留空可保留原值；输入新值可更新，点击输入框右侧“清空”可删除对应信息。
          </InfoTip>
        </div>
        <div class="panel-body">
          <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top">
            <div class="form-grid">
              <el-form-item label="主体名称" prop="name">
                <el-input v-model="form.name" placeholder="请输入主体名称" maxlength="100" clearable />
              </el-form-item>
              <el-form-item label="主体类型">
                <el-input :model-value="subject.subjectTypeText" disabled />
              </el-form-item>
              <el-form-item label="营业执照 / 资质编号" prop="licenseNo">
                <el-input
                  v-model="form.licenseNo"
                  :placeholder="subject.licenseNoMasked ? `不修改则保留当前：${subject.licenseNoMasked}` : '选填'"
                  maxlength="50"
                  clearable
                  @input="licenseNoTouched = true"
                >
                  <template v-if="subject.licenseNoMasked" #suffix>
                    <el-button link type="danger" size="small" @click="clearLicenseNo">清空</el-button>
                  </template>
                </el-input>
              </el-form-item>
              <el-form-item label="联系电话" prop="contactPhone">
                <el-input
                  v-model="form.contactPhone"
                  :placeholder="subject.contactPhoneMasked ? `不修改则保留当前：${subject.contactPhoneMasked}` : '选填'"
                  maxlength="20"
                  clearable
                  @input="contactPhoneTouched = true"
                >
                  <template v-if="subject.contactPhoneMasked" #suffix>
                    <el-button link type="danger" size="small" @click="clearContactPhone">清空</el-button>
                  </template>
                </el-input>
              </el-form-item>
            </div>
            <el-form-item label="主体地址" prop="address">
              <el-input v-model="form.address" placeholder="请输入详细经营地址" maxlength="255" clearable />
            </el-form-item>

            <div class="form-actions">
              <el-button type="primary" :loading="saving" @click="save">保存资料</el-button>
              <el-button :disabled="saving" @click="resetForm">重置</el-button>
              <span class="subtle">保存后如主体原为审核通过状态，将重新进入待审核</span>
            </div>
          </el-form>
        </div>
      </section>

      <section class="panel mt-16">
        <div class="panel-header">
          <div>
            <div class="panel-title">资质附件</div>
            <div class="panel-subtitle">支持图片与 PDF，最多保留 5 个；上传后由监管人员审核</div>
          </div>
        </div>
        <div class="panel-body">
          <FileUploader
            :files="qualificationFiles"
            label="资质附件"
            :max-count="5"
            :can-upload="can.editSubject"
            :can-delete="can.editSubject"
            :upload="uploadFile"
            :remove="removeFile"
            :download="downloadFile"
            hint="支持 jpg / jpeg / png / webp / pdf，图片不超过 5MB，PDF 不超过 10MB；上传会立即生效"
            @uploaded="load"
            @removed="load"
          />
        </div>
      </section>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { CircleCloseFilled, Refresh, WarningFilled } from '@element-plus/icons-vue'
import InfoTip from '@/components/InfoTip.vue'
import PageHeader from '@/components/PageHeader.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import FileUploader, { type UploadFileItem } from '@/components/FileUploader.vue'
import { subjectApi } from '@/api/subject'
import { resolveErrorMessage, showError } from '@/api/error'
import { SubjectAuditStatus, type Subject, type SubjectUpdateRequest } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { formatDateTime, copyText } from '@/utils/format'

const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()

const subject = ref<Subject | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const formRef = ref<FormInstance>()

const form = reactive<SubjectUpdateRequest>({
  name: '',
  licenseNo: '',
  address: '',
  contactPhone: '',
})

const licenseNoTouched = ref(false)
const contactPhoneTouched = ref(false)

const qualificationFiles = computed<UploadFileItem[]>(() =>
  (subject.value?.qualifications ?? []).map((item) => ({
    id: item.id,
    name: item.originalFileName,
    fileType: item.fileType,
    fileSize: item.fileSize,
    fileHashShort: item.fileHashShort,
    uploadedAt: item.uploadedAt,
    downloadUrl: item.downloadUrl,
  })),
)

const rules = computed<FormRules>(() => ({
  name: [
    { required: true, message: '请输入主体名称', trigger: 'submit' },
    { min: 2, max: 100, message: '主体名称长度需在 2~100 个字符之间', trigger: 'submit' },
  ],
  licenseNo: [
    {
      validator: (_rule, value: string, callback) => {
        if (String(value ?? '').length > 50) {
          callback(new Error('证照编号不能超过 50 个字符'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  contactPhone: [
    {
      validator: (_rule, value: string, callback) => {
        const text = String(value ?? '').trim()
        if (text && !/^[0-9+\-\s]{6,20}$/.test(text)) {
          callback(new Error('请输入 6~20 位的联系电话'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  address: [{ max: 255, message: '地址不能超过 255 个字符', trigger: 'submit' }],
}))

function fillForm(data: Subject): void {
  form.name = data.name
  form.licenseNo = ''
  form.contactPhone = ''
  form.address = data.address ?? ''
  licenseNoTouched.value = false
  contactPhoneTouched.value = false
}

// 明确清空证照编号，保存时以空字符串提交
function clearLicenseNo(): void {
  form.licenseNo = ''
  licenseNoTouched.value = true
  formRef.value?.clearValidate('licenseNo')
}

// 明确清空联系电话，保存时以空字符串提交
function clearContactPhone(): void {
  form.contactPhone = ''
  contactPhoneTouched.value = true
  formRef.value?.clearValidate('contactPhone')
}

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    subject.value = await subjectApi.mine()
    fillForm(subject.value)
    formRef.value?.clearValidate()
  } catch (err) {
    error.value = resolveErrorMessage(err, '主体档案加载失败')
  } finally {
    loading.value = false
  }
}

function resetForm(): void {
  if (subject.value) {
    fillForm(subject.value)
    formRef.value?.clearValidate()
  }
}

// 复制主体编号，便于授权批次参与方时直接提供给对方
async function copySubjectId(): Promise<void> {
  if (!subject.value) {
    return
  }
  const ok = await copyText(String(subject.value.id))
  ElMessage[ok ? 'success' : 'error'](ok ? '主体编号已复制' : '复制失败，请手动记录主体编号')
}

async function save(): Promise<void> {
  if (!formRef.value) {
    return
  }
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }

  saving.value = true
  try {
    const payload: SubjectUpdateRequest = {
      name: form.name.trim(),
      address: form.address?.trim() || undefined,
    }
    // 未触碰的敏感字段不提交，后端据此保留原值；明确清空才提交空字符串
    if (licenseNoTouched.value) {
      payload.licenseNo = form.licenseNo?.trim() ?? ''
    }
    if (contactPhoneTouched.value) {
      payload.contactPhone = form.contactPhone?.trim() ?? ''
    }

    await subjectApi.updateMine(payload)
    ElMessage.success('主体资料已保存，如原为审核通过状态将重新进入待审核')
    await load()
    void auth.refreshProfile()
  } catch (err) {
    showError(err, '主体资料保存失败')
  } finally {
    saving.value = false
  }
}

async function uploadFile(file: File): Promise<void> {
  await subjectApi.uploadQualifications([file])
}

async function removeFile(file: UploadFileItem): Promise<void> {
  await subjectApi.deleteQualification(Number(file.id))
}

async function downloadFile(file: UploadFileItem): Promise<void> {
  await subjectApi.downloadQualification(Number(file.id), file.name)
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.subject-hero {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 24px;
  flex-wrap: wrap;
  padding: 22px 24px;
  background:
    radial-gradient(circle at 92% 0%, rgba(37, 155, 140, 0.12), transparent 48%),
    #fff;
}

.subject-hero__main h2 {
  margin-top: 10px;
  font-size: 23px;
  font-weight: 700;
  color: var(--fs-ink);
}

.subject-hero__main p {
  margin-top: 2px;
  font-size: 12px;
  color: var(--fs-muted);
}

.subject-hero__meta {
  display: grid;
  grid-template-columns: repeat(2, minmax(130px, 1fr));
  gap: 10px 24px;
}

.subject-hero__meta div {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.subject-hero__meta span {
  font-size: 11px;
  color: var(--fs-muted);
}

.subject-hero__meta strong {
  font-size: 12.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.subject-hero__id {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 8px 0 0;
  font-size: 12px;
  color: var(--fs-muted);
}

.subject-hero__id strong {
  color: var(--fs-ink);
  font-weight: 600;
}

.mt-16 {
  margin-top: 16px;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 18px;
}

.form-actions {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  padding-top: 4px;
}

@media (max-width: 640px) {
  .form-grid {
    grid-template-columns: 1fr;
  }

  .subject-hero__meta {
    grid-template-columns: 1fr;
  }
}
</style>
