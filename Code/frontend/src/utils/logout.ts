import { ElMessage } from 'element-plus'

/**
 * 退出登录结果提示。
 * 只有服务端确认撤销全部令牌时才提示“已退出登录”；
 * 网络或服务端异常时本机状态已被清除，但其他设备的会话可能仍然有效。
 */
export function showLogoutResult(serverConfirmed: boolean): void {
  if (serverConfirmed) {
    ElMessage.success('已退出登录')
    return
  }

  ElMessage.warning({
    message: '本机登录状态已清除，但无法确认服务端已完成退出。其他设备可能仍处于登录状态，请恢复网络后重新登录并再次退出。',
    duration: 6000,
    showClose: true,
  })
}
