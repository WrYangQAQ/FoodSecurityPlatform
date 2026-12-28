import { payloadLabel } from '@/constants/payload'

export interface PayloadEntry {
  key: string
  label: string
  value: string
  isLong: boolean
}

/**
 * 将环节 payload（任意 JSON 对象）转换为可展示的键值列表。
 * 嵌套对象 / 数组以紧凑 JSON 文本展示，时间字段保持原样。
 */
export function payloadEntries(payload: unknown): PayloadEntry[] {
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
    return []
  }

  return Object.entries(payload as Record<string, unknown>).map(([key, value]) => {
    let text: string
    let isLong = false

    if (value === null || value === undefined || value === '') {
      text = '—'
    } else if (typeof value === 'string') {
      text = value
      isLong = value.length > 80 || value.includes('\n')
    } else if (typeof value === 'number' || typeof value === 'boolean') {
      text = String(value)
    } else {
      text = JSON.stringify(value, null, 0)
      isLong = text.length > 60
    }

    return {
      key,
      label: payloadLabel(key),
      value: text,
      isLong,
    }
  })
}

export function parseJsonObject(raw: string): Record<string, unknown> | null {
  try {
    const parsed = JSON.parse(raw)
    if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
      return parsed as Record<string, unknown>
    }
    return null
  } catch {
    return null
  }
}

/** 将任意值转为可视化编辑器中的文本 */
export function valueToInput(value: unknown): string {
  if (value === null || value === undefined) {
    return ''
  }
  if (typeof value === 'object') {
    return JSON.stringify(value)
  }
  return String(value)
}

/** 推断可视化编辑器字段类型 */
export function inferValueType(value: unknown): 'string' | 'number' | 'boolean' {
  if (typeof value === 'number') {
    return 'number'
  }
  if (typeof value === 'boolean') {
    return 'boolean'
  }
  return 'string'
}
