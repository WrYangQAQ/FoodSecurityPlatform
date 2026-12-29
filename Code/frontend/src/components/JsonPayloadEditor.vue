<template>
  <div class="json-editor" :class="{ 'is-disabled': disabled }">
    <div class="json-editor__head">
      <el-radio-group v-model="mode" size="small" :disabled="disabled" @change="handleModeChange">
        <el-radio-button value="visual">可视化编辑</el-radio-button>
        <el-radio-button value="raw">原始 JSON</el-radio-button>
      </el-radio-group>
      <el-button v-if="mode === 'raw'" link type="primary" :disabled="disabled" @click="formatRaw">
        格式化
      </el-button>
    </div>

    <div v-if="mode === 'visual'" class="json-editor__visual">
      <div v-if="templateFields.length" class="json-editor__templates">
        <span class="json-editor__templates-label">推荐字段</span>
        <el-check-tag
          v-for="field in templateFields"
          :key="field.key"
          :checked="hasKey(field.key)"
          :disabled="disabled"
          @change="addField(field)"
        >
          {{ field.label }}
        </el-check-tag>
      </div>

      <div v-if="rows.length === 0" class="json-editor__empty">
        <el-icon><DocumentAdd /></el-icon>
        <span>暂无业务字段，可点击上方推荐字段或手动新增</span>
      </div>

      <div v-else class="json-editor__rows">
        <div v-for="(row, index) in rows" :key="index" class="json-editor__row">
          <el-input
            v-model="row.key"
            class="json-editor__key"
            placeholder="字段名"
            :disabled="disabled"
            @change="syncFromRows"
          />
          <el-select v-model="row.type" class="json-editor__type" :disabled="disabled" @change="syncFromRows">
            <el-option label="文本" value="string" />
            <el-option label="数字" value="number" />
            <el-option label="布尔" value="boolean" />
          </el-select>
          <el-select
            v-if="row.type === 'boolean'"
            v-model="row.value"
            class="json-editor__value"
            :disabled="disabled"
            @change="syncFromRows"
          >
            <el-option label="是（true）" value="true" />
            <el-option label="否（false）" value="false" />
          </el-select>
          <el-input
            v-else
            v-model="row.value"
            class="json-editor__value"
            :type="row.type === 'number' ? 'number' : 'text'"
            :placeholder="placeholderFor(row.key)"
            :disabled="disabled"
            @change="syncFromRows"
          />
          <el-button
            link
            type="danger"
            :disabled="disabled"
            class="json-editor__delete"
            @click="removeRow(index)"
          >
            <el-icon><Delete /></el-icon>
          </el-button>
        </div>
      </div>

      <div class="json-editor__footer">
        <el-button size="small" plain :disabled="disabled" @click="addEmptyRow">
          <el-icon><Plus /></el-icon>
          <span>新增字段</span>
        </el-button>
        <span class="subtle">这里只录入业务字段，存证摘要由后端统一计算；空数字字段不会写入 JSON</span>
      </div>
      <p v-if="visualError" class="json-editor__error">{{ visualError }}</p>
    </div>

    <div v-else class="json-editor__raw">
      <div v-if="visualUnsupportedReason" class="json-editor__notice">
        {{ visualUnsupportedReason }}
      </div>
      <el-input
        v-model="rawText"
        type="textarea"
        :rows="10"
        :disabled="disabled"
        spellcheck="false"
        class="json-editor__textarea"
        placeholder='例如：{ "variety": "奶油生菜", "sowingMethod": "无土栽培" }'
        @input="handleRawInput"
      />
      <div class="json-editor__status">
        <span :class="errorText ? 'text-danger' : 'text-success'">
          <el-icon><component :is="errorText ? 'WarningFilled' : 'CircleCheck'" /></el-icon>
          {{ errorText || 'JSON 格式正确' }}
        </span>
        <span class="subtle">{{ rawText.length }} / 20000</span>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { CircleCheck, Delete, DocumentAdd, Plus, WarningFilled } from '@element-plus/icons-vue'
import type { StageType } from '@/api/types'
import { stageTemplate, type PayloadFieldTemplate } from '@/constants/payload'
import { formatJson, validatePayloadJson } from '@/utils/validate'
import { inferValueType, parseJsonObject, valueToInput } from '@/utils/payload'

interface PayloadRow {
  key: string
  value: string
  type: 'string' | 'number' | 'boolean'
}

const props = withDefaults(
  defineProps<{
    modelValue: string
    stageType?: StageType
    disabled?: boolean
  }>(),
  {
    stageType: undefined,
    disabled: false,
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: string]
  'update:valid': [value: boolean]
}>()

const mode = ref<'visual' | 'raw'>('visual')
const rawText = ref(props.modelValue || '{}')
const rows = ref<PayloadRow[]>([])
const errorText = ref('')
const visualUnsupportedReason = ref('')
const visualError = ref('')
let lastEmitted = ''

const templateFields = computed<PayloadFieldTemplate[]>(() => stageTemplate(props.stageType))

function parseToRows(text: string): PayloadRow[] {
  const object = parseJsonObject(text)
  if (!object) {
    return []
  }
  return Object.entries(object).map(([key, value]) => ({
    key,
    value: valueToInput(value),
    type: inferValueType(value),
  }))
}

/** 可视化编辑只支持顶层原始值，嵌套对象、数组和 null 必须留在原始 JSON 模式 */
function findUnsupportedValue(object: Record<string, unknown>): string | null {
  for (const [key, value] of Object.entries(object)) {
    if (value === null) {
      return `字段“${key}”的值为 null`
    }
    if (typeof value === 'object') {
      return `字段“${key}”是嵌套对象或数组`
    }
  }
  return null
}

function refreshVisualAvailability(text: string): boolean {
  const object = parseJsonObject(text)
  if (!object) {
    visualUnsupportedReason.value = ''
    return false
  }

  const unsupported = findUnsupportedValue(object)
  if (unsupported) {
    visualUnsupportedReason.value = `${unsupported}，为避免改变数据类型，已自动保留原始 JSON 模式；请继续使用原始 JSON 编辑。`
    return false
  }

  visualUnsupportedReason.value = ''
  return true
}

function emitValue(text: string): void {
  lastEmitted = text
  emit('update:modelValue', text)
}

function validateText(useForEmit = true): boolean {
  const message = validatePayloadJson(rawText.value)
  errorText.value = message ?? ''
  emit('update:valid', !message)
  if (!message && useForEmit) {
    emitValue(rawText.value)
  }
  return !message
}

watch(
  () => props.modelValue,
  (value) => {
    if (value === lastEmitted) {
      return
    }
    rawText.value = value || '{}'
    visualError.value = ''
    const visualReady = refreshVisualAvailability(rawText.value)
    if (!visualReady) {
      mode.value = 'raw'
    } else if (mode.value === 'visual') {
      rows.value = parseToRows(rawText.value)
    }
    errorText.value = validatePayloadJson(rawText.value) ?? ''
    emit('update:valid', !errorText.value)
  },
  { immediate: true },
)

function buildJson(): string {
  const object: Record<string, unknown> = {}
  rows.value.forEach((row) => {
    const key = row.key.trim()
    if (!key) {
      return
    }
    if (row.type === 'number') {
      const trimmed = row.value.trim()
      // 空数字字段直接省略，避免生成可视化编辑自己无法重新打开的 null
      if (trimmed === '') {
        return
      }
      const parsed = Number(trimmed)
      if (Number.isFinite(parsed)) {
        object[key] = parsed
      }
    } else if (row.type === 'boolean') {
      object[key] = row.value === 'true'
    } else {
      object[key] = row.value
    }
  })
  return JSON.stringify(object, null, 2)
}

/** 检查重复字段名与“有值但没填字段名”的行，避免静默覆盖或丢弃 */
function findRowError(): string | null {
  const keys = new Set<string>()
  for (let index = 0; index < rows.value.length; index++) {
    const row = rows.value[index]
    const key = row.key.trim()
    if (!key) {
      if (row.value !== '') {
        return `第 ${index + 1} 行已填写值，但字段名为空`
      }
      continue
    }
    if (keys.has(key)) {
      return `字段名“${key}”重复，请修改后再保存`
    }
    if (row.type === 'number' && row.value.trim() !== '' && !Number.isFinite(Number(row.value))) {
      return `字段“${key}”需要填写有效数字`
    }
    keys.add(key)
  }
  return null
}

function syncFromRows(): void {
  const rowError = findRowError()
  if (rowError) {
    visualError.value = rowError
    emit('update:valid', false)
    return
  }

  visualError.value = ''
  rawText.value = buildJson()
  errorText.value = ''
  emit('update:valid', true)
  emitValue(rawText.value)
}

function hasKey(key: string): boolean {
  return rows.value.some((row) => row.key === key)
}

function addField(field: PayloadFieldTemplate): void {
  if (hasKey(field.key)) {
    return
  }
  rows.value.push({
    key: field.key,
    value: field.type === 'boolean' ? 'false' : '',
    type: field.type,
  })
  syncFromRows()
}

function addEmptyRow(): void {
  rows.value.push({ key: '', value: '', type: 'string' })
}

function removeRow(index: number): void {
  rows.value.splice(index, 1)
  syncFromRows()
}

function placeholderFor(key: string): string {
  const field = templateFields.value.find((item) => item.key === key)
  return field?.placeholder ?? '请输入字段值'
}

function handleRawInput(): void {
  validateText()
  refreshVisualAvailability(rawText.value)
}

function formatRaw(): void {
  const formatted = formatJson(rawText.value)
  if (!formatted) {
    ElMessage.warning('当前 JSON 存在语法错误，无法格式化')
    return
  }
  rawText.value = formatted
  validateText()
}

function handleModeChange(value: string | number | boolean | undefined): void {
  if (value === 'raw') {
    const rowError = findRowError()
    if (rowError || visualError.value) {
      visualError.value = rowError || visualError.value
      emit('update:valid', false)
      ElMessage.warning('可视化编辑存在未修正的字段错误，请先修正后再切换模式')
      mode.value = 'visual'
      return
    }
  }

  if (value === 'visual') {
    if (validatePayloadJson(rawText.value)) {
      ElMessage.warning('请先修正 JSON 格式后再切换到可视化编辑')
      mode.value = 'raw'
      return
    }
    if (!refreshVisualAvailability(rawText.value)) {
      ElMessage.warning('当前 JSON 含可视化编辑不支持的类型，请使用原始 JSON 模式')
      mode.value = 'raw'
      return
    }
    rows.value = parseToRows(rawText.value)
    visualError.value = ''
    errorText.value = ''
  } else {
    visualError.value = ''
    const object = parseJsonObject(rawText.value)
    if (object) {
      rawText.value = JSON.stringify(object, null, 2)
    }
    validateText(false)
  }
}
</script>

<style scoped>
.json-editor {
  width: 100%;
  border: 1px solid var(--fs-border);
  border-radius: var(--fs-radius-sm);
  background: #fbfdfc;
  padding: 12px 14px;
}

.json-editor.is-disabled {
  opacity: 0.85;
}

.json-editor__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  margin-bottom: 10px;
}

.json-editor__templates {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  padding: 8px 10px;
  background: #fff;
  border: 1px dashed var(--fs-border-strong);
  border-radius: 8px;
  margin-bottom: 12px;
}

.json-editor__templates-label {
  font-size: 12px;
  color: var(--fs-muted);
}

.json-editor__empty {
  display: flex;
  align-items: center;
  gap: 8px;
  color: var(--fs-subtle);
  font-size: 13px;
  padding: 14px 4px;
}

.json-editor__rows {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.json-editor__row {
  display: flex;
  align-items: center;
  gap: 8px;
}

.json-editor__key {
  flex: 0 0 30%;
  max-width: 230px;
}

.json-editor__type {
  flex: 0 0 92px;
}

.json-editor__value {
  flex: 1;
  min-width: 0;
}

.json-editor__delete {
  flex: 0 0 auto;
}

.json-editor__footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
  margin-top: 12px;
}

.json-editor__raw {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.json-editor__notice {
  padding: 8px 10px;
  font-size: 12.5px;
  line-height: 1.55;
  color: #8a5a00;
  background: #fff8e6;
  border: 1px solid #f0d79a;
  border-radius: 8px;
}

.json-editor__error {
  margin: 4px 0 0;
  font-size: 12.5px;
  color: var(--el-color-danger);
}

.json-editor__textarea :deep(textarea) {
  font-family: var(--fs-mono);
  font-size: 12.5px;
  line-height: 1.7;
  background: #fff;
}

.json-editor__status {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12px;
}

.json-editor__status span {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

@media (max-width: 640px) {
  .json-editor__row {
    flex-wrap: wrap;
  }

  .json-editor__key {
    flex: 1 1 45%;
    max-width: none;
  }

  .json-editor__value {
    flex: 1 1 100%;
  }
}
</style>
