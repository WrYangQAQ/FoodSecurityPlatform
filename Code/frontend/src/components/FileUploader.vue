<template>
  <div class="file-uploader">
    <div class="file-uploader__header">
      <div class="file-uploader__title">
        <span>{{ label }}</span>
        <span class="file-uploader__count">{{ files.length }} / {{ maxCount }}</span>
      </div>
      <el-upload
        v-if="canUpload && files.length < maxCount && !disabled"
        action="#"
        :accept="accept"
        :multiple="multiple"
        :show-file-list="false"
        :http-request="handleRequest"
        :disabled="uploading"
      >
        <el-button type="primary" plain :loading="uploading" :icon="UploadFilled">
          {{ uploading ? '上传中…' : uploadText }}
        </el-button>
      </el-upload>
    </div>

    <p class="file-uploader__hint">{{ hint }}</p>

    <el-progress v-if="uploading" :percentage="progress" :stroke-width="4" :show-text="false" class="mb-10" />

    <div v-if="files.length === 0" class="file-uploader__empty">
      <el-icon><FolderOpened /></el-icon>
      <span>暂无附件</span>
    </div>

    <ul v-else class="file-uploader__list">
      <li v-for="file in files" :key="file.id" class="file-uploader__item">
        <div class="file-uploader__file-icon" :class="{ 'is-pdf': isPdf(file) }">
          <el-icon :size="18">
            <Document v-if="isPdf(file)" />
            <Picture v-else />
          </el-icon>
        </div>
        <div class="file-uploader__meta">
          <div class="file-uploader__name" :title="file.name">{{ file.name }}</div>
          <div class="file-uploader__sub">
            <span>{{ (file.fileType || '').replace('.', '').toUpperCase() || '文件' }}</span>
            <span v-if="file.fileSize !== undefined">{{ formatFileSize(file.fileSize) }}</span>
            <span v-if="file.uploadedAt">{{ formatDateTime(file.uploadedAt) }}</span>
            <span v-if="showHash && file.fileHashShort" class="mono">摘要 {{ file.fileHashShort }}</span>
          </div>
        </div>
        <div class="file-uploader__actions">
          <el-button
            v-if="canDownload && download"
            link
            type="primary"
            :loading="downloadingId === file.id"
            @click="handleDownload(file)"
          >
            下载
          </el-button>
          <el-button
            v-if="canDelete && remove && !disabled"
            link
            type="danger"
            :loading="deletingId === file.id"
            @click="handleRemove(file)"
          >
            删除
          </el-button>
        </div>
      </li>
    </ul>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { ElMessage, type UploadRequestOptions } from 'element-plus'
import { Document, FolderOpened, Picture, UploadFilled } from '@element-plus/icons-vue'
import { ACCEPTED_UPLOAD_EXTENSIONS } from '@/config'
import { showError } from '@/api/error'
import { formatDateTime, formatFileSize } from '@/utils/format'
import { useConfirm } from '@/composables/useConfirm'

export interface UploadFileItem {
  id: number | string
  name: string
  fileType?: string
  fileSize?: number
  fileHashShort?: string
  uploadedAt?: string
  downloadUrl?: string
}

const props = withDefaults(
  defineProps<{
    files: UploadFileItem[]
    label?: string
    accept?: string
    maxCount?: number
    maxSizeMb?: number
    multiple?: boolean
    disabled?: boolean
    canUpload?: boolean
    canDelete?: boolean
    canDownload?: boolean
    showHash?: boolean
    uploadText?: string
    hint?: string
    upload?: (file: File, onProgress: (percent: number) => void) => Promise<void>
    remove?: (file: UploadFileItem) => Promise<void> | void
    download?: (file: UploadFileItem) => Promise<void> | void
  }>(),
  {
    label: '附件',
    accept: ACCEPTED_UPLOAD_EXTENSIONS.join(','),
    maxCount: 5,
    maxSizeMb: 10,
    multiple: true,
    disabled: false,
    canUpload: true,
    canDelete: true,
    canDownload: true,
    showHash: true,
    uploadText: '选择文件',
    hint: '支持 jpg / jpeg / png / webp / pdf，图片不超过 5MB，PDF 不超过 10MB',
  },
)

const emit = defineEmits<{ uploaded: []; removed: [id: number | string] }>()

const { confirm } = useConfirm()
const uploading = ref(false)
const progress = ref(0)
const inFlight = ref(0)
const downloadingId = ref<number | string | null>(null)
const deletingId = ref<number | string | null>(null)

const allowedExtensions = new Set(ACCEPTED_UPLOAD_EXTENSIONS)

function extensionOf(name: string): string {
  const index = name.lastIndexOf('.')
  return index >= 0 ? name.slice(index).toLowerCase() : ''
}

function isPdf(file: UploadFileItem): boolean {
  return (file.fileType || extensionOf(file.name)) === '.pdf'
}

async function handleRequest(options: UploadRequestOptions): Promise<void> {
  const file = options.file
  if (!props.upload) {
    ElMessage.warning('未配置上传处理逻辑')
    options.onError?.(new Error('未配置上传处理逻辑') as never)
    return
  }

  const extension = extensionOf(file.name)
  if (!allowedExtensions.has(extension)) {
    ElMessage.error('仅支持 jpg / jpeg / png / webp / pdf 文件')
    options.onError?.(new Error('文件类型不支持') as never)
    return
  }

  const maxBytes = extension === '.pdf' ? props.maxSizeMb * 1024 * 1024 : 5 * 1024 * 1024
  if (file.size > maxBytes) {
    ElMessage.error(`文件大小超出限制，最大 ${Math.floor(maxBytes / 1024 / 1024)}MB`)
    options.onError?.(new Error('文件过大') as never)
    return
  }

  if (props.files.length + inFlight.value >= props.maxCount) {
    ElMessage.warning(`最多保留 ${props.maxCount} 个附件`)
    options.onError?.(new Error('超出附件数量') as never)
    return
  }

  inFlight.value += 1
  uploading.value = true
  progress.value = 0
  try {
    await props.upload(file, (percent) => {
      progress.value = percent
    })
    ElMessage.success('上传成功')
    options.onSuccess?.({})
    emit('uploaded')
  } catch (error) {
    options.onError?.((error instanceof Error ? error : new Error('上传失败')) as never)
    showError(error, '附件上传失败')
  } finally {
    inFlight.value = Math.max(0, inFlight.value - 1)
    progress.value = 0
    if (inFlight.value === 0) {
      uploading.value = false
    }
  }
}

async function handleRemove(file: UploadFileItem): Promise<void> {
  if (!props.remove) {
    return
  }
  const approved = await confirm({
    title: '删除附件',
    message: `确认删除附件「${file.name}」？删除后不可恢复。`,
    confirmText: '删除',
  })
  if (!approved) {
    return
  }

  deletingId.value = file.id
  try {
    await props.remove(file)
    ElMessage.success('附件已删除')
    emit('removed', file.id)
  } catch (error) {
    showError(error, '附件删除失败')
  } finally {
    deletingId.value = null
  }
}

async function handleDownload(file: UploadFileItem): Promise<void> {
  if (!props.download) {
    return
  }
  downloadingId.value = file.id
  try {
    await props.download(file)
  } catch (error) {
    showError(error, '附件下载失败')
  } finally {
    downloadingId.value = null
  }
}
</script>

<style scoped>
.file-uploader {
  border: 1px dashed var(--fs-border-strong);
  border-radius: var(--fs-radius-sm);
  padding: 14px 16px;
  background: #fbfdfc;
}

.file-uploader__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.file-uploader__title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-weight: 600;
  color: var(--fs-ink);
  font-size: 13.5px;
}

.file-uploader__count {
  font-weight: 500;
  font-size: 12px;
  color: var(--fs-muted);
}

.file-uploader__hint {
  margin-top: 6px;
  font-size: 12px;
  color: var(--fs-subtle);
}

.file-uploader__empty {
  display: flex;
  align-items: center;
  gap: 6px;
  color: var(--fs-subtle);
  font-size: 13px;
  padding: 14px 2px 4px;
}

.file-uploader__list {
  list-style: none;
  margin: 10px 0 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.file-uploader__item {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 9px 10px;
  background: #fff;
  border: 1px solid var(--fs-border);
  border-radius: 8px;
}

.file-uploader__file-icon {
  flex: 0 0 auto;
  width: 34px;
  height: 34px;
  border-radius: 8px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
}

.file-uploader__file-icon.is-pdf {
  background: #fdf1ee;
  color: #b4552e;
}

.file-uploader__meta {
  flex: 1;
  min-width: 0;
}

.file-uploader__name {
  font-size: 13px;
  color: var(--fs-ink);
  font-weight: 500;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.file-uploader__sub {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-muted);
  margin-top: 2px;
}

.file-uploader__actions {
  display: flex;
  align-items: center;
  gap: 2px;
  flex: 0 0 auto;
}

.mb-10 {
  margin: 8px 0;
}
</style>
