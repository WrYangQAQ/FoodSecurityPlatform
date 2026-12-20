<template>
  <section class="page-table panel">
    <div v-if="$slots.search" class="page-table__search">
      <slot name="search" />
    </div>

    <div v-if="$slots.toolbar || $slots.actions" class="page-table__toolbar">
      <div class="page-table__toolbar-left">
        <slot name="toolbar" />
      </div>
      <div class="page-table__toolbar-right">
        <slot name="actions" />
      </div>
    </div>

    <div class="page-table__content">
      <ErrorState v-if="error" :message="error" @retry="$emit('retry')" />

      <div v-else-if="loading && total === 0" class="page-table__skeleton">
        <el-skeleton :rows="5" animated />
      </div>

      <EmptyState v-else-if="total === 0" :title="emptyTitle" :description="emptyDescription">
        <template #action>
          <slot name="empty-action" />
        </template>
      </EmptyState>

      <div v-else v-loading="loading" class="page-table__table">
        <slot />
      </div>
    </div>

    <div v-if="showPagination && total > 0" class="page-table__footer">
      <span class="page-table__total">共 {{ total }} 条记录</span>
      <el-pagination
        :current-page="pageIndex"
        :page-size="pageSize"
        :page-sizes="pageSizes"
        :total="total"
        background
        layout="sizes, prev, pager, next, jumper"
        @update:current-page="handlePage"
        @update:page-size="handleSize"
      />
    </div>
  </section>
</template>

<script setup lang="ts">
import { PAGE_SIZE_OPTIONS } from '@/config'
import EmptyState from './EmptyState.vue'
import ErrorState from './ErrorState.vue'

withDefaults(
  defineProps<{
    loading?: boolean
    error?: string
    total: number
    pageIndex: number
    pageSize: number
    emptyTitle?: string
    emptyDescription?: string
    showPagination?: boolean
    pageSizes?: number[]
  }>(),
  {
    loading: false,
    error: '',
    emptyTitle: '暂无数据',
    emptyDescription: '当前筛选条件下没有匹配记录，可调整条件后重新查询。',
    showPagination: true,
    pageSizes: () => PAGE_SIZE_OPTIONS,
  },
)

const emit = defineEmits<{
  'update:pageIndex': [value: number]
  'update:pageSize': [value: number]
  retry: []
}>()

function handlePage(page: number): void {
  emit('update:pageIndex', page)
}

function handleSize(size: number): void {
  emit('update:pageSize', size)
}
</script>

<style scoped>
.page-table {
  overflow: hidden;
}

.page-table__search {
  padding: 18px 22px 6px;
  border-bottom: 1px solid var(--fs-border);
  background: linear-gradient(180deg, #fbfdfc, #ffffff);
}

.page-table__toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 14px 22px;
}

.page-table__toolbar-left,
.page-table__toolbar-right {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.page-table__content {
  padding: 0 8px;
}

.page-table__skeleton {
  padding: 16px 14px 24px;
}

.page-table__table {
  min-height: 120px;
}

.page-table__footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 14px 22px 18px;
  border-top: 1px solid var(--fs-border);
}

.page-table__total {
  color: var(--fs-muted);
  font-size: 12.5px;
}

@media (max-width: 768px) {
  .page-table__search,
  .page-table__toolbar,
  .page-table__footer {
    padding-left: 14px;
    padding-right: 14px;
  }

  .page-table__footer {
    justify-content: center;
  }
}
</style>
