<template>
  <el-select
    :model-value="modelValue ?? undefined"
    :placeholder="placeholder"
    :disabled="disabled"
    :clearable="clearable"
    filterable
    remote
    remote-show-suffix
    :remote-method="handleSearch"
    :loading="loading"
    class="entity-select"
    @update:model-value="handleChange"
  >
    <el-option v-for="batch in options" :key="batch.id" :value="batch.id" :label="optionLabel(batch)">
      <div class="entity-select__option">
        <span class="entity-select__title mono">{{ batch.batchNo }}</span>
        <span class="entity-select__sub">{{ batch.productName }} · {{ batch.subjectName }}</span>
      </div>
    </el-option>
    <template #empty>
      <p class="entity-select__empty">{{ loading ? '加载中…' : '未找到可访问的批次' }}</p>
    </template>
  </el-select>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { batchApi } from '@/api/batch'
import type { Batch } from '@/api/types'

const props = withDefaults(
  defineProps<{
    modelValue?: number | null
    placeholder?: string
    disabled?: boolean
    clearable?: boolean
    productId?: number
    subjectId?: number
    initialKeyword?: string
  }>(),
  {
    modelValue: undefined,
    placeholder: '搜索批次号或产品名称',
    disabled: false,
    clearable: true,
    productId: undefined,
    subjectId: undefined,
    initialKeyword: '',
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: number | undefined]
  change: [batch: Batch | undefined]
}>()

const options = ref<Batch[]>([])
const loading = ref(false)

function optionLabel(batch: Batch): string {
  return `${batch.batchNo} ${batch.productName}`
}

async function load(keyword: string): Promise<void> {
  loading.value = true
  try {
    const result = await batchApi.list({
      keyword: keyword || undefined,
      productId: props.productId,
      subjectId: props.subjectId,
      pageIndex: 1,
      pageSize: 20,
    })
    options.value = result.items
  } catch {
    options.value = []
  } finally {
    loading.value = false
  }
}

function handleSearch(keyword: string): void {
  void load(keyword)
}

function handleChange(value: number | undefined): void {
  emit('update:modelValue', value)
  emit(
    'change',
    options.value.find((item) => item.id === value),
  )
}

async function ensureSelected(id: number): Promise<void> {
  if (options.value.some((item) => item.id === id)) {
    return
  }
  try {
    const detail = await batchApi.get(id)
    options.value = [detail.batch, ...options.value]
  } catch {
    // 无权访问或批次不存在时保留空列表，交由页面错误提示
  }
}

onMounted(() => {
  void load(props.initialKeyword)
  if (props.modelValue) {
    void ensureSelected(props.modelValue)
  }
})

watch(
  () => props.modelValue,
  (value) => {
    if (value) {
      void ensureSelected(value)
    }
  },
)
</script>

<style scoped>
.entity-select {
  width: 100%;
}

.entity-select__option {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
  padding: 2px 0;
}

.entity-select__title {
  font-size: 13px;
  color: var(--fs-ink);
}

.entity-select__sub {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.entity-select__empty {
  padding: 10px;
  text-align: center;
  color: var(--fs-muted);
  font-size: 12.5px;
}
</style>
