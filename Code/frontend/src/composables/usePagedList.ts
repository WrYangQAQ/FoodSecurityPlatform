import { onMounted, reactive, ref, type Ref } from 'vue'
import type { PageQuery, PagedResult } from '@/api/types'
import { resolveErrorMessage } from '@/api/error'
import { DEFAULT_PAGE_SIZE } from '@/config'
import { cleanParams } from '@/utils/query'

export interface PagedListOptions {
  pageSize?: number
  immediate?: boolean
}

/**
 * 服务端分页列表通用逻辑。
 * 页码、每页条数与查询条件全部提交给后端，前端不做本地切片。
 */
export function usePagedList<T, Q extends object>(
  fetcher: (params: Q & PageQuery) => Promise<PagedResult<T>>,
  initialQuery: Q,
  options: PagedListOptions = {},
) {
  const query = reactive({ ...initialQuery }) as Q
  const items = ref<T[]>([]) as Ref<T[]>
  const total = ref(0)
  const pageIndex = ref(1)
  const pageSize = ref(options.pageSize ?? DEFAULT_PAGE_SIZE)
  const loading = ref(false)
  const error = ref('')
  let requestSeq = 0

  async function load(): Promise<void> {
    const seq = ++requestSeq
    loading.value = true
    error.value = ''
    try {
      const params = cleanParams({
        ...(query as Record<string, unknown>),
        pageIndex: pageIndex.value,
        pageSize: pageSize.value,
      }) as unknown as Q & PageQuery
      const result = await fetcher(params)
      if (seq !== requestSeq) {
        return
      }
      items.value = result.items ?? []
      total.value = result.total ?? 0
    } catch (err) {
      if (seq !== requestSeq) {
        return
      }
      items.value = []
      total.value = 0
      error.value = resolveErrorMessage(err, '数据加载失败')
    } finally {
      if (seq === requestSeq) {
        loading.value = false
      }
    }
  }

  function search(): void {
    pageIndex.value = 1
    void load()
  }

  function reset(): void {
    Object.assign(query, initialQuery)
    pageIndex.value = 1
    void load()
  }

  function changePage(page: number): void {
    pageIndex.value = page
    void load()
  }

  function changeSize(size: number): void {
    pageSize.value = size
    pageIndex.value = 1
    void load()
  }

  if (options.immediate !== false) {
    onMounted(() => {
      void load()
    })
  }

  return {
    query,
    items,
    total,
    pageIndex,
    pageSize,
    loading,
    error,
    load,
    search,
    reset,
    changePage,
    changeSize,
  }
}
