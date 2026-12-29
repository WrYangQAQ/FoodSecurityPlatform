<template>
  <div class="chart-panel" :style="{ height }">
    <div ref="chartEl" class="chart-panel__canvas" />
    <div v-if="empty" class="chart-panel__empty">
      <el-icon :size="26"><DataAnalysis /></el-icon>
      <span>{{ emptyText }}</span>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import * as echarts from 'echarts'
import type { EChartsOption } from 'echarts'
import { DataAnalysis } from '@element-plus/icons-vue'

const props = withDefaults(
  defineProps<{
    option: EChartsOption
    height?: string
    empty?: boolean
    emptyText?: string
  }>(),
  {
    height: '300px',
    empty: false,
    emptyText: '暂无统计数据',
  },
)

const chartEl = ref<HTMLDivElement | null>(null)
let chart: echarts.ECharts | null = null
let observer: ResizeObserver | null = null

function render(): void {
  if (!chartEl.value) {
    return
  }
  if (!chart) {
    chart = echarts.init(chartEl.value, undefined, { renderer: 'canvas' })
  }
  chart.setOption(props.option, true)
  chart.resize()
}

onMounted(() => {
  render()
  if (chartEl.value && typeof ResizeObserver !== 'undefined') {
    observer = new ResizeObserver(() => chart?.resize())
    observer.observe(chartEl.value)
  }
})

watch(
  () => props.option,
  () => render(),
  { deep: true },
)

watch(
  () => props.empty,
  () => {
    if (!props.empty) {
      render()
    }
  },
)

onBeforeUnmount(() => {
  observer?.disconnect()
  observer = null
  chart?.dispose()
  chart = null
})
</script>

<style scoped>
.chart-panel {
  position: relative;
  width: 100%;
}

.chart-panel__canvas {
  width: 100%;
  height: 100%;
}

.chart-panel__empty {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 8px;
  color: var(--fs-subtle);
  font-size: 13px;
  background: rgba(255, 255, 255, 0.86);
  backdrop-filter: blur(2px);
}
</style>
