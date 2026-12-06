<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="上传检测报告" subtitle="检测机构为已获授权的批次上传报告。提交后报告写入哈希链，需监管核验后才会公开展示。">
      <template #actions>
        <el-button @click="router.push('/inspections')">
          <el-icon><ArrowLeft /></el-icon>
          返回报告列表
        </el-button>
      </template>
    </PageHeader>

    <section class="panel mt-16">
      <div class="panel-header">
        <div>
          <div class="panel-title">报告信息</div>
          <div class="panel-subtitle">带 * 为必填项；报告文件支持 jpg / jpeg / png / webp / pdf</div>
        </div>
        <InfoTip title="上传条件">
          检测机构必须先被批次归属主体授权为“检测机构”参与方，才能为该批次上传报告。报告编号全局唯一，检测时间不能晚于当前时间。
        </InfoTip>
      </div>
      <div class="panel-body">
        <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top">
          <el-form-item label="所属批次" prop="batchId">
            <BatchSelect v-model="form.batchId" placeholder="搜索已授权的批次" />
            <span class="subtle" style="margin-top: 4px; display: block">
              列表仅显示本机构已获授权参与的批次。
            </span>
          </el-form-item>

          <div class="form-grid">
            <el-form-item label="报告编号" prop="reportNo">
              <el-input v-model="form.reportNo" maxlength="50" placeholder="如：JC20261127001" clearable />
            </el-form-item>
            <el-form-item label="报告名称" prop="reportName">
              <el-input v-model="form.reportName" maxlength="100" placeholder="如：奶油生菜农残检测报告" clearable />
            </el-form-item>
          </div>

          <div class="form-grid">
            <el-form-item label="检测时间" prop="inspectedAt">
              <el-date-picker
                v-model="form.inspectedAt"
                type="datetime"
                value-format="YYYY-MM-DD HH:mm:ss"
                placeholder="选择检测时间"
                :disabled-date="disableFutureDate"
                class="w-full"
              />
            </el-form-item>
            <el-form-item label="检测结论" prop="conclusion">
              <el-radio-group v-model="form.conclusion">
                <el-radio :value="InspectionConclusion.Qualified">合格</el-radio>
                <el-radio :value="InspectionConclusion.Unqualified">不合格</el-radio>
              </el-radio-group>
            </el-form-item>
          </div>

          <el-form-item label="检测项目明细" prop="itemsJson">
            <JsonPayloadEditor v-model="form.itemsJson" @update:valid="itemsValid = $event" />
            <span class="subtle" style="margin-top: 4px; display: block">
              例如：{ "农药残留": "未检出", "重金属": "符合限量" }。该内容随报告一并存证。
            </span>
          </el-form-item>

          <el-form-item label="报告文件">
            <div class="file-upload-area">
              <el-upload
                ref="uploadRef"
                drag
                action="#"
                :auto-upload="false"
                :show-file-list="false"
                :limit="1"
                accept=".jpg,.jpeg,.png,.webp,.pdf"
                :on-change="handleFileChange"
                :disabled="submitting"
              >
                <el-icon class="file-upload-area__icon"><UploadFilled /></el-icon>
                <div class="file-upload-area__text">
                  将报告文件拖到此处，或<em>点击选择</em>
                </div>
                <template #tip>
                  <div class="file-upload-area__tip">图片不超过 5MB，PDF 不超过 10MB，仅支持白名单类型</div>
                </template>
              </el-upload>

              <div v-if="selectedFile" class="selected-file">
                <el-icon><Document /></el-icon>
                <div class="selected-file__meta">
                  <span>{{ selectedFile.name }}</span>
                  <span class="subtle">{{ formatFileSize(selectedFile.size) }}</span>
                </div>
                <el-button link type="danger" :disabled="submitting" @click="clearFile">移除</el-button>
              </div>
            </div>
          </el-form-item>

          <div v-if="submitError" class="alert-strip alert-strip--danger">
            <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
            <div class="alert-strip__body">{{ submitError }}</div>
          </div>

          <div v-if="uploadProgress > 0 && submitting" class="progress-row">
            <el-progress :percentage="uploadProgress" :stroke-width="6" />
            <span class="subtle">正在上传报告文件…</span>
          </div>

          <div class="form-actions">
            <el-button @click="router.push('/inspections')">取消</el-button>
            <el-button type="primary" :loading="submitting" @click="submit">提交报告并存证</el-button>
          </div>
        </el-form>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules, type UploadFile, type UploadInstance } from 'element-plus'
import { ArrowLeft, Document, UploadFilled, WarningFilled } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import JsonPayloadEditor from '@/components/JsonPayloadEditor.vue'
import { inspectionApi } from '@/api/inspection'
import { resolveErrorMessage, showError } from '@/api/error'
import { InspectionConclusion, type InspectionSubmitFields } from '@/api/types'
import { ACCEPTED_UPLOAD_EXTENSIONS } from '@/config'
import { formatFileSize } from '@/utils/format'
import { validatePayloadJson } from '@/utils/validate'

const router = useRouter()

const formRef = ref<FormInstance>()
const uploadRef = ref<UploadInstance>()
const selectedFile = ref<File | null>(null)
const itemsValid = ref(true)
const submitting = ref(false)
const submitError = ref('')
const uploadProgress = ref(0)

const form = reactive<{
  batchId?: number
  reportNo: string
  reportName: string
  inspectedAt: string
  conclusion?: InspectionConclusion
  itemsJson: string
}>({
  batchId: undefined,
  reportNo: '',
  reportName: '',
  inspectedAt: '',
  conclusion: undefined,
  itemsJson: '{}',
})

const rules: FormRules = {
  batchId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择批次'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  reportNo: [
    { required: true, message: '请输入报告编号', trigger: 'submit' },
    { min: 2, max: 50, message: '报告编号长度需在 2~50 个字符之间', trigger: 'submit' },
  ],
  reportName: [
    { required: true, message: '请输入报告名称', trigger: 'submit' },
    { min: 2, max: 100, message: '报告名称长度需在 2~100 个字符之间', trigger: 'submit' },
  ],
  inspectedAt: [
    { required: true, message: '请选择检测时间', trigger: 'submit' },
    {
      validator: (_rule, value, callback) => {
        if (value && new Date(String(value).replace(' ', 'T')).getTime() > Date.now()) {
          callback(new Error('检测时间不能晚于当前时间'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  conclusion: [{ required: true, message: '请选择检测结论', trigger: 'submit' }],
  itemsJson: [
    {
      validator: (_rule, value, callback) => {
        const message = validatePayloadJson(String(value ?? '{}'))
        if (message) {
          callback(new Error(message))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
}

const allowedExtensions = new Set(ACCEPTED_UPLOAD_EXTENSIONS)

function disableFutureDate(date: Date): boolean {
  return date.getTime() > Date.now()
}

function handleFileChange(uploadFile: UploadFile): void {
  const raw = uploadFile.raw
  if (!raw) {
    return
  }
  const index = raw.name.lastIndexOf('.')
  const extension = index >= 0 ? raw.name.slice(index).toLowerCase() : ''
  if (!allowedExtensions.has(extension)) {
    ElMessage.error('仅支持 jpg / jpeg / png / webp / pdf 文件')
    uploadRef.value?.clearFiles()
    return
  }
  const maxBytes = extension === '.pdf' ? 10 * 1024 * 1024 : 5 * 1024 * 1024
  if (raw.size > maxBytes) {
    ElMessage.error(`文件大小超出限制，最大 ${Math.floor(maxBytes / 1024 / 1024)}MB`)
    uploadRef.value?.clearFiles()
    return
  }
  selectedFile.value = raw
}

function clearFile(): void {
  selectedFile.value = null
  uploadRef.value?.clearFiles()
}

async function submit(): Promise<void> {
  if (!formRef.value) {
    return
  }
  submitError.value = ''
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }
  if (!itemsValid.value) {
    ElMessage.warning('检测项目 JSON 格式不正确')
    return
  }
  if (!selectedFile.value) {
    ElMessage.warning('请选择报告文件')
    return
  }
  if (!form.batchId || form.conclusion === undefined) {
    return
  }

  submitting.value = true
  uploadProgress.value = 0
  try {
    const local = form.inspectedAt.replace(' ', 'T')
    const fields: InspectionSubmitFields = {
      batchId: form.batchId,
      reportNo: form.reportNo.trim(),
      reportName: form.reportName.trim(),
      inspectedAt: new Date(local).toISOString(),
      conclusion: form.conclusion,
      itemsJson: form.itemsJson,
    }
    await inspectionApi.submit(fields, selectedFile.value, (percent) => {
      uploadProgress.value = percent
    })
    ElMessage.success('检测报告已提交并写入存证')
    await router.push('/inspections')
  } catch (err) {
    submitError.value = resolveErrorMessage(err, '报告提交失败')
    showError(err, submitError.value)
  } finally {
    submitting.value = false
    uploadProgress.value = 0
  }
}
</script>

<style scoped>
.mt-16 {
  margin-top: 16px;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

.file-upload-area {
  width: 100%;
}

.file-upload-area__icon {
  font-size: 38px;
  color: #93b7b0;
  margin-bottom: 6px;
}

.file-upload-area__text {
  font-size: 13px;
  color: var(--fs-muted);
}

.file-upload-area__text em {
  color: var(--fs-primary);
  font-style: normal;
  font-weight: 600;
}

.file-upload-area__tip {
  font-size: 11.5px;
  color: var(--fs-subtle);
  margin-top: 6px;
}

.file-upload-area :deep(.el-upload-dragger) {
  border-radius: 11px;
  border-color: var(--fs-border-strong);
  background: #fbfdfc;
  padding: 26px 16px;
}

.selected-file {
  margin-top: 10px;
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 10px 12px;
  border: 1px solid var(--fs-border);
  border-radius: 9px;
  background: #fff;
  color: var(--fs-primary);
}

.selected-file__meta {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.selected-file__meta span:first-child {
  font-size: 12.5px;
  color: var(--fs-ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.selected-file__meta .subtle {
  font-size: 11px;
}

.progress-row {
  margin-top: 14px;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.form-actions {
  margin-top: 18px;
  padding-top: 16px;
  border-top: 1px solid var(--fs-border);
  display: flex;
  gap: 10px;
  justify-content: flex-end;
  flex-wrap: wrap;
}

@media (max-width: 640px) {
  .form-grid {
    grid-template-columns: 1fr;
  }
}
</style>
