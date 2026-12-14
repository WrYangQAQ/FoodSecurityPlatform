<template>
  <div class="fs-page">
    <PageHeader title="扫码记录" subtitle="公开溯源查询流水，包含校验结论、关联批次与查询来源，用于分析查询量与异常扫码。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无扫码记录"
      empty-description="当前筛选条件下没有查询流水。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="校验结论">
            <el-select v-model="query.verifyResult" placeholder="全部结论" clearable style="width: 150px">
              <el-option v-for="option in traceVerifyOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="关联批次">
            <div style="width: 230px">
              <BatchSelect v-model="query.batchId" placeholder="全部批次" />
            </div>
          </el-form-item>
          <el-form-item label="查询时间">
            <el-date-picker
              v-model="timeRange"
              type="datetimerange"
              start-placeholder="开始时间"
              end-placeholder="结束时间"
              value-format="YYYY-MM-DD HH:mm:ss"
              :shortcuts="shortcuts"
              style="width: 360px"
            />
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="resetFilters">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <div class="tag-row">
          <span class="subtle">输入码已脱敏展示；无效查询同样记录，便于追溯异常扫码。</span>
        </div>
      </template>

      <el-table :data="items" stripe>
        <el-table-column label="查询时间" width="180">
          <template #default="{ row }">{{ formatDateTime(row.queryTime) }}</template>
        </el-table-column>
        <el-table-column label="输入码（脱敏）" min-width="190">
          <template #default="{ row }">
            <span class="mono">{{ row.inputCodeMasked || '格式错误' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="校验结论" width="130">
          <template #default="{ row }">
            <StatusTag kind="traceVerify" :value="row.verifyResult" :text="row.verifyResultText" />
          </template>
        </el-table-column>
        <el-table-column label="关联批次" width="130">
          <template #default="{ row }">
            <el-button
              v-if="row.batchId"
              link
              type="primary"
              size="small"
              @click="router.push(`/batches/${row.batchId}`)"
            >
              查看批次
            </el-button>
            <span v-else class="subtle">未关联</span>
          </template>
        </el-table-column>
        <el-table-column label="查询来源 IP" width="150">
          <template #default="{ row }">
            <span class="mono" style="font-size: 12px">{{ row.queryIp || '—' }}</span>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>
  </div>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import BatchSelect from '@/components/selectors/BatchSelect.vue'
import { traceApi } from '@/api/trace'
import type { QueryRecord, QueryRecordQuery } from '@/api/types'
import { traceVerifyOptions } from '@/constants/enums'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime } from '@/utils/format'

const router = useRouter()
const timeRange = ref<[string, string] | null>(null)

const {
  query,
  items,
  total,
  pageIndex,
  pageSize,
  loading,
  error,
  load,
  search,
  reset,
  changePage,
  changeSize,
} = usePagedList<QueryRecord, QueryRecordQuery>(traceApi.records, {
  pageIndex: 1,
  pageSize: 10,
  verifyResult: undefined,
  batchId: undefined,
})

const shortcuts = [
  {
    text: '最近一天',
    value: () => {
      const end = new Date()
      const start = new Date()
      start.setTime(start.getTime() - 24 * 3600 * 1000)
      return [start, end]
    },
  },
  {
    text: '最近一周',
    value: () => {
      const end = new Date()
      const start = new Date()
      start.setTime(start.getTime() - 7 * 24 * 3600 * 1000)
      return [start, end]
    },
  },
  {
    text: '最近一个月',
    value: () => {
      const end = new Date()
      const start = new Date()
      start.setTime(start.getTime() - 30 * 24 * 3600 * 1000)
      return [start, end]
    },
  },
]

function toUtcIso(value: string): string {
  const date = new Date(value.replace(' ', 'T'))
  return Number.isNaN(date.getTime()) ? value : date.toISOString()
}

watch(timeRange, (range) => {
  if (range && range.length === 2) {
    query.startTime = toUtcIso(range[0])
    query.endTime = toUtcIso(range[1])
  } else {
    query.startTime = undefined
    query.endTime = undefined
  }
})

function resetFilters(): void {
  timeRange.value = null
  reset()
}
</script>
