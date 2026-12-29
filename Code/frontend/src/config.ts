/**
 * 全局常量配置。
 * API 地址来自环境变量，未配置时回退到本地后端默认端口。
 */
export const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5052').replace(/\/+$/, '')

export const APP_NAME = '食安链'

export const APP_FULL_NAME = '食安链 · 食品安全溯源平台'

export const APP_VERSION = '1.0.0'

/** 后端演示数据中的溯源码，首页与溯源页作为示例展示 */
export const DEMO_TRACE_CODE = 'FT202611275B64ED8DF61BB7AA'

export const DEFAULT_PAGE_SIZE = 10

export const PAGE_SIZE_OPTIONS = [10, 20, 50, 100]

/** 允许上传的文件扩展名（与后端白名单保持一致） */
export const ACCEPTED_UPLOAD_EXTENSIONS = ['.jpg', '.jpeg', '.png', '.webp', '.pdf']

export const ACCEPTED_UPLOAD_MIME = 'image/jpeg,image/png,image/webp,application/pdf'
