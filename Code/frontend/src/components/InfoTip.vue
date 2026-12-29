<template>
  <span class="info-tip">
    <el-tooltip :content="tooltip" placement="top">
      <el-button
        class="info-tip__button"
        type="warning"
        plain
        circle
        :aria-label="tooltip"
        @click="visible = true"
      >
        <el-icon><InfoFilled /></el-icon>
      </el-button>
    </el-tooltip>

    <el-dialog
      v-model="visible"
      :title="title"
      width="480px"
      align-center
      append-to-body
      class="info-tip-dialog"
    >
      <div class="info-tip__body">
        <slot />
      </div>
    </el-dialog>
  </span>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { InfoFilled } from '@element-plus/icons-vue'

withDefaults(
  defineProps<{
    title?: string
    tooltip?: string
  }>(),
  {
    title: '提示',
    tooltip: '查看提示',
  },
)

const visible = ref(false)
</script>

<style scoped>
.info-tip {
  display: inline-flex;
  align-items: center;
  vertical-align: middle;
}

.info-tip__button {
  --el-button-text-color: var(--el-color-warning);
  --el-button-border-color: #f0d79a;
  --el-button-bg-color: #fff8e6;
  --el-button-hover-text-color: #b88230;
  --el-button-hover-border-color: #e6a23c;
  --el-button-hover-bg-color: #fdf1d8;
}

.info-tip__body {
  color: var(--fs-text);
  font-size: 13.5px;
  line-height: 1.8;
}
</style>
