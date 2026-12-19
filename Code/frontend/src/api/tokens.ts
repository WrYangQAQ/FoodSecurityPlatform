import { reactive } from 'vue'

/**
 * 令牌与会话集中存储。
 * 完整会话写入同一个 localStorage 键，避免会话 ID 与令牌分属多个键而出现混搭。
 * accessToken 只随请求头发送，绝不拼接到 URL、日志或页面文本中。
 */
const SESSION_KEY = 'fs_session'
const REFRESH_REQUEST_KEY = 'fs_refresh_request'
const LEGACY_KEYS = ['fs_access_token', 'fs_refresh_token', 'fs_access_expires_at', 'fs_refresh_expires_at', 'fs_session_id']

export interface TokenPair {
  accessToken: string
  refreshToken: string
  accessTokenExpiresAt: string
  refreshTokenExpiresAt: string
}

export interface StoredSession extends TokenPair {
  sessionId: string
}

function readStorage(key: string): string {
  try {
    return localStorage.getItem(key) ?? ''
  } catch {
    return ''
  }
}

function writeStorage(key: string, value: string): void {
  try {
    if (value) {
      localStorage.setItem(key, value)
    } else {
      localStorage.removeItem(key)
    }
  } catch {
    // 隐私模式下 localStorage 可能不可用，忽略持久化失败
  }
}

/** 读取共享存储中的完整会话 */
export function readPersistedSession(): StoredSession | null {
  const raw = readStorage(SESSION_KEY)
  if (!raw) {
    return null
  }

  try {
    const data = JSON.parse(raw) as Partial<StoredSession>
    if (
      typeof data.sessionId !== 'string' ||
      typeof data.accessToken !== 'string' ||
      typeof data.refreshToken !== 'string'
    ) {
      return null
    }

    return {
      sessionId: data.sessionId,
      accessToken: data.accessToken,
      refreshToken: data.refreshToken,
      accessTokenExpiresAt: typeof data.accessTokenExpiresAt === 'string' ? data.accessTokenExpiresAt : '',
      refreshTokenExpiresAt: typeof data.refreshTokenExpiresAt === 'string' ? data.refreshTokenExpiresAt : '',
    }
  } catch {
    return null
  }
}

/** 把完整会话写入共享存储 */
export function writePersistedSession(session: StoredSession): void {
  try {
    localStorage.setItem(SESSION_KEY, JSON.stringify(session))
  } catch {
    // 持久化失败时仍保留内存状态
  }
}

/** 从共享存储中删除当前会话 */
export function clearPersistedSession(): void {
  writeStorage(SESSION_KEY, '')
  writeStorage(REFRESH_REQUEST_KEY, '')
}

export function generateSessionId(): string {
  return secureRandomId() ?? `session-${Date.now()}-${Math.random().toString(36).slice(2)}`
}

/** 使用浏览器安全随机源生成十六进制标识，不可用时返回 null */
function secureRandomId(byteLength = 16): string | null {
  if (typeof crypto === 'undefined' || typeof crypto.getRandomValues !== 'function') {
    return null
  }

  const bytes = new Uint8Array(byteLength)
  crypto.getRandomValues(bytes)
  return Array.from(bytes, (value) => value.toString(16).padStart(2, '0')).join('')
}

export const tokenState = reactive<TokenPair>({
  accessToken: '',
  refreshToken: '',
  accessTokenExpiresAt: '',
  refreshTokenExpiresAt: '',
})

let sessionId = ''

export interface TokenSyncEvent {
  accessTokenChanged: boolean
  sessionChanged: boolean
}

type TokenSyncListener = (event: TokenSyncEvent) => void
const tokenSyncListeners = new Set<TokenSyncListener>()

/** 注册跨标签页令牌/会话变化回调，返回取消函数 */
export function onTokenStateSynced(listener: TokenSyncListener): () => void {
  tokenSyncListeners.add(listener)
  return () => tokenSyncListeners.delete(listener)
}

/** 把完整会话同步到当前标签页内存状态 */
export function applySession(session: StoredSession | null, notify = true): void {
  const nextAccessToken = session?.accessToken ?? ''
  const nextSessionId = session?.sessionId ?? ''
  const accessTokenChanged = tokenState.accessToken !== nextAccessToken
  const sessionChanged = sessionId !== nextSessionId

  sessionId = nextSessionId
  tokenState.accessToken = nextAccessToken
  tokenState.refreshToken = session?.refreshToken ?? ''
  tokenState.accessTokenExpiresAt = session?.accessTokenExpiresAt ?? ''
  tokenState.refreshTokenExpiresAt = session?.refreshTokenExpiresAt ?? ''

  if (notify && (accessTokenChanged || sessionChanged)) {
    tokenSyncListeners.forEach((listener) => listener({ accessTokenChanged, sessionChanged }))
  }
}

/** 写入并应用完整会话，调用方必须持有跨标签页会话锁 */
export function commitSession(session: StoredSession, notify = true): void {
  writePersistedSession(session)
  applySession(session, notify)
}

/** 从 localStorage 重新读取完整会话，供其他标签页刷新或切换账号后同步 */
export function syncTokenStateFromStorage(): void {
  applySession(readPersistedSession())
}

export function getAccessToken(): string {
  return tokenState.accessToken
}

export function getRefreshToken(): string {
  return tokenState.refreshToken
}

/** 当前登录会话标识，用于区分“刷新令牌”和“切换账号” */
export function getSessionId(): string {
  return sessionId
}

/** 获取或创建本次刷新尝试的请求标识，跨标签页复用同一标识以支持安全重试 */
export function getOrCreateRefreshRequestId(sessionIdValue: string): string | null {
  try {
    const raw = localStorage.getItem(REFRESH_REQUEST_KEY)
    if (raw) {
      const pending = JSON.parse(raw) as {
        sessionId?: string
        requestId?: string
        createdAt?: number
        secure?: boolean
      }
      const age = Date.now() - (pending.createdAt ?? 0)
      if (
        pending.secure === true &&
        pending.sessionId === sessionIdValue &&
        typeof pending.requestId === 'string' &&
        pending.requestId.length >= 16 &&
        age >= 0 &&
        age < 5 * 60 * 1000
      ) {
        return pending.requestId
      }
    }

    // 没有安全随机源时不启用可重试机制，避免使用可预测标识
    const requestId = secureRandomId()
    if (!requestId) {
      return null
    }

    localStorage.setItem(
      REFRESH_REQUEST_KEY,
      JSON.stringify({ sessionId: sessionIdValue, requestId, createdAt: Date.now(), secure: true }),
    )
    return requestId
  } catch {
    return null
  }
}

/** 刷新完成后清理请求标识，仅当标识仍是当前记录时删除 */
export function clearRefreshRequestId(requestId: string | null): void {
  if (!requestId) {
    return
  }

  try {
    const raw = localStorage.getItem(REFRESH_REQUEST_KEY)
    if (!raw) {
      return
    }

    const pending = JSON.parse(raw) as { requestId?: string }
    if (pending.requestId === requestId) {
      localStorage.removeItem(REFRESH_REQUEST_KEY)
    }
  } catch {
    // 忽略存储异常
  }
}

// 把旧版分散存储的令牌迁移成单键完整会话
function migrateLegacySession(): StoredSession | null {
  const existing = readPersistedSession()
  if (existing) {
    return existing
  }

  const accessToken = readStorage('fs_access_token')
  if (!accessToken) {
    return null
  }

  const session: StoredSession = {
    sessionId: readStorage('fs_session_id') || generateSessionId(),
    accessToken,
    refreshToken: readStorage('fs_refresh_token'),
    accessTokenExpiresAt: readStorage('fs_access_expires_at'),
    refreshTokenExpiresAt: readStorage('fs_refresh_expires_at'),
  }

  writePersistedSession(session)
  LEGACY_KEYS.forEach((key) => writeStorage(key, ''))
  return session
}

const initialSession = migrateLegacySession()
if (initialSession) {
  sessionId = initialSession.sessionId
  tokenState.accessToken = initialSession.accessToken
  tokenState.refreshToken = initialSession.refreshToken
  tokenState.accessTokenExpiresAt = initialSession.accessTokenExpiresAt
  tokenState.refreshTokenExpiresAt = initialSession.refreshTokenExpiresAt
}

// 其他标签页写入完整会话时同步当前标签页
if (typeof window !== 'undefined') {
  window.addEventListener('storage', (event) => {
    if (event.key === null || event.key === SESSION_KEY) {
      syncTokenStateFromStorage()
    }
  })
}
