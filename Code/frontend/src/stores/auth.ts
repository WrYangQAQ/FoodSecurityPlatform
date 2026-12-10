import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi } from '@/api/auth'
import { ApiError } from '@/api/error'
import { applySession, clearPersistedSession, commitSession, generateSessionId, getRefreshToken, getSessionId, onTokenStateSynced, readPersistedSession, tokenState } from '@/api/tokens'
import { withSessionLock } from '@/api/sessionLock'
import { RoleCode, type ChangePasswordRequest, type LoginRequest, type UserProfile } from '@/api/types'
import { primaryRole, roleName } from '@/constants/roles'

/**
 * 认证状态：双令牌、当前用户、角色与关联主体。
 * 登录成功后由页面调用 notification store 加载通知。
 */
export const useAuthStore = defineStore('auth', () => {
  const user = ref<UserProfile | null>(null)
  const initialized = ref(false)
  const loading = ref(false)

  // 会话代次：每次切换账号或清理会话都会递增，旧异步结果只能丢弃
  let sessionGeneration = 0

  /** 其他标签页切换账号或刷新令牌后，重新加载当前身份，避免页面显示旧用户 */
  async function synchronizeSessionFromOtherTab(accessTokenChanged: boolean, sessionChanged: boolean): Promise<void> {
    if (sessionChanged) {
      sessionGeneration++
      user.value = null
      initialized.value = true
    }

    if (!tokenState.accessToken) {
      user.value = null
      initialized.value = true
      return
    }

    // 切换账号时先等新访问令牌写入，再加载资料，避免用旧令牌加载旧身份
    if (sessionChanged && !accessTokenChanged) {
      return
    }

    if (!accessTokenChanged && !sessionChanged) {
      return
    }

    const generation = ++sessionGeneration
    const expectedSession = getSessionId()

    try {
      const profile = await authApi.me()
      if (generation === sessionGeneration && getSessionId() === expectedSession) {
        user.value = profile
        initialized.value = true
      }
    } catch (error) {
      if (generation === sessionGeneration && getSessionId() === expectedSession) {
        // 只有服务端确认认证失效才清除；网络故障或刷新锁等待失败保留令牌
        if (error instanceof ApiError && (error.isUnauthorized || error.isForbidden)) {
          await clearSession(expectedSession)
        } else {
          initialized.value = true
        }
      }
    }
  }

  onTokenStateSynced((event) => {
    void synchronizeSessionFromOtherTab(event.accessTokenChanged, event.sessionChanged)
  })

  const roles = computed<string[]>(() => user.value?.roles ?? [])
  const subject = computed(() => user.value?.subject ?? null)
  const hasToken = computed(() => Boolean(tokenState.accessToken))
  const isLoggedIn = computed(() => Boolean(tokenState.accessToken) && Boolean(user.value))
  const displayName = computed(() => user.value?.realName || user.value?.username || '未登录')
  const roleLabels = computed(() => roles.value.map((role) => roleName(role)))
  const mainRoleLabel = computed(() => roleName(primaryRole(roles.value)))
  const isStaff = computed(() => roles.value.includes(RoleCode.Regulator) || roles.value.includes(RoleCode.Admin))
  const isAdmin = computed(() => roles.value.includes(RoleCode.Admin))

  function hasRole(role: string): boolean {
    return roles.value.includes(role)
  }

  function hasAnyRole(candidates?: string[]): boolean {
    if (!candidates || candidates.length === 0) {
      return true
    }
    return candidates.some((role) => roles.value.includes(role))
  }

  /** 登录并写入双令牌；令牌只在内存与 localStorage 中，不进入 URL */
  async function login(payload: LoginRequest): Promise<void> {
    loading.value = true
    const expectedSession = getSessionId()
    try {
      const result = await authApi.login(payload)
      const session = {
        sessionId: generateSessionId(),
        accessToken: result.accessToken,
        refreshToken: result.refreshToken,
        accessTokenExpiresAt: result.accessTokenExpiresAt,
        refreshTokenExpiresAt: result.refreshTokenExpiresAt,
      }

      // 登录结果写入也走同一把跨标签页会话锁，锁内再次核对发起时会话
      await withSessionLock(async (lease) => {
        const current = readPersistedSession()
        if ((current?.sessionId ?? '') !== expectedSession) {
          throw new ApiError('登录状态已变化，请重试', 409, 409)
        }

        await lease.ensureHeld()
        commitSession(session, false)
      })

      sessionGeneration++
      user.value = result.user
      initialized.value = true
    } finally {
      loading.value = false
    }
  }

  /** 刷新当前用户资料（GET /api/auth/me） */
  async function refreshProfile(): Promise<UserProfile> {
    const profile = await authApi.me()
    user.value = profile
    initialized.value = true
    return profile
  }

  /** 应用启动时恢复会话；令牌无效或账号异常时清理本地状态 */
  async function ensureInitialized(): Promise<void> {
    if (initialized.value) {
      return
    }
    if (!tokenState.accessToken) {
      initialized.value = true
      return
    }

    loading.value = true
    try {
      await refreshProfile()
    } catch (error) {
      if (error instanceof ApiError && (error.isUnauthorized || error.isForbidden)) {
        await clearSession()
      }
    } finally {
      loading.value = false
      initialized.value = true
    }
  }

  /**
   * 退出登录：请求服务端撤销全部令牌后清理本机状态。
   * 返回服务端是否确认退出；请求失败时仍会尽力清理本机状态，
   * 但调用方必须提示其他设备的会话可能仍然有效。
   */
  async function logout(): Promise<boolean> {
    const expectedSession = getSessionId()
    let serverConfirmed = false
    try {
      await authApi.logout(getRefreshToken())
      serverConfirmed = true
    } catch {
      // 网络或服务端异常：本机仍要退出，但不能声称服务端已撤销其他设备令牌
    } finally {
      // 退出期间账号已切换时，不能清除新账号会话
      await clearSession(expectedSession)
    }
    return serverConfirmed
  }

  /** 修改密码：后端会让全部令牌失效，这里同步清理本地状态 */
  async function changePassword(payload: ChangePasswordRequest): Promise<void> {
    const expectedSession = getSessionId()
    await authApi.changePassword(payload)
    await clearSession(expectedSession)
  }

  async function clearSession(expectedSession = getSessionId()): Promise<boolean> {
    let cleared = false
    let hasNewSession = false

    try {
      await withSessionLock(async (lease) => {
        const current = readPersistedSession()
        const currentSessionId = current?.sessionId ?? ''
        if (!currentSessionId) {
          // 目标会话已经被清理；没有新会话时只同步界面，返回成功
          applySession(null, false)
          cleared = true
          return
        }

        if (currentSessionId !== expectedSession) {
          // 清理对象已不是当前会话，必须保留新会话
          hasNewSession = true
          return
        }

        await lease.ensureHeld()
        clearPersistedSession()
        applySession(null, false)
        cleared = true
      })
    } catch {
      // 会话锁暂时不可用时保留令牌，也不提前清空当前界面身份
      return false
    }

    if (cleared) {
      // 锁释放后可能已有新账号登录，改界面前再次核对，不能清空新身份
      const current = readPersistedSession()
      const currentSessionId = current?.sessionId ?? ''
      if (
        (currentSessionId && currentSessionId !== expectedSession) ||
        (getSessionId() && getSessionId() !== expectedSession)
      ) {
        applySession(current, false)
        await synchronizeSessionFromOtherTab(true, true)
        return false
      }

      sessionGeneration++
      user.value = null
      initialized.value = true
      return true
    }

    if (hasNewSession) {
      // 即使内存里已经是新令牌，也强制重新加载新身份，避免界面仍停留在旧用户
      applySession(readPersistedSession(), false)
      await synchronizeSessionFromOtherTab(true, true)
    }

    return false
  }

  return {
    user,
    roles,
    subject,
    initialized,
    loading,
    hasToken,
    isLoggedIn,
    displayName,
    roleLabels,
    mainRoleLabel,
    isStaff,
    isAdmin,
    hasRole,
    hasAnyRole,
    login,
    logout,
    refreshProfile,
    ensureInitialized,
    changePassword,
    clearSession,
  }
})
