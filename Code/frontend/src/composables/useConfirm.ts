import { ElMessageBox } from 'element-plus'

export interface ConfirmOptions {
  title?: string
  message: string
  confirmText?: string
  cancelText?: string
  type?: 'warning' | 'info' | 'success' | 'error'
  danger?: boolean
}

/**
 * 轻量确认框。返回 Promise<boolean>，取消时返回 false 而不抛异常。
 */
export function useConfirm() {
  async function confirm(options: ConfirmOptions): Promise<boolean> {
    try {
      await ElMessageBox.confirm(options.message, options.title ?? '操作确认', {
        confirmButtonText: options.confirmText ?? '确定',
        cancelButtonText: options.cancelText ?? '取消',
        type: options.type ?? 'warning',
        confirmButtonClass: options.danger === false ? '' : 'el-button--danger',
        closeOnClickModal: false,
        distinguishCancelAndClose: true,
      })
      return true
    } catch {
      return false
    }
  }

  return { confirm }
}
