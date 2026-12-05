import { get, post } from './http'
import type {
  ChainVerifyReport,
  PagedResult,
  QueryRecord,
  QueryRecordQuery,
  TraceCode,
  TraceCodeGenerateRequest,
  TraceView,
} from './types'

/** 溯源查询、溯源码与扫码记录接口 */
export const traceApi = {
  /** 公开扫码查询，包含时间线、检测报告与召回信息 */
  query(code: string): Promise<TraceView> {
    return get<TraceView>(`/api/trace/${encodeURIComponent(code)}`)
  },

  /** 仅校验溯源码与哈希链，返回逐条校验报告 */
  verify(code: string): Promise<ChainVerifyReport> {
    return get<ChainVerifyReport>(`/api/trace/${encodeURIComponent(code)}/verify`)
  },

  /** 批量为批次生成溯源码，count 取值 1~500 */
  generateCodes(batchId: number, count: number): Promise<TraceCode[]> {
    const payload: TraceCodeGenerateRequest = { count }
    return post<TraceCode[]>(`/api/trace/batch/${batchId}/codes`, payload)
  },

  /** 批次下的溯源码 */
  listCodes(batchId: number): Promise<TraceCode[]> {
    return get<TraceCode[]>(`/api/trace/batch/${batchId}/codes`)
  },

  /** 扫码记录分页（监管 / 管理员） */
  records(query: QueryRecordQuery): Promise<PagedResult<QueryRecord>> {
    return get<PagedResult<QueryRecord>>('/api/trace/records', { ...query })
  },
}
