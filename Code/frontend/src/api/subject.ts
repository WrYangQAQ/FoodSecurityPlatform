import { del, downloadFile, get, post, put, upload } from './http'
import type {
  PagedResult,
  Qualification,
  Subject,
  SubjectAuditRequest,
  SubjectQuery,
  SubjectUpdateRequest,
} from './types'

/** 主体档案接口 */
export const subjectApi = {
  /** 当前账号的主体档案 */
  mine(): Promise<Subject> {
    return get<Subject>('/api/subjects/mine')
  },

  /** 修改主体资料（审核通过的主体将重新进入待审核） */
  updateMine(payload: SubjectUpdateRequest): Promise<void> {
    return put<void>('/api/subjects/mine', payload)
  },

  /** 上传资质附件，multipart 字段名 files */
  uploadQualifications(files: File[]): Promise<Qualification[]> {
    const formData = new FormData()
    files.forEach((file) => formData.append('files', file))
    return upload<Qualification[]>('/api/subjects/mine/qualifications', formData)
  },

  /** 删除资质附件 */
  deleteQualification(id: number): Promise<void> {
    return del<void>(`/api/subjects/qualifications/${id}`)
  },

  /** 下载资质附件 */
  downloadQualification(id: number, fileName: string): Promise<void> {
    return downloadFile(`/api/subjects/qualifications/${id}/file`, undefined, fileName)
  },

  /** 主体分页列表（监管 / 管理员） */
  list(query: SubjectQuery): Promise<PagedResult<Subject>> {
    return get<PagedResult<Subject>>('/api/subjects', { ...query })
  },

  /** 主体详情（监管 / 管理员） */
  get(id: number): Promise<Subject> {
    return get<Subject>(`/api/subjects/${id}`)
  },

  /** 审核主体资质 */
  audit(id: number, payload: SubjectAuditRequest): Promise<void> {
    return put<void>(`/api/subjects/${id}/audit`, payload)
  },
}
