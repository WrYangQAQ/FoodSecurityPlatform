<template>
  <el-dialog
    :model-value="modelValue"
    :title="title"
    width="440px"
    align-center
    append-to-body
    @update:model-value="handleVisible"
  >
    <div class="confirm-dialog__body">
      <div class="confirm-dialog__icon" :class="`confirm-dialog__icon--${tone}`">
        <el-icon :size="22"><component :is="danger ? WarningFilled : InfoFilled" /></el-icon>
      </div>
      <div class="confirm-dialog__content">
        <p class="confirm-dialog__message">{{ message }}</p>
        <slot />
      </div>
    </div>
    <template #footer>
      <el-button :disabled="loading" @click="close">{{ cancelText }}</el-button>
      <el-button :type="danger ? 'danger' : 'primary'" :loading="loading" @click="$emit('confirm')">
        {{ confirmText }}
      </el-button>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { InfoFilled, WarningFilled } from '@element-plus/icons-vue'
import type { Component } from 'vue'

const props = withDefaults(
  defineProps<{
    modelValue: boolean
    title?: string
    message: string
    confirmText?: string
    cancelText?: string
    loading?: boolean
    danger?: boolean
    icon?: Component
  }>(),
  {
    title: '操作确认',
    confirmText: '确认',
    cancelText: '取消',
    loading: false,
    danger: true,
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: boolean]
  confirm: []
}>()

const tone = computed(() => (props.danger ? 'danger' : 'info'))

function handleVisible(value: boolean): void {
  emit('update:modelValue', value)
}

function close(): void {
  emit('update:modelValue', false)
}
</script>

<style scoped>
.confirm-dialog__body {
  display: flex;
  gap: 14px;
  align-items: flex-start;
  padding: 4px 0 8px;
}

.confirm-dialog__icon {
  flex: 0 0 auto;
  width: 42px;
  height: 42px;
  border-radius: 50%;
  display: grid;
  place-items: center;
}

.confirm-dialog__icon--danger {
  color: var(--fs-danger);
  background: var(--fs-danger-soft);
}

.confirm-dialog__icon--info {
  color: var(--fs-primary);
  background: var(--fs-primary-050);
}

.confirm-dialog__message {
  color: var(--fs-text);
  font-size: 14px;
  line-height: 1.7;
  padding-top: 2px;
}
</style>
