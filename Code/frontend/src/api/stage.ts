import { del, downloadFile, get, post, put, upload } from './http'
import type {
  StageAttachment,
  StageRecord,
  StageRecordCreateRequest,
  StageRecordUpdateRequest,
} from './types'

/** 环节记录接口，写操作仅 FARMER / ENTERPRISE / ADMIN */
export const stageApi = {
  /** 新增环节（草稿或立即提交存证） */
  create(payload: StageRecordCreateRequest): Promise<{ id: number }> {
    return post<{ id: number }>('/api/stages', payload)
  },

  /** 修改环节草稿，已存证返回 409 */
  update(id: number, payload: StageRecordUpdateRequest): Promise<void> {
    return put<void>(`/api/stages/${id}`, payload)
  },

  /** 上传环节附件，multipart 字段名 file */
  uploadAttachment(id: number, file: File, onProgress?: (percent: number) => void): Promise<StageAttachment> {
    const formData = new FormData()
    formData.append('file', file)
    return upload<StageAttachment>(`/api/stages/${id}/attachments`, formData, { onProgress })
  },

  /** 删除环节附件 */
  deleteAttachment(id: number, attachmentId: number): Promise<void> {
    return del<void>(`/api/stages/${id}/attachments/${attachmentId}`)
  },

  /** 下载环节附件 */
  downloadAttachment(id: number, attachmentId: number, fileName: string): Promise<void> {
    return downloadFile(`/api/stages/${id}/attachments/${attachmentId}/file`, undefined, fileName)
  },

  /** 提交草稿写入哈希链 */
  submit(id: number): Promise<void> {
    return post<void>(`/api/stages/${id}/submit`)
  },

  /** 环节详情（含业务数据、附件、存证编号） */
  get(id: number): Promise<StageRecord> {
    return get<StageRecord>(`/api/stages/${id}`)
  },
}
