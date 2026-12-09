<template>
  <div class="fs-page">
    <PageHeader title="审计日志" subtitle="记录登录、业务写入、审核、召回与账号管理等关键操作，用于安全审计与问题追溯。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <div v-if="isRegulator" class="alert-strip alert-strip--warning" style="margin-bottom: 16px">
      <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
      <div class="alert-strip__body">
        当前审计日志仅供管理员查看。如需查询，请联系管理员。
      </div>
    </div>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无审计日志"
      empty-description="当前筛选条件下没有匹配的审计记录。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="操作动作">
            <el-input v-model="query.action" placeholder="如 LOGIN / CREATE_BATCH" clearable style="width: 200px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="所属模块">
            <el-input v-model="query.module" placeholder="如 Auth / Batch" clearable style="width: 150px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="操作结果">
            <el-select v-model="query.result" placeholder="全部结果" clearable style="width: 130px">
              <el-option v-for="option in auditResultOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="操作时间">
            <el-date-picker
              v-model="timeRange"
              type="datetimerange"
              start-placeholder="开始时间"
              end-placeholder="结束时间"
              value-format="YYYY-MM-DD HH:mm:ss"
              style="width: 350px"
            />
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="resetFilters">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <span class="subtle">日志中的敏感信息已作保护处理。</span>
      </template>

      <el-table :data="items" stripe>
        <el-table-column label="时间" width="170">
          <template #default="{ row }">
            <span class="mono" style="font-size: 12px">{{ formatDateTime(row.createdAt) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作人" width="130">
          <template #default="{ row }">{{ row.username || '系统 / 匿名' }}</template>
        </el-table-column>
        <el-table-column prop="module" label="模块" width="110" />
        <el-table-column prop="action" label="动作" min-width="170">
          <template #default="{ row }">
            <span class="mono" style="font-size: 12px">{{ row.action }}</span>
          </template>
        </el-table-column>
        <el-table-column label="结果" width="105">
          <template #default="{ row }">
            <StatusTag kind="auditResult" :value="row.result" :text="row.resultText" />
          </template>
        </el-table-column>
        <el-table-column prop="targetType" label="对象类型" width="110">
          <template #default="{ row }">{{ row.targetType || '—' }}</template>
        </el-table-column>
        <el-table-column prop="detail" label="详情" min-width="220" show-overflow-tooltip>
          <template #default="{ row }">
            <span :class="row.detail ? '' : 'subtle'">{{ row.detail || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="来源 IP" width="140">
          <template #default="{ row }">
            <span class="mono" style="font-size: 12px">{{ displayIp(row.ip) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="错误码" width="150">
          <template #default="{ row }">
            <span v-if="row.errorCode" class="text-danger mono" style="font-size: 11.5px">{{ row.errorCode }}</span>
            <span v-else class="subtle">—</span>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { Refresh, WarningFilled } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import { systemApi } from '@/api/system'
import type { AuditLog, AuditLogQuery } from '@/api/types'
import { auditResultOptions } from '@/constants/enums'
import { usePagedList } from '@/composables/usePagedList'
import { useAuthStore } from '@/stores/auth'
import { formatDateTime } from '@/utils/format'

const auth = useAuthStore()
const isRegulator = computed(() => auth.hasRole('REGULATOR') && !auth.isAdmin)

// 本机访问可能记录为 IPv6 环回，统一显示为 IPv4 环回
function displayIp(ip?: string | null): string {
  if (!ip) {
    return '—'
  }
  const value = ip.trim()
  if (value === '::1' || value === '0:0:0:0:0:0:0:1') {
    return '127.0.0.1'
  }
  return value.startsWith('::ffff:') ? value.slice(7) : value
}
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
} = usePagedList<AuditLog, AuditLogQuery>(systemApi.auditLogs, {
  pageIndex: 1,
  pageSize: 10,
  action: '',
  module: '',
  result: undefined,
})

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
