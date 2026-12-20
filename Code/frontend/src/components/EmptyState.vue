<template>
  <div class="empty-state">
    <div class="empty-state__icon">
      <el-icon :size="30"><component :is="icon" /></el-icon>
    </div>
    <h4 class="empty-state__title">{{ title }}</h4>
    <p v-if="description" class="empty-state__desc">{{ description }}</p>
    <div v-if="$slots.action" class="empty-state__action">
      <slot name="action" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { Box } from '@element-plus/icons-vue'
import type { Component } from 'vue'

withDefaults(
  defineProps<{
    title?: string
    description?: string
    icon?: Component
  }>(),
  {
    title: '暂无数据',
    description: '',
    icon: Box,
  },
)
</script>

<style scoped>
.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  text-align: center;
}

.empty-state__icon {
  width: 62px;
  height: 62px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  color: #7fa39d;
  background: linear-gradient(145deg, #f2f9f7, #e6f2ef);
  border: 1px solid #e0efeb;
  margin-bottom: 14px;
}

.empty-state__title {
  font-size: 15px;
  font-weight: 650;
  color: var(--fs-ink);
}

.empty-state__desc {
  margin-top: 6px;
  max-width: 420px;
  font-size: 13px;
  color: var(--fs-muted);
  line-height: 1.7;
}

.empty-state__action {
  margin-top: 16px;
}
</style>
