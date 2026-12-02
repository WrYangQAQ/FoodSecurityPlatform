import { del, get, post } from './http'
import type {
  Batch,
  BatchCreateRequest,
  BatchDetail,
  BatchQuery,
  PagedResult,
  Participant,
  ParticipantAddRequest,
  StageRecord,
} from './types'

/** 批次与参与主体接口 */
export const batchApi = {
  /** 登记批次（写入批次存证） */
  create(payload: BatchCreateRequest): Promise<{ id: number }> {
    return post<{ id: number }>('/api/batches', payload)
  },

  /** 批次分页列表，非监管只返回本主体生产或参与的批次 */
  list(query: BatchQuery): Promise<PagedResult<Batch>> {
    return get<PagedResult<Batch>>('/api/batches', { ...query })
  },

  /** 批次详情（基本信息、参与方、链摘要、检测报告、召回） */
  get(id: number): Promise<BatchDetail> {
    return get<BatchDetail>(`/api/batches/${id}`)
  },

  /** 参与主体列表 */
  participants(id: number): Promise<Participant[]> {
    return get<Participant[]>(`/api/batches/${id}/participants`)
  },

  /** 授权参与主体 */
  addParticipant(id: number, payload: ParticipantAddRequest): Promise<{ participantId: number }> {
    return post<{ participantId: number }>(`/api/batches/${id}/participants`, payload)
  },

  /** 撤销参与授权 */
  revokeParticipant(id: number, participantId: number): Promise<void> {
    return del<void>(`/api/batches/${id}/participants/${participantId}`)
  },

  /** 批次环节时间线 */
  stages(id: number): Promise<StageRecord[]> {
    return get<StageRecord[]>(`/api/batches/${id}/stages`)
  },
}
