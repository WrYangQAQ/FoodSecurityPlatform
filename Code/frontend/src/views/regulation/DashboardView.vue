<template>
  <div class="fs-page dashboard">
    <PageHeader
      title="监管驾驶舱"
      subtitle="查看平台批次、主体、溯源查询与召回等关键指标。"
    >
      <template #actions>
        <span class="dashboard-updated subtle">
          <el-icon><Refresh /></el-icon>
          {{ dashboard ? formatDateTime(dashboard.generatedAt) : '—' }}
        </span>
        <el-tooltip content="刷新" placement="top">
          <el-button :loading="loading" @click="loadAll" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <ErrorState v-if="error" :message="error" @retry="loadAll" />

    <template v-else>
      <div v-if="loading && !dashboard" class="metric-grid">
        <div v-for="index in 8" :key="index" class="metric-card">
          <div class="skeleton-block" style="height: 12px; width: 46%" />
          <div class="skeleton-block" style="height: 26px; width: 60%; margin-top: 12px" />
        </div>
      </div>

      <template v-else-if="dashboard">
        <div class="metric-grid">
          <div
            v-for="metric in metrics"
            :key="metric.label"
            class="metric-card"
            :class="[metric.tone ? `metric-card--${metric.tone}` : '', { 'is-clickable': metric.to }]"
            @click="metric.to && router.push(metric.to)"
          >
            <div class="metric-card__label">
              <el-icon><component :is="metric.icon" /></el-icon>
              {{ metric.label }}
            </div>
            <div class="metric-card__value">
              {{ metric.value }}<span v-if="metric.unit" class="metric-card__unit">{{ metric.unit }}</span>
            </div>
            <div class="metric-card__hint">{{ metric.hint }}</div>
          </div>
        </div>

        <div class="dashboard-alerts mt-18">
          <button type="button" class="alert-chip alert-chip--warning" @click="router.push('/subjects/audit')">
            <el-icon><Stamp /></el-icon>
            <span>待审核主体</span>
            <strong>{{ dashboard.pendingSubjectCount }}</strong>
          </button>
          <button type="button" class="alert-chip alert-chip--primary" @click="router.push('/inspections')">
            <el-icon><DocumentChecked /></el-icon>
            <span>待核验报告</span>
            <strong>{{ dashboard.pendingInspectionCount }}</strong>
          </button>
          <button type="button" class="alert-chip alert-chip--danger" @click="router.push('/recalls')">
            <el-icon><Warning /></el-icon>
            <span>进行中召回</span>
            <strong>{{ dashboard.activeRecallCount }}</strong>
          </button>
          <div class="alert-chip alert-chip--success">
            <el-icon><CircleCheck /></el-icon>
            <span>检测合格率</span>
            <strong>{{ formatPercent(dashboard.qualifiedRate) }}</strong>
          </div>
        </div>

        <div class="chart-grid mt-18">
          <section class="panel chart-card">
            <div class="panel-header">
              <div>
                <div class="panel-title">扫码查询趋势</div>
                <div class="panel-subtitle">近 14 天每日公开溯源查询次数</div>
              </div>
              <span class="total-badge">{{ totalQueries }} 次</span>
            </div>
            <div class="panel-body">
              <ChartPanel :option="queryTrendOption" height="278px" :empty="queryTrend.length === 0" />
            </div>
          </section>

          <section class="panel chart-card">
            <div class="panel-header">
              <div>
                <div class="panel-title">批次登记趋势</div>
                <div class="panel-subtitle">近 14 天每日新增批次数量</div>
              </div>
              <span class="total-badge">{{ totalBatches }} 个</span>
            </div>
            <div class="panel-body">
              <ChartPanel :option="batchTrendOption" height="278px" :empty="batchTrend.length === 0" />
            </div>
          </section>

          <section class="panel chart-card">
            <div class="panel-header">
              <div>
                <div class="panel-title">分类批次分布</div>
                <div class="panel-subtitle">按产品分类统计批次数</div>
              </div>
            </div>
            <div class="panel-body">
              <ChartPanel :option="categoryOption" height="300px" :empty="categories.length === 0" />
            </div>
          </section>

          <section class="panel chart-card">
            <div class="panel-header">
              <div>
                <div class="panel-title">主体活跃度排行</div>
                <div class="panel-subtitle">按录入环节数量排序 Top 10</div>
              </div>
            </div>
            <div class="panel-body">
              <ChartPanel :option="subjectOption" height="300px" :empty="subjects.length === 0" />
            </div>
          </section>
        </div>

        <section class="panel mt-18">
          <div class="panel-header">
            <div>
              <div class="panel-title">主体活跃度明细</div>
              <div class="panel-subtitle">环节录入数量、涉及批次数与最近活跃时间</div>
            </div>
          </div>
          <div class="panel-body">
            <EmptyState
              v-if="subjects.length === 0"
              title="暂无主体活跃数据"
              description="主体录入环节后即可在此查看排名。"
            />
            <el-table v-else :data="subjects" size="small">
              <el-table-column type="index" label="#" width="52" align="center" />
              <el-table-column prop="subjectName" label="主体名称" min-width="200" />
              <el-table-column prop="subjectTypeText" label="主体类型" width="110">
                <template #default="{ row }">
                  <StatusTag kind="subjectType" :value="row.subjectType" :text="row.subjectTypeText" />
                </template>
              </el-table-column>
              <el-table-column prop="stageCount" label="录入环节数" width="110" align="right" />
              <el-table-column prop="batchCount" label="涉及批次" width="100" align="right" />
              <el-table-column label="最近活跃" width="170">
                <template #default="{ row }">
                  <span class="subtle">{{ row.lastActiveAt ? formatDateTime(row.lastActiveAt) : '暂无记录' }}</span>
                </template>
              </el-table-column>
            </el-table>
          </div>
        </section>
      </template>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import type { EChartsOption } from 'echarts'
import {
  Box,
  CircleCheck,
  Collection,
  Connection,
  DataLine,
  DocumentChecked,
  Goods,
  OfficeBuilding,
  Refresh,
  Stamp,
  TrendCharts,
  Warning,
} from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import StatusTag from '@/components/StatusTag.vue'
import ChartPanel from '@/components/ChartPanel.vue'
import { statisticsApi } from '@/api/statistics'
import { resolveErrorMessage } from '@/api/error'
import type {
  CategoryDistribution,
  Dashboard,
  SubjectActivity,
  TrendPoint,
} from '@/api/types'
import { formatDateTime, formatPercent } from '@/utils/format'
import { usePermission } from '@/composables/usePermission'

const router = useRouter()
const { can } = usePermission()

const dashboard = ref<Dashboard | null>(null)
const queryTrend = ref<TrendPoint[]>([])
const batchTrend = ref<TrendPoint[]>([])
const categories = ref<CategoryDistribution[]>([])
const subjects = ref<SubjectActivity[]>([])

const loading = ref(false)
const error = ref('')

const totalQueries = computed(() => queryTrend.value.reduce((sum, item) => sum + item.count, 0))
const totalBatches = computed(() => batchTrend.value.reduce((sum, item) => sum + item.count, 0))

const metrics = computed(() => {
  const data = dashboard.value
  if (!data) {
    return []
  }
  return [
    { label: '批次总数', value: data.batchCount, unit: '个', hint: '含全部状态批次', icon: Box, to: '/batches' },
    { label: '产品档案', value: data.productCount, unit: '个', hint: '已登记产品', icon: Goods, to: can.value.manageProducts ? '/products/manage' : '/products' },
    { label: '主体总数', value: data.subjectCount, unit: '家', hint: '农户 / 企业 / 检测机构', icon: OfficeBuilding, to: '/subjects/audit' },
    {
      label: '待审核主体',
      value: data.pendingSubjectCount,
      unit: '家',
      hint: '需监管审核资质',
      icon: Stamp,
      tone: 'warning',
      to: '/subjects/audit',
    },
    { label: '环节记录', value: data.stageRecordCount, unit: '条', hint: '已采集环节总数', icon: Collection, to: '/batches' },
    { label: '哈希链存证', value: data.chainRecordCount, unit: '条', hint: '全部业务存证', icon: Connection, to: '/chain' },
    { label: '累计查询', value: data.queryCount, unit: '次', hint: '公开扫码查询', icon: DataLine, to: '/query-records' },
    { label: '今日查询', value: data.todayQueryCount, unit: '次', hint: '当日 0 点起', icon: TrendCharts, to: '/query-records' },
    {
      label: '进行中召回',
      value: data.activeRecallCount,
      unit: '单',
      hint: '需持续跟进',
      icon: Warning,
      tone: data.activeRecallCount > 0 ? 'danger' : undefined,
      to: '/recalls',
    },
    { label: '检测报告', value: data.inspectionCount, unit: '份', hint: '全部检测报告', icon: DocumentChecked, to: '/inspections' },
    {
      label: '待核验报告',
      value: data.pendingInspectionCount,
      unit: '份',
      hint: '等待监管核验',
      icon: CircleCheck,
      tone: data.pendingInspectionCount > 0 ? 'warning' : undefined,
      to: '/inspections',
    },
    {
      label: '检测合格率',
      value: formatPercent(data.qualifiedRate),
      unit: '',
      hint: '合格报告 / 全部报告',
      icon: CircleCheck,
      tone: 'success',
      to: '/inspections',
    },
  ]
})

const chartBase = {
  textStyle: { fontFamily: 'Inter, "Noto Sans SC", "Microsoft YaHei", sans-serif', color: '#4a615c' },
  tooltip: {
    backgroundColor: 'rgba(9, 41, 37, 0.92)',
    borderWidth: 0,
    textStyle: { color: '#eaf8f4', fontSize: 12 },
  },
}

const queryTrendOption = computed<EChartsOption>(() => ({
  ...chartBase,
  tooltip: { ...chartBase.tooltip, trigger: 'axis' },
  grid: { left: 44, right: 18, top: 24, bottom: 34 },
  xAxis: {
    type: 'category',
    boundaryGap: false,
    data: queryTrend.value.map((item) => item.date.slice(5)),
    axisLine: { lineStyle: { color: '#dfe9e6' } },
    axisTick: { show: false },
    axisLabel: { color: '#7b918c', fontSize: 10.5 },
  },
  yAxis: {
    type: 'value',
    minInterval: 1,
    splitLine: { lineStyle: { color: '#eef5f3' } },
    axisLabel: { color: '#7b918c', fontSize: 10.5 },
  },
  series: [
    {
      name: '查询次数',
      type: 'line',
      smooth: true,
      symbol: 'circle',
      symbolSize: 6,
      data: queryTrend.value.map((item) => item.count),
      itemStyle: { color: '#0e766e', borderColor: '#fff', borderWidth: 1.5 },
      lineStyle: { width: 2.2, color: '#0e766e' },
      areaStyle: {
        color: {
          type: 'linear',
          x: 0,
          y: 0,
          x2: 0,
          y2: 1,
          colorStops: [
            { offset: 0, color: 'rgba(14, 118, 110, 0.24)' },
            { offset: 1, color: 'rgba(14, 118, 110, 0.01)' },
          ],
        },
      },
    },
  ],
}))

const batchTrendOption = computed<EChartsOption>(() => ({
  ...chartBase,
  tooltip: { ...chartBase.tooltip, trigger: 'axis' },
  grid: { left: 44, right: 18, top: 24, bottom: 34 },
  xAxis: {
    type: 'category',
    data: batchTrend.value.map((item) => item.date.slice(5)),
    axisLine: { lineStyle: { color: '#dfe9e6' } },
    axisTick: { show: false },
    axisLabel: { color: '#7b918c', fontSize: 10.5 },
  },
  yAxis: {
    type: 'value',
    minInterval: 1,
    splitLine: { lineStyle: { color: '#eef5f3' } },
    axisLabel: { color: '#7b918c', fontSize: 10.5 },
  },
  series: [
    {
      name: '新增批次',
      type: 'bar',
      barWidth: 12,
      data: batchTrend.value.map((item) => item.count),
      itemStyle: {
        borderRadius: [4, 4, 0, 0],
        color: {
          type: 'linear',
          x: 0,
          y: 0,
          x2: 0,
          y2: 1,
          colorStops: [
            { offset: 0, color: '#2f9e8d' },
            { offset: 1, color: '#0b5f58' },
          ],
        },
      },
    },
  ],
}))

const categoryOption = computed<EChartsOption>(() => ({
  ...chartBase,
  tooltip: { ...chartBase.tooltip, trigger: 'item' },
  legend: {
    bottom: 0,
    icon: 'circle',
    itemWidth: 8,
    itemHeight: 8,
    textStyle: { color: '#6f8580', fontSize: 11 },
  },
  series: [
    {
      name: '批次数',
      type: 'pie',
      radius: ['46%', '68%'],
      center: ['50%', '44%'],
      avoidLabelOverlap: true,
      itemStyle: { borderColor: '#fff', borderWidth: 2, borderRadius: 4 },
      label: { show: false },
      emphasis: { label: { show: true, fontSize: 15, fontWeight: 'bold', color: '#102a27' } },
      data: categories.value.map((item) => ({ name: item.categoryName, value: item.batchCount })),
      color: ['#0e766e', '#3f9f92', '#74bfb2', '#a8d8ce', '#c8a35a', '#d78668', '#7d97b8'],
    },
  ],
}))

const subjectOption = computed<EChartsOption>(() => {
  const sorted = subjects.value.slice().sort((a, b) => a.stageCount - b.stageCount)
  return {
    ...chartBase,
    tooltip: { ...chartBase.tooltip, trigger: 'axis', axisPointer: { type: 'shadow' } },
    grid: { left: 8, right: 42, top: 16, bottom: 16, containLabel: true },
    xAxis: {
      type: 'value',
      minInterval: 1,
      splitLine: { lineStyle: { color: '#eef5f3' } },
      axisLabel: { color: '#7b918c', fontSize: 10.5 },
    },
    yAxis: {
      type: 'category',
      data: sorted.map((item) => item.subjectName),
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel: { color: '#4a615c', fontSize: 11, width: 130, overflow: 'truncate' },
    },
    series: [
      {
        name: '录入环节数',
        type: 'bar',
        barWidth: 10,
        data: sorted.map((item) => item.stageCount),
        itemStyle: { borderRadius: [0, 4, 4, 0], color: '#3f9f92' },
        label: { show: true, position: 'right', color: '#6f8580', fontSize: 10 },
      },
    ],
  }
})

async function loadAll(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    const [dashboardData, queryData, batchData, categoryData, subjectData] = await Promise.all([
      statisticsApi.dashboard(),
      statisticsApi.queryTrend(14),
      statisticsApi.batchTrend(14),
      statisticsApi.categories(),
      statisticsApi.subjects(10),
    ])
    dashboard.value = dashboardData
    queryTrend.value = queryData
    batchTrend.value = batchData
    categories.value = categoryData
    subjects.value = subjectData
  } catch (err) {
    error.value = resolveErrorMessage(err, '驾驶舱数据加载失败')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void loadAll()
})
</script>

<style scoped>
.dashboard-updated {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  font-size: 11.5px;
}

.metric-card.is-clickable {
  cursor: pointer;
}

.dashboard-alerts {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.alert-chip {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 9px 14px;
  border-radius: 9px;
  border: 1px solid var(--fs-border);
  background: #fff;
  font-size: 12.5px;
  color: var(--fs-text);
  cursor: default;
}

button.alert-chip {
  cursor: pointer;
  transition: border-color 0.16s ease, background 0.16s ease;
}

button.alert-chip:hover {
  border-color: #bcdcd6;
  background: #fbfdfc;
}

.alert-chip strong {
  font-size: 14px;
  color: var(--fs-ink);
  margin-left: 2px;
}

.alert-chip--warning {
  background: var(--fs-warning-soft);
  border-color: #f0dcbd;
  color: #8a5205;
}

.alert-chip--warning strong {
  color: #8a5205;
}

.alert-chip--primary {
  background: var(--fs-primary-050);
  border-color: #d5eae6;
  color: var(--fs-primary-dark);
}

.alert-chip--primary strong {
  color: var(--fs-primary-dark);
}

.alert-chip--danger {
  background: var(--fs-danger-soft);
  border-color: #f0d2cc;
  color: #932c21;
}

.alert-chip--danger strong {
  color: #932c21;
}

.alert-chip--success {
  background: var(--fs-success-soft);
  border-color: #cfe9dc;
  color: #175c40;
}

.alert-chip--success strong {
  color: #175c40;
}

.chart-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 18px;
  align-items: stretch;
}

/* 全局 .panel + .panel 的顶部间距会破坏网格对齐，网格内必须清零 */
.chart-grid > .panel + .panel {
  margin-top: 0;
}

.chart-card {
  display: flex;
  flex-direction: column;
  height: 100%;
}

.chart-card .panel-body {
  flex: 1;
  padding: 12px 16px 16px;
}

.total-badge {
  font-size: 11.5px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  border: 1px solid #d8ece8;
  border-radius: 999px;
  padding: 2px 10px;
}

.mt-18 {
  margin-top: 18px;
}

@media (max-width: 1080px) {
  .chart-grid {
    grid-template-columns: 1fr;
  }
}
</style>
