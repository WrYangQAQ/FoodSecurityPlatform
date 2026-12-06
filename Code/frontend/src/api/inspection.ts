import { downloadFile, get, put, upload } from './http'
import type {
  InspectionQuery,
  InspectionReport,
  InspectionSubmitFields,
  InspectionVerifyRequest,
  PagedResult,
} from './types'

/** 检测报告接口 */
export const inspectionApi = {
  /** 检测机构上传报告（multipart，文件字段名 file） */
  submit(
    fields: InspectionSubmitFields,
    file: File,
    onProgress?: (percent: number) => void,
  ): Promise<{ id: number }> {
    const formData = new FormData()
    formData.append('batchId', String(fields.batchId))
    formData.append('reportNo', fields.reportNo)
    formData.append('reportName', fields.reportName)
    formData.append('inspectedAt', fields.inspectedAt)
    formData.append('conclusion', String(fields.conclusion))
    if (fields.itemsJson) {
      formData.append('itemsJson', fields.itemsJson)
    }
    formData.append('file', file)
    return upload<{ id: number }>('/api/inspections', formData, { onProgress })
  },

  /** 报告分页列表；监管看全部，检测机构只看本机构报告 */
  list(query: InspectionQuery): Promise<PagedResult<InspectionReport>> {
    return get<PagedResult<InspectionReport>>('/api/inspections', { ...query })
  },

  /** 报告详情 */
  get(id: number): Promise<InspectionReport> {
    return get<InspectionReport>(`/api/inspections/${id}`)
  },

  /** 下载报告文件 */
  download(id: number, fileName: string): Promise<void> {
    return downloadFile(`/api/inspections/${id}/file`, undefined, fileName)
  },

  /** 监管核验报告 */
  verify(id: number, payload: InspectionVerifyRequest): Promise<void> {
    return put<void>(`/api/inspections/${id}/verify`, payload)
  },
}
