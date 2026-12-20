<template>
  <div class="error-state">
    <div class="error-state__icon">
      <el-icon :size="28"><WarningFilled /></el-icon>
    </div>
    <h4 class="error-state__title">{{ title }}</h4>
    <p class="error-state__message">{{ message }}</p>
    <div class="error-state__actions">
      <el-button v-if="retryable" type="primary" plain @click="$emit('retry')">
        <el-icon><Refresh /></el-icon>
        <span>重新加载</span>
      </el-button>
      <slot name="action" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { Refresh, WarningFilled } from '@element-plus/icons-vue'

withDefaults(
  defineProps<{
    title?: string
    message?: string
    retryable?: boolean
  }>(),
  {
    title: '加载失败',
    message: '数据暂时无法获取，请稍后重试',
    retryable: true,
  },
)

defineEmits<{ retry: [] }>()
</script>

<style scoped>
.error-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 44px 20px;
  text-align: center;
  border: 1px dashed #edcfc9;
  border-radius: var(--fs-radius);
  background: linear-gradient(180deg, #fffafa, #fff);
}

.error-state__icon {
  width: 56px;
  height: 56px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  color: var(--fs-danger);
  background: var(--fs-danger-soft);
  margin-bottom: 12px;
}

.error-state__title {
  font-size: 15px;
  font-weight: 650;
  color: var(--fs-ink);
}

.error-state__message {
  margin-top: 6px;
  max-width: 460px;
  color: var(--fs-muted);
  font-size: 13px;
  line-height: 1.7;
  word-break: break-word;
}

.error-state__actions {
  margin-top: 16px;
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  justify-content: center;
}
</style>
