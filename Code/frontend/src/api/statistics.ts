import { get } from './http'
import type {
  CategoryDistribution,
  Dashboard,
  SubjectActivity,
  TrendPoint,
} from './types'

/** 监管统计接口，仅 REGULATOR / ADMIN 可访问 */
export const statisticsApi = {
  dashboard(): Promise<Dashboard> {
    return get<Dashboard>('/api/statistics/dashboard')
  },

  queryTrend(days = 14): Promise<TrendPoint[]> {
    return get<TrendPoint[]>('/api/statistics/query-trend', { days })
  },

  batchTrend(days = 14): Promise<TrendPoint[]> {
    return get<TrendPoint[]>('/api/statistics/batch-trend', { days })
  },

  categories(): Promise<CategoryDistribution[]> {
    return get<CategoryDistribution[]>('/api/statistics/categories')
  },

  subjects(top = 10): Promise<SubjectActivity[]> {
    return get<SubjectActivity[]>('/api/statistics/subjects', { top })
  },
}
