<template>
  <div class="fs-page">
    <PageHeader title="账号管理" subtitle="分配角色、启停账号与重置密码。角色变更或密码重置会使目标账号立即下线，需要重新登录。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无账号"
      empty-description="当前筛选条件下没有账号记录。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="用户名 / 姓名" clearable style="width: 190px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="角色">
            <el-select v-model="query.role" placeholder="全部角色" clearable style="width: 150px">
              <el-option v-for="option in roleOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="状态">
            <el-select v-model="query.status" placeholder="全部状态" clearable style="width: 140px">
              <el-option v-for="option in userStatusOptions" :key="option.value" :label="option.label" :value="option.value" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <span class="subtle">管理员不能修改自己的账号状态或移除自己的管理员角色。</span>
      </template>

      <el-table :data="items" stripe row-key="id">
        <el-table-column label="账号" min-width="170">
          <template #default="{ row }">
            <div class="user-cell">
              <strong>{{ row.username }}</strong>
              <span class="subtle">{{ row.realName || '未填写姓名' }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="角色" min-width="210">
          <template #default="{ row }">
            <div class="tag-row">
              <el-tag
                v-for="(role, index) in row.roles"
                :key="role"
                :type="roleTagType(role)"
                effect="light"
                size="small"
                round
              >
                {{ row.roleNames[index] || role }}
              </el-tag>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <StatusTag kind="userStatus" :value="row.status" :text="row.statusText" />
          </template>
        </el-table-column>
        <el-table-column label="关联主体" min-width="170">
          <template #default="{ row }">{{ row.subjectName || '—' }}</template>
        </el-table-column>
        <el-table-column label="失败次数" width="90" align="center">
          <template #default="{ row }">
            <span :class="row.failedLoginCount > 0 ? 'text-warning' : 'subtle'">{{ row.failedLoginCount }}</span>
          </template>
        </el-table-column>
        <el-table-column label="最后登录" width="160">
          <template #default="{ row }">
            <span class="subtle">{{ row.lastLoginAt ? formatDateTime(row.lastLoginAt) : '从未登录' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="220" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="openRoles(row)">角色</el-button>
              <el-button
                link
                :type="row.status === UserStatus.Disabled ? 'success' : 'warning'"
                size="small"
                :disabled="row.id === auth.user?.id"
                @click="openStatus(row)"
              >
                {{ row.status === UserStatus.Disabled ? '启用' : '禁用' }}
              </el-button>
              <el-button link type="danger" size="small" @click="askReset(row)">重置密码</el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <!-- 角色分配 -->
    <el-dialog v-model="roleVisible" title="分配角色" width="520px" align-center>
      <div v-if="roleTarget" class="target-box">
        <strong>{{ roleTarget.username }}</strong>
        <span class="subtle">{{ roleTarget.realName || '未填写姓名' }}</span>
      </div>
      <el-checkbox-group v-model="selectedRoles" class="role-group">
        <el-checkbox
          v-for="option in roleOptions"
          :key="option.value"
          :value="option.value"
          :disabled="roleTarget?.id === auth.user?.id && option.value === 'ADMIN'"
          border
        >
          {{ option.label }}
        </el-checkbox>
      </el-checkbox-group>
      <div class="alert-strip alert-strip--warning mt-12">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          角色变更会提升目标账号令牌版本，使其立即下线。用户需重新登录后获得新角色权限。
        </div>
      </div>
      <template #footer>
        <el-button @click="roleVisible = false">取消</el-button>
        <el-button type="primary" :loading="roleSaving" :disabled="selectedRoles.length === 0" @click="saveRoles">
          保存角色
        </el-button>
      </template>
    </el-dialog>

    <!-- 账号状态 -->
    <el-dialog v-model="statusVisible" title="调整账号状态" width="480px" align-center>
      <div v-if="statusTarget" class="target-box">
        <strong>{{ statusTarget.username }}</strong>
        <span class="subtle">{{ statusTarget.statusText }}</span>
      </div>
      <el-form label-position="top">
        <el-form-item label="目标状态">
          <el-radio-group v-model="statusForm.status">
            <el-radio :value="UserStatus.Active">启用</el-radio>
            <el-radio :value="UserStatus.Disabled">禁用</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="操作原因">
          <el-input
            v-model="statusForm.reason"
            type="textarea"
            :rows="2"
            maxlength="255"
            placeholder="选填，将写入审计日志"
          />
        </el-form-item>
      </el-form>
      <div class="alert-strip alert-strip--warning">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          禁用会立即撤销该账号全部令牌。待审核账号需先通过主体审核才能启用。
        </div>
      </div>
      <template #footer>
        <el-button @click="statusVisible = false">取消</el-button>
        <el-button type="primary" :loading="statusSaving" @click="saveStatus">确认修改</el-button>
      </template>
    </el-dialog>

    <ConfirmDialog
      v-model="resetVisible"
      title="重置账号密码"
      :message="`确认重置「${resetTarget?.username || ''}」的登录密码？系统将生成一次性新密码，并使该账号立即下线。`"
      confirm-text="重置密码"
      :loading="resetting"
      @confirm="confirmReset"
    />

    <el-dialog v-model="resultVisible" title="密码重置结果" width="480px" align-center :close-on-click-modal="false">
      <div class="alert-strip alert-strip--danger">
        <el-icon class="alert-strip__icon"><WarningFilled /></el-icon>
        <div class="alert-strip__body">
          新密码仅在此处展示一次，关闭后无法再次查看。请立即复制并通过安全渠道交给账号本人。
        </div>
      </div>
      <div class="password-result">
        <span class="subtle">新密码</span>
        <div class="password-result__value">
          <span class="mono">{{ newPassword }}</span>
          <el-button size="small" type="primary" plain @click="copyPassword">
            <el-icon><CopyDocument /></el-icon>
            复制
          </el-button>
        </div>
      </div>
      <template #footer>
        <el-button type="primary" @click="resultVisible = false">我已复制并关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { CopyDocument, Refresh, WarningFilled } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import PageTable from '@/components/PageTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import ConfirmDialog from '@/components/ConfirmDialog.vue'
import { systemApi } from '@/api/system'
import { showError } from '@/api/error'
import {
  UserStatus,
  type UserAdmin,
  type UserAdminQuery,
} from '@/api/types'
import type { TagType } from '@/constants/enums'
import { roleMeta, roleOptions, userStatusOptions } from '@/constants/enums'
import { useAuthStore } from '@/stores/auth'
import { usePagedList } from '@/composables/usePagedList'
import { copyText, formatDateTime } from '@/utils/format'

const auth = useAuthStore()

const {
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
} = usePagedList<UserAdmin, UserAdminQuery>(systemApi.users, {
  pageIndex: 1,
  pageSize: 10,
  keyword: '',
  role: undefined,
  status: undefined,
})

function roleTagType(role: string): TagType {
  return roleMeta[role]?.type ?? 'info'
}

/* ============================== 角色分配 ============================== */

const roleVisible = ref(false)
const roleSaving = ref(false)
const roleTarget = ref<UserAdmin | null>(null)
const selectedRoles = ref<string[]>([])

function openRoles(user: UserAdmin): void {
  roleTarget.value = user
  selectedRoles.value = [...user.roles]
  roleVisible.value = true
}

async function saveRoles(): Promise<void> {
  if (!roleTarget.value) {
    return
  }
  if (selectedRoles.value.length === 0) {
    ElMessage.warning('至少保留一个角色')
    return
  }
  roleSaving.value = true
  try {
    await systemApi.assignRoles(roleTarget.value.id, { roles: selectedRoles.value })
    ElMessage.success('角色已更新，目标账号需重新登录')
    roleVisible.value = false
    await load()
  } catch (err) {
    showError(err, '角色分配失败')
  } finally {
    roleSaving.value = false
  }
}

/* ============================== 账号状态 ============================== */

const statusVisible = ref(false)
const statusSaving = ref(false)
const statusTarget = ref<UserAdmin | null>(null)
const statusForm = reactive<{ status: UserStatus; reason: string }>({
  status: UserStatus.Active,
  reason: '',
})

function openStatus(user: UserAdmin): void {
  statusTarget.value = user
  statusForm.status = user.status === UserStatus.Disabled ? UserStatus.Active : UserStatus.Disabled
  statusForm.reason = ''
  statusVisible.value = true
}

async function saveStatus(): Promise<void> {
  if (!statusTarget.value) {
    return
  }
  statusSaving.value = true
  try {
    await systemApi.setStatus(statusTarget.value.id, {
      status: statusForm.status,
      reason: statusForm.reason.trim() || undefined,
    })
    ElMessage.success('账号状态已更新')
    statusVisible.value = false
    await load()
  } catch (err) {
    showError(err, '账号状态更新失败')
  } finally {
    statusSaving.value = false
  }
}

/* ============================== 重置密码 ============================== */

const resetVisible = ref(false)
const resetting = ref(false)
const resetTarget = ref<UserAdmin | null>(null)
const resultVisible = ref(false)
const newPassword = ref('')

function askReset(user: UserAdmin): void {
  resetTarget.value = user
  resetVisible.value = true
}

async function confirmReset(): Promise<void> {
  if (!resetTarget.value) {
    return
  }
  resetting.value = true
  try {
    const result = await systemApi.resetPassword(resetTarget.value.id)
    newPassword.value = result.newPassword
    resetVisible.value = false
    resultVisible.value = true
    await load()
  } catch (err) {
    showError(err, '密码重置失败')
  } finally {
    resetting.value = false
  }
}

async function copyPassword(): Promise<void> {
  const ok = await copyText(newPassword.value)
  ElMessage[ok ? 'success' : 'error'](ok ? '新密码已复制' : '复制失败，请手动选择复制')
}
</script>

<style scoped>
.user-cell {
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.user-cell strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.target-box {
  display: flex;
  align-items: baseline;
  gap: 10px;
  padding: 10px 14px;
  border-radius: 9px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
  margin-bottom: 16px;
}

.target-box strong {
  font-size: 14px;
  color: var(--fs-ink);
}

.role-group {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
}

.role-group :deep(.el-checkbox) {
  margin-right: 0;
  height: 38px;
  border-radius: 8px;
}

.mt-12 {
  margin-top: 12px;
}

.password-result {
  margin-top: 16px;
  padding: 14px;
  border-radius: 10px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
}

.password-result__value {
  margin-top: 6px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.password-result__value .mono {
  font-size: 18px;
  letter-spacing: 1px;
  color: var(--fs-ink);
  font-weight: 600;
  word-break: break-all;
}
</style>
