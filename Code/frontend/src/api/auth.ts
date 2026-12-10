import { get, post } from './http'
import type {
  CaptchaResponse,
  ChangePasswordRequest,
  LoginRequest,
  RegisterRequest,
  RegisterResult,
  RegisterSubjectRequest,
  ResetPasswordResult,
  TokenResult,
  UserProfile,
} from './types'

/** 认证相关接口 */
export const authApi = {
  /** 获取图形验证码（SVG Data URL） */
  captcha(): Promise<CaptchaResponse> {
    return get<CaptchaResponse>('/api/auth/captcha')
  },

  /** 验证码登录，返回双令牌与用户信息 */
  login(payload: LoginRequest): Promise<TokenResult> {
    return post<TokenResult>('/api/auth/login', payload)
  },

  /** 消费者注册 */
  register(payload: RegisterRequest): Promise<RegisterResult> {
    return post<RegisterResult>('/api/auth/register', payload)
  },

  /** 农户 / 企业 / 检测机构注册（主体待审核） */
  registerSubject(payload: RegisterSubjectRequest): Promise<RegisterResult> {
    return post<RegisterResult>('/api/auth/register-subject', payload)
  },

  /** 退出登录，服务端会撤销该账号的全部刷新令牌并使访问令牌失效 */
  logout(refreshToken?: string): Promise<void> {
    return post<void>('/api/auth/logout', refreshToken ? { refreshToken } : {})
  },

  /** 修改密码，成功后全部令牌失效 */
  changePassword(payload: ChangePasswordRequest): Promise<void> {
    return post<void>('/api/auth/change-password', payload)
  },

  /** 当前登录用户资料 */
  me(): Promise<UserProfile> {
    return get<UserProfile>('/api/auth/me')
  },
}

export type { ResetPasswordResult }
