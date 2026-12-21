import { ElMessage } from 'element-plus'

/**
 * 统一业务异常。code 为后端业务码，status 为 HTTP 状态码。
 */
export class ApiError extends Error {
  readonly code: number
  readonly status: number
  readonly details?: unknown

  constructor(message: string, code = 0, status = 0, details?: unknown) {
    super(message)
    this.name = 'ApiError'
    this.code = code
    this.status = status
    this.details = details
  }

  get isUnauthorized(): boolean {
    return this.status === 401 || this.code === 401
  }

  get isForbidden(): boolean {
    return this.status === 403 || this.code === 403
  }

  get isNotFound(): boolean {
    return this.status === 404 || this.code === 404
  }
}

/** 业务码对应的友好提示，仅在后端 message 过于笼统时覆盖 */
const BUSINESS_CODE_MESSAGES: Record<number, string> = {
  1001: '用户名或密码错误',
  1003: '用户名已被占用，请更换后重试',
  1006: '请求过于频繁，请稍后再试',
  1014: '验证码错误或已过期，请刷新验证码',
  2001: '请选择需要上传的文件',
  2002: '文件大小超出限制',
  2003: '文件处理失败，请重试',
  2004: '文件类型不在白名单内，仅支持 jpg / jpeg / png / webp / pdf',
  2005: '文件内容与扩展名不匹配，请勿修改扩展名',
  2006: '请求内容不合法',
}

export function messageForCode(code: number): string | undefined {
  return BUSINESS_CODE_MESSAGES[code]
}

/** HTTP 状态码兜底提示 */
const STATUS_MESSAGES: Record<number, string> = {
  400: '请求参数不合法',
  401: '登录状态已失效，请重新登录',
  403: '没有访问该资源的权限',
  404: '资源不存在',
  409: '操作与当前状态冲突',
  413: '上传内容超过大小限制',
  429: '请求过于频繁，请稍后再试',
  500: '服务器内部错误，请稍后重试',
}

export function messageForStatus(status: number): string | undefined {
  return STATUS_MESSAGES[status]
}

/** 从任意异常中提取可展示的中文提示 */
export function resolveErrorMessage(error: unknown, fallback = '操作失败，请稍后重试'): string {
  if (error instanceof ApiError) {
    if (error.message && !error.message.startsWith('Request failed')) {
      return error.message
    }
    return messageForCode(error.code) ?? messageForStatus(error.status) ?? fallback
  }
  if (error instanceof Error && error.message) {
    return error.message
  }
  return fallback
}

/** 统一错误提示，避免各页面重复写 ElMessage.error */
export function showError(error: unknown, fallback?: string): string {
  const message = resolveErrorMessage(error, fallback)
  ElMessage.error({ message, grouping: true })
  return message
}

export function showSuccess(message = '操作成功'): void {
  ElMessage.success({ message, grouping: true })
}
