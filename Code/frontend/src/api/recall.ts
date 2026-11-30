import { get, post, put } from './http'
import type {
  PagedResult,
  Recall,
  RecallCreateRequest,
  RecallNotification,
  RecallQuery,
} from './types'

/** 召回与站内通知接口 */
export const recallApi = {
  /** 发起召回（监管 / 管理员） */
  create(payload: RecallCreateRequest): Promise<{ id: number }> {
    return post<{ id: number }>('/api/recalls', payload)
  },

  /** 完成召回（监管 / 管理员） */
  complete(id: number): Promise<void> {
    return put<void>(`/api/recalls/${id}/complete`)
  },

  /** 召回单分页列表 */
  list(query: RecallQuery): Promise<PagedResult<Recall>> {
    return get<PagedResult<Recall>>('/api/recalls', { ...query })
  },

  /** 召回单详情与通知记录 */
  get(id: number): Promise<Recall> {
    return get<Recall>(`/api/recalls/${id}`)
  },

  /** 我的站内召回通知（不分页，后端一次返回全部） */
  myNotifications(): Promise<RecallNotification[]> {
    return get<RecallNotification[]>('/api/recalls/notifications/mine')
  },

  /** 标记通知已读 */
  markRead(id: number): Promise<void> {
    return put<void>(`/api/recalls/notifications/${id}/read`)
  },
}
