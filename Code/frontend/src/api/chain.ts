import { get } from './http'
import type { ChainRecord, ChainVerifyReport } from './types'

/** 哈希链存证接口 */
export const chainApi = {
  /** 批次全部存证，按 seqNo 升序 */
  listByBatch(batchId: number): Promise<ChainRecord[]> {
    return get<ChainRecord[]>(`/api/chain/batch/${batchId}`)
  },

  /** 校验批次哈希链，verifyFiles 决定是否重算附件文件摘要 */
  verify(batchId: number, verifyFiles: boolean): Promise<ChainVerifyReport> {
    return get<ChainVerifyReport>(`/api/chain/batch/${batchId}/verify`, { verifyFiles })
  },

  /** 按存证编号查询存证详情 */
  evidence(evidenceNo: string): Promise<ChainRecord> {
    return get<ChainRecord>(`/api/chain/evidence/${encodeURIComponent(evidenceNo)}`)
  },
}
