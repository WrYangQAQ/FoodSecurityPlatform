/** 去掉空查询参数，保留 false 与 0 等有效值 */
export function cleanParams<T extends object>(params: T): Record<string, unknown> {
  const result: Record<string, unknown> = {}
  Object.entries(params).forEach(([key, value]) => {
    if (value === undefined || value === null || value === '') {
      return
    }
    if (Array.isArray(value) && value.length === 0) {
      return
    }
    result[key] = value
  })
  return result
}
