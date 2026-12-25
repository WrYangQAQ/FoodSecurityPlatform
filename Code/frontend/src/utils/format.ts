/**
 * 展示格式化工具。
 * 注意：哈希统一截断展示，页面不输出完整摘要与内部用户 Id。
 */

function pad(value: number): string {
  return value < 10 ? `0${value}` : String(value)
}

function toDate(value?: string | null): Date | null {
  if (!value) {
    return null
  }

  // 数据库 datetime2 可能被序列化成不带时区的字符串，按 UTC 解析避免整体偏移
  let normalized = value
  if (/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?$/.test(value)) {
    normalized = `${value}Z`
  }
  const date = new Date(normalized)
  return Number.isNaN(date.getTime()) ? null : date
}

/** ISO 时间 → 本地日期时间（分钟精度） */
export function formatDateTime(value?: string | null): string {
  const date = toDate(value)
  if (!date) {
    return '—'
  }
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())} ${pad(date.getHours())}:${pad(date.getMinutes())}`
}

/** ISO 时间 / DateOnly → 日期 */
export function formatDate(value?: string | null): string {
  if (!value) {
    return '—'
  }
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return value
  }
  const date = toDate(value)
  if (!date) {
    return value
  }
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

/** 相对时间，用于通知列表 */
export function relativeTime(value?: string | null): string {
  const date = toDate(value)
  if (!date) {
    return '—'
  }
  const diff = Date.now() - date.getTime()
  const minute = 60 * 1000
  const hour = 60 * minute
  const day = 24 * hour
  if (diff < minute) {
    return '刚刚'
  }
  if (diff < hour) {
    return `${Math.floor(diff / minute)} 分钟前`
  }
  if (diff < day) {
    return `${Math.floor(diff / hour)} 小时前`
  }
  if (diff < day * 7) {
    return `${Math.floor(diff / day)} 天前`
  }
  return formatDate(value)
}

/** 文件大小 */
export function formatFileSize(bytes?: number | null): string {
  if (bytes === null || bytes === undefined || bytes < 0) {
    return '—'
  }
  if (bytes < 1024) {
    return `${bytes} B`
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`
  }
  return `${(bytes / 1024 / 1024).toFixed(2)} MB`
}

/** 数量去掉多余小数位 */
export function formatQuantity(value?: number | null): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return '—'
  }
  return Number.isInteger(value) ? String(value) : String(Number(value.toFixed(2)))
}

/** 哈希 / 令牌类内容只展示前缀 */
export function shortHash(hash?: string | null, length = 16): string {
  if (!hash) {
    return '—'
  }
  if (hash.length <= length) {
    return `${hash.slice(0, Math.min(8, hash.length))}…`
  }
  return `${hash.slice(0, length)}…`
}

/** 长文本截断 */
export function truncate(text?: string | null, max = 40): string {
  if (!text) {
    return ''
  }
  return text.length > max ? `${text.slice(0, max)}…` : text
}

/** 百分比 */
export function formatPercent(value?: number | null): string {
  if (value === null || value === undefined) {
    return '—'
  }
  return `${value.toFixed(1)}%`
}

/** 复制文本，优先 Clipboard API，失败时降级 execCommand */
export async function copyText(text: string): Promise<boolean> {
  try {
    if (navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text)
      return true
    }
  } catch {
    // 继续尝试降级方案
  }

  try {
    const textarea = document.createElement('textarea')
    textarea.value = text
    textarea.style.position = 'fixed'
    textarea.style.opacity = '0'
    document.body.appendChild(textarea)
    textarea.select()
    const ok = document.execCommand('copy')
    textarea.remove()
    return ok
  } catch {
    return false
  }
}

/** 将 ISO 时间转为 el-date-picker 使用的本地 "YYYY-MM-DD HH:mm:ss" */
export function toLocalInput(value?: string | null): string {
  const date = toDate(value)
  if (!date) {
    return ''
  }
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`
}
