<template>
  <el-dialog
    :model-value="modelValue"
    :title="title"
    width="420px"
    align-center
    append-to-body
    @update:model-value="handleVisible"
    @opened="render"
  >
    <div class="qr-dialog">
      <div v-if="loading" class="qr-dialog__placeholder skeleton-block" />
      <img v-else-if="dataUrl" :src="dataUrl" class="qr-dialog__image" alt="溯源码二维码" />
      <div v-else class="qr-dialog__placeholder qr-dialog__placeholder--error">
        <el-icon><WarningFilled /></el-icon>
        <span>{{ errorText || '二维码生成失败' }}</span>
      </div>

      <div class="qr-dialog__meta">
        <div class="qr-dialog__code mono">{{ code || '—' }}</div>
        <p v-if="subtitle" class="qr-dialog__subtitle">{{ subtitle }}</p>
      </div>

      <div class="qr-dialog__content">
        <span class="qr-dialog__content-label">二维码内容</span>
        <span class="qr-dialog__content-value">{{ content }}</span>
        <p class="qr-dialog__hint">请确认该地址在消费者手机上可访问；localhost 仅限本机调试。</p>
      </div>
    </div>

    <template #footer>
      <el-button @click="copyContent">
        <el-icon><CopyDocument /></el-icon>
        <span>复制内容</span>
      </el-button>
      <el-button type="primary" :disabled="!dataUrl" @click="downloadQr">
        <el-icon><Download /></el-icon>
        <span>下载二维码</span>
      </el-button>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import QRCode from 'qrcode'
import { ElMessage } from 'element-plus'
import { CopyDocument, Download, WarningFilled } from '@element-plus/icons-vue'
import { copyText } from '@/utils/format'

const props = withDefaults(
  defineProps<{
    modelValue: boolean
    content: string
    code?: string
    title?: string
    subtitle?: string
    fileName?: string
  }>(),
  {
    code: '',
    title: '溯源码二维码',
    subtitle: '',
    fileName: '',
  },
)

const emit = defineEmits<{ 'update:modelValue': [value: boolean] }>()

const dataUrl = ref('')
const loading = ref(false)
const errorText = ref('')

async function render(): Promise<void> {
  if (!props.content) {
    dataUrl.value = ''
    errorText.value = '二维码内容为空，无法生成'
    return
  }

  loading.value = true
  errorText.value = ''
  try {
    dataUrl.value = await QRCode.toDataURL(props.content, {
      width: 320,
      margin: 2,
      errorCorrectionLevel: 'M',
      color: { dark: '#0c3b35', light: '#ffffff' },
    })
  } catch {
    dataUrl.value = ''
    errorText.value = '二维码生成失败，请检查内容格式'
  } finally {
    loading.value = false
  }
}

watch(
  () => props.modelValue,
  (visible) => {
    if (visible) {
      void render()
    }
  },
)

function handleVisible(value: boolean): void {
  emit('update:modelValue', value)
}

async function copyContent(): Promise<void> {
  const ok = await copyText(props.content)
  ElMessage[ok ? 'success' : 'error'](ok ? '二维码内容已复制' : '复制失败，请手动选择内容复制')
}

function downloadQr(): void {
  if (!dataUrl.value) {
    return
  }
  const anchor = document.createElement('a')
  anchor.href = dataUrl.value
  anchor.download = props.fileName || `trace-qr-${props.code || 'code'}.png`
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
}
</script>

<style scoped>
.qr-dialog {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  padding: 4px 0 10px;
}

.qr-dialog__image {
  width: 260px;
  height: 260px;
  border-radius: 12px;
  border: 1px solid var(--fs-border);
  background: #fff;
  padding: 8px;
}

.qr-dialog__placeholder {
  width: 260px;
  height: 260px;
  border-radius: 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  align-items: center;
  justify-content: center;
  color: var(--fs-muted);
  font-size: 13px;
}

.qr-dialog__placeholder--error {
  background: #fffafa;
  border: 1px dashed #f0d2cc;
  color: var(--fs-danger);
}

.qr-dialog__meta {
  text-align: center;
}

.qr-dialog__code {
  font-size: 16px;
  font-weight: 650;
  letter-spacing: 0.6px;
  color: var(--fs-ink);
}

.qr-dialog__subtitle {
  margin-top: 4px;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.qr-dialog__content {
  width: 100%;
  padding: 10px 12px;
  background: #f7fbfa;
  border: 1px solid var(--fs-border);
  border-radius: 8px;
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.qr-dialog__content-label {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.qr-dialog__content-value {
  font-family: var(--fs-mono);
  font-size: 11.5px;
  color: #3c5752;
  word-break: break-all;
}

.qr-dialog__hint {
  margin: 4px 0 0;
  font-size: 11.5px;
  line-height: 1.5;
  color: var(--fs-muted);
}
</style>
