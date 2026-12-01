import { del, get, post, put } from './http'
import type {
  Category,
  CategorySaveRequest,
  PagedResult,
  Product,
  ProductQuery,
  ProductSaveRequest,
} from './types'

/** 产品分类接口（查询公开，维护仅管理员） */
export const categoryApi = {
  list(): Promise<Category[]> {
    return get<Category[]>('/api/categories')
  },

  create(payload: CategorySaveRequest): Promise<{ id: number }> {
    return post<{ id: number }>('/api/categories', payload)
  },

  update(id: number, payload: CategorySaveRequest): Promise<void> {
    return put<void>(`/api/categories/${id}`, payload)
  },

  remove(id: number): Promise<void> {
    return del<void>(`/api/categories/${id}`)
  },
}

/** 产品档案接口 */
export const productApi = {
  list(query: ProductQuery): Promise<PagedResult<Product>> {
    return get<PagedResult<Product>>('/api/products', { ...query })
  },

  get(id: number): Promise<Product> {
    return get<Product>(`/api/products/${id}`)
  },

  create(payload: ProductSaveRequest): Promise<{ id: number }> {
    return post<{ id: number }>('/api/products', payload)
  },

  update(id: number, payload: ProductSaveRequest): Promise<void> {
    return put<void>(`/api/products/${id}`, payload)
  },

  /** 上下架，enabled 以 query 参数提交 */
  setEnabled(id: number, enabled: boolean): Promise<void> {
    return put<void>(`/api/products/${id}/enabled`, undefined, { params: { enabled } })
  },
}
