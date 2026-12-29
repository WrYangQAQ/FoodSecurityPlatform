import axios, {
  type AxiosError,
  type AxiosRequestConfig,
  type AxiosResponse,
  type InternalAxiosRequestConfig,
} from 'axios'
import { API_BASE_URL } from '@/config'
import { ApiError, messageForCode, messageForStatus } from './error'
import { applySession, clearPersistedSession, clearRefreshRequestId, commitSession, getAccessToken, getOrCreateRefreshRequestId, getRefreshToken, getSessionId, readPersistedSession, syncTokenStateFromStorage, tokenState } from './tokens'
import { withSessionLock, type SessionLease } from './sessionLock'
import type { ApiResponse, TokenResult } from './types'

/* ============================== 会话失效回调 ============================== */

type SessionExpiredHandler = (clearedSessionId: string) => void | Promise<void>

let sessionExpiredHandler: SessionExpiredHandler | null = null

/** 由 main.ts 注册：清空 Pinia 状态并跳转登录页 */
export function setSessionExpiredHandler(handler: SessionExpiredHandler): void {
  sessionExpiredHandler = handler
}

let sessionExpiring = false

async function handleSessionExpired(expectedSession?: string): Promise<void> {
  let clearedSessionId = ''

  const clearedTarget = await withSessionLock(async (lease) => {
    const current = readPersistedSession()
    if (expectedSession !== undefined && (current?.sessionId ?? '') !== expectedSession) {
      // 当前已是新会话，旧会话的失效不能清除它；同步内存以触发身份刷新
      applySession(current)
      return false
    }

    await lease.ensureHeld()
    clearedSessionId = current?.sessionId ?? expectedSession ?? ''
    clearPersistedSession()
    applySession(null)
    return true
  })

  if (!clearedTarget || sessionExpiring) {
    return
  }

  // 锁外再次核对共享存储：期间若已登录新账号，不能触发旧会话的失效回调
  const currentPersisted = readPersistedSession()
  if (currentPersisted?.sessionId && currentPersisted.sessionId !== clearedSessionId) {
    applySession(currentPersisted)
    return
  }

  sessionExpiring = true
  // 回调携带被清理的会话标识，界面层必须再次核对，避免清掉锁外刚登录的新会话
  void sessionExpiredHandler?.(clearedSessionId)
  // 下一轮事件循环释放标记，允许再次触发（例如重新登录后再次过期）
  window.setTimeout(() => {
    sessionExpiring = false
  }, 1000)
}

/* ============================== Axios 实例 ============================== */

interface RetryableConfig extends InternalAxiosRequestConfig {
  _retry?: boolean
  _sessionId?: string
}

const AUTH_FREE_PATHS = [
  '/api/auth/login',
  '/api/auth/refresh',
  '/api/auth/captcha',
  '/api/auth/register',
  '/api/auth/register-subject',
]

function isAuthFreePath(url?: string): boolean {
  if (!url) {
    return false
  }
  return AUTH_FREE_PATHS.some((path) => url.includes(path))
}

export const httpClient = axios.create({
  baseURL: API_BASE_URL,
  timeout: 20000,
  headers: {
    Accept: 'application/json',
  },
})

httpClient.interceptors.request.use((config) => {
  const retryable = config as RetryableConfig
  if (retryable._sessionId === undefined) {
    retryable._sessionId = getSessionId()
  }

  // 重放旧请求前再次核对会话，账号切换后绝不以新身份发送旧操作
  if (retryable._sessionId !== getSessionId()) {
    throw new ApiError('登录账号已切换，请重新操作', 409, 409)
  }

  const token = getAccessToken()
  if (token) {
    config.headers.set('Authorization', `Bearer ${token}`)
  }
  if (config.data instanceof FormData) {
    // 交给浏览器自动生成带 boundary 的 multipart 头
    config.headers.delete('Content-Type')
  }
  return config
})

/* ============================== 双令牌刷新 ============================== */

let refreshPromise: Promise<string> | null = null

/** 判断本地访问令牌是否可复用；若与触发 401 的旧令牌相同则必须刷新 */
function hasFreshAccessToken(rejectedAccessToken?: string): boolean {
  syncTokenStateFromStorage()
  if (!tokenState.accessToken || tokenState.accessToken === rejectedAccessToken) {
    return false
  }
  const expiresAt = Date.parse(tokenState.accessTokenExpiresAt)
  return Number.isFinite(expiresAt) && expiresAt > Date.now() + 5000
}

async function refreshInsideLock(lease: SessionLease, rejectedAccessToken?: string, requestSessionId?: string): Promise<string> {
  const persisted = readPersistedSession()
  if (!persisted) {
    throw new ApiError('登录状态已失效，请重新登录', 401, 401)
  }

  const expectedSession = requestSessionId ?? persisted.sessionId
  if (requestSessionId !== undefined && expectedSession !== persisted.sessionId) {
    // 请求所属会话已经结束：先让内存采用新会话并触发身份同步，再终止旧请求
    applySession(persisted)
    throw new ApiError('登录账号已切换，请重新操作', 409, 409)
  }

  await lease.ensureHeld()
  applySession(persisted, false)

  // 等到锁后再次同步：可能已有其他标签页完成了刷新
  if (hasFreshAccessToken(rejectedAccessToken)) {
    return getAccessToken()
  }

  const refreshToken = persisted.refreshToken
  const requestId = getOrCreateRefreshRequestId(expectedSession)
  if (!refreshToken) {
    if ((readPersistedSession()?.sessionId ?? '') !== expectedSession) {
      throw new ApiError('登录账号已切换，请重新操作', 409, 409)
    }
    throw new ApiError('登录状态已失效，请重新登录', 401, 401)
  }

  let response: AxiosResponse<ApiResponse<TokenResult>>
  try {
    response = await axios.post<ApiResponse<TokenResult>>(
      `${API_BASE_URL}/api/auth/refresh`,
      { refreshToken, requestId },
      { timeout: 15000, headers: { 'Content-Type': 'application/json' } },
    )
  } catch (error) {
    // 刷新失败前账号已切换时，旧会话的失败不能清除新会话
    if ((readPersistedSession()?.sessionId ?? '') !== expectedSession) {
      throw new ApiError('登录账号已切换，请重新操作', 409, 409)
    }

    const axiosError = error as AxiosError<ApiResponse<TokenResult>>
    const responseStatus = axiosError.response?.status ?? 0
    if (responseStatus === 401 || responseStatus === 403) {
      clearRefreshRequestId(requestId)
      const message =
        axiosError.response?.data?.message || messageForCode(axiosError.response?.data?.code ?? 0) || '登录状态已失效，请重新登录'
      throw new ApiError(message, axiosError.response?.data?.code ?? 401, 401)
    }

    // 网络中断、超时或服务端 5xx 属于临时失败，不能据此清除仍可能有效的会话
    throw new ApiError('刷新登录状态失败，请检查网络后重试', 409, 409)
  }

  const body = response.data
  if ((readPersistedSession()?.sessionId ?? '') !== expectedSession) {
    throw new ApiError('登录账号已切换，请重新操作', 409, 409)
  }

  if (!body.success || !body.data?.accessToken) {
    clearRefreshRequestId(requestId)
    throw new ApiError(body.message || '登录状态已失效，请重新登录', body.code || 401, 401)
  }

  // 持锁写入完整会话，刷新结果不会覆盖其他标签页的新会话
  await lease.ensureHeld()
  commitSession({
    sessionId: expectedSession,
    accessToken: body.data.accessToken,
    refreshToken: body.data.refreshToken,
    accessTokenExpiresAt: body.data.accessTokenExpiresAt,
    refreshTokenExpiresAt: body.data.refreshTokenExpiresAt,
  }, false)
  clearRefreshRequestId(requestId)

  return body.data.accessToken
}

async function refreshAccessToken(rejectedAccessToken?: string, requestSessionId?: string): Promise<string> {
  if (hasFreshAccessToken(rejectedAccessToken)) {
    return getAccessToken()
  }

  if (!refreshPromise) {
    refreshPromise = withSessionLock((lease) => refreshInsideLock(lease, rejectedAccessToken, requestSessionId))
      .catch((error) => {
        if (error instanceof ApiError) {
          throw error
        }
        throw new ApiError('登录状态已失效，请重新登录', 401, 401)
      })
      .finally(() => {
        refreshPromise = null
      })
  }

  return refreshPromise
}

/* ============================== 响应解包与错误处理 ============================== */

interface ErrorPayload {
  message: string
  code: number
}

async function extractErrorPayload(error: AxiosError): Promise<ErrorPayload> {
  let data: unknown = error.response?.data

  if (data instanceof Blob) {
    try {
      const text = await data.text()
      data = JSON.parse(text)
    } catch {
      data = null
    }
  }

  const body = data as Partial<ApiResponse> | null | undefined
  const code = typeof body?.code === 'number' ? body.code : (error.response?.status ?? 0)
  const status = error.response?.status ?? 0

  let message = typeof body?.message === 'string' ? body.message.trim() : ''
  if (!message) {
    message = messageForCode(code) ?? messageForStatus(status) ?? ''
  }

  if (!message) {
    if (error.code === 'ECONNABORTED') {
      message = '请求超时，请检查网络或后端服务状态'
    } else if (!error.response) {
      message = `无法连接后端服务（${API_BASE_URL}），请确认后端已启动且允许跨域访问`
    } else {
      message = '操作失败，请稍后重试'
    }
  }

  return { message, code: code || status }
}

httpClient.interceptors.response.use(
  (response: AxiosResponse) => {
    const requestConfig = response.config as RetryableConfig
    if (requestConfig._sessionId !== undefined && requestConfig._sessionId !== getSessionId()) {
      throw new ApiError('登录账号已切换，请重新操作', 409, 409)
    }

    // 文件下载保留完整响应，便于读取 Content-Disposition
    if (response.config.responseType === 'blob') {
      return response
    }

    const body = response.data as ApiResponse | null
    if (body && typeof body === 'object' && 'success' in body) {
      if (!body.success) {
        throw new ApiError(body.message || '操作失败', body.code, response.status, body.data)
      }
      return body.data
    }

    return response.data
  },
  async (error: AxiosError) => {
    const config = error.config as RetryableConfig | undefined
    const status = error.response?.status ?? 0

    // 请求发起后账号已切换：终止旧请求，不能以新账号身份重放或回写结果
    if (config?._sessionId !== undefined && config._sessionId !== getSessionId()) {
      throw new ApiError('登录账号已切换，请重新操作', 409, 409)
    }

    // accessToken 失效：单飞刷新后重放原请求（仅一次）
    if (
      status === 401 &&
      config &&
      !config._retry &&
      !isAuthFreePath(config.url) &&
      getRefreshToken()
    ) {
      config._retry = true
      let accessToken: string
      try {
        const rejectedAccessToken = (config.headers.get('Authorization')?.toString() ?? '').replace(/^Bearer\s+/i, '')
        accessToken = await refreshAccessToken(rejectedAccessToken, config._sessionId)
      } catch (refreshError) {
        // 刷新失败时账号已切换：旧会话的失败不能影响新会话
        if (config._sessionId !== undefined && config._sessionId !== getSessionId()) {
          throw new ApiError('登录账号已切换，请重新操作', 409, 409)
        }
        // 跨标签页锁等待失败属于临时状态，不能清除仍可能有效的会话
        if (refreshError instanceof ApiError && refreshError.code === 409) {
          throw refreshError
        }
        try {
          await handleSessionExpired(config._sessionId)
        } catch {
          // 取得会话锁失败时保留令牌，交由用户重试
        }
        throw refreshError instanceof ApiError
          ? refreshError
          : new ApiError('登录状态已失效，请重新登录', 401, 401)
      }

      if (config._sessionId !== undefined && config._sessionId !== getSessionId()) {
        throw new ApiError('登录账号已切换，请重新操作', 409, 409)
      }
      config.headers.set('Authorization', `Bearer ${accessToken}`)
      // 重放在刷新 try/catch 之外，业务错误按普通请求返回，不触发会话失效处理
      return await httpClient.request(config)
    }

    const payload = await extractErrorPayload(error)

    // 登录、刷新等匿名接口的 401 属于凭证错误，不触发全局登出
    if (status === 401 && !isAuthFreePath(config?.url)) {
      try {
        await handleSessionExpired(config?._sessionId)
      } catch {
        // 取得会话锁失败时保留令牌，交由用户重试
      }
    }

    throw new ApiError(payload.message, payload.code, status)
  },
)

/* ============================== 通用请求封装 ============================== */

export async function get<T>(
  url: string,
  params?: Record<string, unknown>,
  config?: AxiosRequestConfig,
): Promise<T> {
  return (await httpClient.get(url, { params, ...config })) as unknown as T
}

export async function post<T>(url: string, data?: unknown, config?: AxiosRequestConfig): Promise<T> {
  return (await httpClient.post(url, data, config)) as unknown as T
}

export async function put<T>(url: string, data?: unknown, config?: AxiosRequestConfig): Promise<T> {
  return (await httpClient.put(url, data, config)) as unknown as T
}

export async function del<T>(url: string, config?: AxiosRequestConfig): Promise<T> {
  return (await httpClient.delete(url, config)) as unknown as T
}

export interface UploadOptions {
  onProgress?: (percent: number) => void
  timeout?: number
}

export async function upload<T>(url: string, formData: FormData, options: UploadOptions = {}): Promise<T> {
  const response = await httpClient.post(url, formData, {
    timeout: options.timeout ?? 60000,
    onUploadProgress: (event) => {
      if (!options.onProgress) {
        return
      }
      const total = event.total ?? 0
      if (total > 0) {
        options.onProgress(Math.min(100, Math.round((event.loaded / total) * 100)))
      }
    },
  })
  return response as unknown as T
}

function parseFileName(disposition: string | undefined, fallback: string): string {
  if (!disposition) {
    return fallback
  }

  const utf8Match = /filename\*=UTF-8''([^;]+)/i.exec(disposition)
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1])
    } catch {
      return utf8Match[1]
    }
  }

  const plainMatch = /filename="?([^";]+)"?/i.exec(disposition)
  return plainMatch?.[1] ? plainMatch[1].trim() : fallback
}

/**
 * 以 blob 方式下载受保护文件，自动携带令牌并保留后端文件名。
 * 失败时（后端返回 JSON）解析为 ApiError。
 */
export async function downloadFile(
  url: string,
  params?: Record<string, unknown>,
  fallbackName = 'download',
): Promise<void> {
  const response = (await httpClient.get(url, {
    params,
    responseType: 'blob',
    timeout: 60000,
  })) as unknown as AxiosResponse<Blob>

  const blob = response.data
  if (blob.type.includes('application/json')) {
    const text = await blob.text()
    let message = '文件下载失败'
    let code = 0
    try {
      const body = JSON.parse(text) as Partial<ApiResponse>
      message = body.message || message
      code = body.code ?? 0
    } catch {
      // 非 JSON 内容，直接使用兜底提示
    }
    throw new ApiError(message, code, response.status)
  }

  const fileName = parseFileName(response.headers['content-disposition'] as string | undefined, fallbackName)
  const objectUrl = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = objectUrl
  anchor.download = fileName
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 2000)
}
