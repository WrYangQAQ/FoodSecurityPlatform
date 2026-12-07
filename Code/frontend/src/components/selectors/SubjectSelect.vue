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
    <el-option v-for="subject in options" :key="subject.id" :value="subject.id" :label="subject.name">
      <div class="entity-select__option">
        <span class="entity-select__title">{{ subject.name }}</span>
        <span class="entity-select__sub">
          {{ subject.subjectTypeText }} · {{ subject.auditStatusText }}
        </span>
      </div>
    </el-option>
    <template #empty>
      <p class="entity-select__empty">{{ loading ? '加载中…' : '未找到主体（仅监管与管理员可检索）' }}</p>
    </template>
  </el-select>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { subjectApi } from '@/api/subject'
import { SubjectAuditStatus, type Subject } from '@/api/types'

const props = withDefaults(
  defineProps<{
    modelValue?: number | null
    placeholder?: string
    disabled?: boolean
    clearable?: boolean
    approvedOnly?: boolean
  }>(),
  {
    modelValue: undefined,
    placeholder: '搜索主体名称',
    disabled: false,
    clearable: true,
    approvedOnly: false,
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: number | undefined]
  change: [subject: Subject | undefined]
}>()

const options = ref<Subject[]>([])
const loading = ref(false)

async function load(keyword: string): Promise<void> {
  loading.value = true
  try {
    const result = await subjectApi.list({
      keyword: keyword || undefined,
      auditStatus: props.approvedOnly ? SubjectAuditStatus.Approved : undefined,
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
    const subject = await subjectApi.get(id)
    options.value = [subject, ...options.value]
  } catch {
    // 忽略：主体可能已不存在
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
