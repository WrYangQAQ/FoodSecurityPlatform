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
    <el-option v-for="product in options" :key="product.id" :value="product.id" :label="product.name">
      <div class="entity-select__option">
        <span class="entity-select__title">
          {{ product.name }}
          <span class="entity-select__spec" v-if="product.spec">{{ product.spec }}</span>
        </span>
        <span class="entity-select__sub">{{ product.subjectName }} · {{ product.categoryName }}</span>
      </div>
    </el-option>
    <template #empty>
      <p class="entity-select__empty">{{ loading ? '加载中…' : '未找到产品' }}</p>
    </template>
  </el-select>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { productApi } from '@/api/product'
import type { Product } from '@/api/types'

const props = withDefaults(
  defineProps<{
    modelValue?: number | null
    placeholder?: string
    disabled?: boolean
    clearable?: boolean
    subjectId?: number
    enabledOnly?: boolean
  }>(),
  {
    modelValue: undefined,
    placeholder: '搜索产品名称',
    disabled: false,
    clearable: true,
    subjectId: undefined,
    enabledOnly: true,
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: number | undefined]
  change: [product: Product | undefined]
}>()

const options = ref<Product[]>([])
const loading = ref(false)

async function load(keyword: string): Promise<void> {
  loading.value = true
  try {
    const result = await productApi.list({
      keyword: keyword || undefined,
      subjectId: props.subjectId,
      enabled: props.enabledOnly ? true : undefined,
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
    const product = await productApi.get(id)
    options.value = [product, ...options.value]
  } catch {
    // 忽略：可能已停用或无权限
  }
}

onMounted(() => {
  void load('')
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

.entity-select__spec {
  font-size: 11.5px;
  color: var(--fs-primary);
  margin-left: 6px;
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
