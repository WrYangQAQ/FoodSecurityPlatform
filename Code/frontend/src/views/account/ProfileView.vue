<template>
  <div class="fs-page fs-page--narrow profile-page">
    <PageHeader title="个人中心" subtitle="查看账号资料与安全设置。">
      <template #actions>
        <el-tooltip content="刷新资料" placement="bottom">
          <el-button circle :loading="loading" aria-label="刷新资料" @click="load">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <ErrorState v-if="error" :message="error" @retry="load" />

    <div v-else-if="loading && !auth.user" class="panel profile-loading">
      <el-skeleton :rows="5" animated />
    </div>

    <template v-else>
      <!-- 账号概览 -->
      <section class="panel overview-card">
        <div class="overview-card__head">
          <span class="overview-card__label">账号概览</span>
          <StatusTag kind="userStatus" :value="auth.user?.status" :text="auth.user?.statusText" />
        </div>

        <div class="overview-card__main">
          <div class="profile-avatar">{{ avatarText }}</div>
          <div class="overview-card__identity">
            <h2>{{ auth.displayName }}</h2>
            <p class="overview-card__username mono">@{{ auth.user?.username }}</p>
            <div class="tag-row overview-card__roles">
              <StatusTag
                v-for="role in auth.roles"
                :key="role"
                kind="role"
                :value="role"
                :text="roleName(role)"
              />
            </div>
          </div>
        </div>
      </section>

      <div class="profile-grid">
        <!-- 基本资料 -->
        <section class="panel info-card">
          <div class="card-head">
            <div>
              <h3 class="card-head__title">基本资料</h3>
              <p class="card-head__desc">{{ auth.subject ? '账号身份与关联主体信息' : '账号身份信息' }}</p>
            </div>
            <el-button
              v-if="auth.subject && can.editSubject"
              link
              type="primary"
              size="small"
              @click="router.push('/subjects/mine')"
            >
              维护主体档案
              <el-icon><Right /></el-icon>
            </el-button>
          </div>

          <dl class="info-list">
            <div class="info-row">
              <dt>用户名</dt>
              <dd class="mono">{{ auth.user?.username || '—' }}</dd>
            </div>
            <div class="info-row">
              <dt>真实姓名</dt>
              <dd>{{ auth.user?.realName || '未填写' }}</dd>
            </div>
            <div class="info-row">
              <dt>角色</dt>
              <dd>{{ auth.roleLabels.length > 0 ? auth.roleLabels.join(' / ') : '—' }}</dd>
            </div>
            <template v-if="auth.subject">
              <div class="info-row">
                <dt>关联主体</dt>
                <dd>{{ auth.subject.name }}</dd>
              </div>
              <div class="info-row">
                <dt>主体编号</dt>
                <dd class="subject-id">
                  <span class="mono">{{ auth.subject.id }}</span>
                  <el-button link type="primary" size="small" @click="copySubjectId">
                    <el-icon><CopyDocument /></el-icon>
                    复制
                  </el-button>
                </dd>
              </div>
            </template>
          </dl>
        </section>

        <!-- 账号安全 -->
        <section class="panel security-card">
          <div class="card-head">
            <div>
              <h3 class="card-head__title">账号安全</h3>
              <p class="card-head__desc">管理登录密码与登录状态</p>
            </div>
          </div>

          <div class="security-list">
            <div class="security-item">
              <div class="security-item__icon">
                <el-icon><Lock /></el-icon>
              </div>
              <div class="security-item__main">
                <strong>登录密码</strong>
                <p>建议定期更换密码，修改后需要使用新密码重新登录。</p>
              </div>
              <el-button link type="primary" size="small" @click="openPasswordDialog">
                修改密码
              </el-button>
            </div>

            <div class="security-item security-item--logout">
              <div class="security-item__icon security-item__icon--muted">
                <el-icon><SwitchButton /></el-icon>
              </div>
              <div class="security-item__main">
                <strong>退出登录</strong>
                <p>退出后所有设备需要重新登录。</p>
              </div>
              <el-button link type="danger" size="small" @click="handleLogout">退出登录</el-button>
            </div>
          </div>
        </section>
      </div>
    </template>

    <!-- 修改密码 -->
    <el-dialog
      v-model="passwordVisible"
      width="min(480px, 92vw)"
      align-center
      :close-on-click-modal="false"
      @closed="resetPasswordForm"
    >
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">修改密码</span>
          <InfoTip title="密码修改说明">
            修改成功后全部登录状态将失效，需要使用新密码重新登录。密码不得与当前密码相同，且需包含字母与数字，长度 8~128 位。
          </InfoTip>
        </div>
      </template>

      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        @submit.prevent="submitPassword"
      >
        <el-form-item label="当前密码" prop="currentPassword">
          <el-input
            v-model="form.currentPassword"
            type="password"
            show-password
            placeholder="请输入当前登录密码"
            autocomplete="current-password"
          />
        </el-form-item>
        <el-form-item label="新密码" prop="newPassword">
          <el-input
            v-model="form.newPassword"
            type="password"
            show-password
            placeholder="8~128 位，需同时包含字母与数字"
            autocomplete="new-password"
          />
        </el-form-item>
        <el-form-item label="确认新密码" prop="confirmPassword">
          <el-input
            v-model="form.confirmPassword"
            type="password"
            show-password
            placeholder="请再次输入新密码"
            autocomplete="new-password"
            @keyup.enter="submitPassword"
          />
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button :disabled="submitting" @click="passwordVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="submitPassword">
          确认修改
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { CopyDocument, Lock, Refresh, Right, SwitchButton } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import StatusTag from '@/components/StatusTag.vue'
import ErrorState from '@/components/ErrorState.vue'
import { showError } from '@/api/error'
import type { ChangePasswordRequest } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notification'
import { roleName } from '@/constants/roles'
import { useConfirm } from '@/composables/useConfirm'
import { usePermission } from '@/composables/usePermission'
import { isValidPassword } from '@/utils/validate'
import { copyText } from '@/utils/format'
import { showLogoutResult } from '@/utils/logout'

const router = useRouter()
const auth = useAuthStore()
const notifications = useNotificationStore()
const { can } = usePermission()
const { confirm } = useConfirm()

const loading = ref(false)
const error = ref('')
const submitting = ref(false)
const passwordVisible = ref(false)
const formRef = ref<FormInstance>()

const form = reactive<ChangePasswordRequest>({
  currentPassword: '',
  newPassword: '',
  confirmPassword: '',
})

const avatarText = computed(() => (auth.displayName || '用户').slice(0, 1))

// 复制当前账号关联的主体编号，便于提供批次参与授权
async function copySubjectId(): Promise<void> {
  if (!auth.subject) {
    return
  }
  const ok = await copyText(String(auth.subject.id))
  ElMessage[ok ? 'success' : 'error'](ok ? '主体编号已复制' : '复制失败，请手动记录主体编号')
}

const validateConfirm = (_rule: unknown, value: string, callback: (error?: Error) => void): void => {
  if (!value) {
    callback(new Error('请再次输入新密码'))
    return
  }
  if (value !== form.newPassword) {
    callback(new Error('两次输入的新密码不一致'))
    return
  }
  callback()
}

const rules: FormRules = {
  currentPassword: [
    { required: true, message: '请输入当前密码', trigger: 'submit' },
    { min: 8, max: 128, message: '密码长度需在 8~128 位之间', trigger: 'submit' },
  ],
  newPassword: [
    { required: true, message: '请输入新密码', trigger: 'submit' },
    {
      validator: (_rule, value: string, callback) => {
        if (!value) {
          callback(new Error('请输入新密码'))
          return
        }
        if (!isValidPassword(value)) {
          callback(new Error('新密码需为 8~128 位，且同时包含字母与数字'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  confirmPassword: [
    { required: true, message: '请再次输入新密码', trigger: 'submit' },
    { validator: validateConfirm, trigger: 'submit' },
  ],
}

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    await auth.refreshProfile()
  } catch (err) {
    error.value = '账号资料加载失败，请稍后重试'
    showError(err, error.value)
  } finally {
    loading.value = false
  }
}

function openPasswordDialog(): void {
  resetPasswordForm()
  passwordVisible.value = true
}

function resetPasswordForm(): void {
  form.currentPassword = ''
  form.newPassword = ''
  form.confirmPassword = ''
  formRef.value?.clearValidate()
}

async function submitPassword(): Promise<void> {
  if (!formRef.value || submitting.value) {
    return
  }
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }

  submitting.value = true
  try {
    await auth.changePassword({ ...form })
    passwordVisible.value = false
    notifications.reset()
    ElMessage.success('密码修改成功，请使用新密码重新登录')
    await router.replace('/login')
  } catch (err) {
    showError(err, '密码修改失败')
  } finally {
    submitting.value = false
  }
}

async function handleLogout(): Promise<void> {
  const approved = await confirm({
    title: '退出登录',
    message: '确认退出当前账号？退出后所有设备需要重新登录。',
    confirmText: '退出登录',
  })
  if (!approved) {
    return
  }
  const serverConfirmed = await auth.logout()
  notifications.reset()
  showLogoutResult(serverConfirmed)
  await router.replace('/login')
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.profile-page {
  max-width: 980px;
}

.profile-loading {
  padding: 24px;
}

/* ============================== 账号概览 ============================== */

.overview-card {
  position: relative;
  overflow: hidden;
  padding: 20px 24px 22px;
  background:
    radial-gradient(circle at 92% 0%, rgba(37, 155, 140, 0.14), transparent 52%),
    linear-gradient(140deg, #f5fbf9, #ffffff 62%);
}

.overview-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.overview-card__label {
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 1.2px;
  color: var(--fs-muted);
}

.overview-card__main {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-top: 14px;
  min-width: 0;
}

.profile-avatar {
  width: 62px;
  height: 62px;
  border-radius: 18px;
  display: grid;
  place-items: center;
  font-size: 25px;
  font-weight: 700;
  color: #fff;
  background: linear-gradient(145deg, #16897e, #0a5b55);
  box-shadow: 0 10px 24px rgba(10, 91, 85, 0.2);
  flex: 0 0 auto;
}

.overview-card__identity {
  min-width: 0;
}

.overview-card__identity h2 {
  font-size: 22px;
  line-height: 1.35;
  font-weight: 700;
  color: var(--fs-ink);
  overflow-wrap: anywhere;
}

.overview-card__username {
  margin-top: 2px;
  font-size: 12.5px;
  color: var(--fs-muted);
  overflow-wrap: anywhere;
}

.overview-card__roles {
  margin-top: 8px;
}

/* ============================== 内容区 ============================== */

.profile-grid {
  display: grid;
  grid-template-columns: minmax(0, 1.12fr) minmax(0, 0.88fr);
  gap: 18px;
  /* 让两张卡片在同一行内等高，避免底部参差 */
  align-items: stretch;
  margin-top: 18px;
}

.info-card,
.security-card {
  height: 100%;
}

/* 全局 .panel + .panel 的纵向间距不适用于并排卡片 */
.profile-grid .panel + .panel {
  margin-top: 0;
}

.card-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 18px 22px 14px;
  border-bottom: 1px solid var(--fs-border);
}

.card-head__title {
  font-size: 15px;
  font-weight: 650;
  color: var(--fs-ink);
}

.card-head__desc {
  margin-top: 3px;
  font-size: 12.5px;
  color: var(--fs-muted);
  line-height: 1.6;
}

/* 基本资料 */

.info-list {
  margin: 0;
  padding: 4px 22px 14px;
}

.info-row {
  display: grid;
  grid-template-columns: 92px minmax(0, 1fr);
  align-items: center;
  gap: 16px;
  padding: 12px 0;
  border-bottom: 1px dashed var(--fs-border);
}

.info-row:last-child {
  border-bottom: none;
}

.info-row dt {
  font-size: 12.5px;
  color: var(--fs-muted);
}

.info-row dd {
  margin: 0;
  min-width: 0;
  font-size: 13.5px;
  color: var(--fs-ink);
  line-height: 1.6;
  overflow-wrap: anywhere;
}

.subject-id {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

/* 账号安全 */

.security-list {
  padding: 6px 22px 16px;
}

.security-item {
  display: flex;
  align-items: flex-start;
  gap: 12px;
  padding: 16px 0;
  border-bottom: 1px dashed var(--fs-border);
}

.security-item:last-child {
  border-bottom: none;
}

.security-item__icon {
  flex: 0 0 auto;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  display: grid;
  place-items: center;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
}

.security-item__icon--muted {
  color: var(--fs-muted);
  background: #f4f7f6;
}

.security-item__main {
  flex: 1;
  min-width: 0;
}

.security-item__main strong {
  display: block;
  font-size: 13.5px;
  font-weight: 600;
  color: var(--fs-ink);
}

.security-item__main p {
  margin-top: 3px;
  font-size: 12.5px;
  line-height: 1.65;
  color: var(--fs-muted);
}

.security-item > .el-button {
  flex: 0 0 auto;
  margin-top: 2px;
  /* 两个操作都使用 link 按钮并取消内边距，确保右侧文字对齐 */
  padding: 0;
}

.security-item--logout .security-item__main strong {
  color: var(--fs-text);
}

/* ============================== 修改密码弹窗 ============================== */

.password-dialog__tip {
  margin-bottom: 16px;
  padding: 10px 12px;
  border-radius: 8px;
  background: var(--fs-primary-050);
  color: #42605a;
  font-size: 12px;
  line-height: 1.65;
}

.password-dialog__note {
  display: flex;
  align-items: flex-start;
  gap: 7px;
  padding: 10px 12px;
  border-radius: 8px;
  background: #f7faf9;
  border: 1px solid var(--fs-border);
  color: var(--fs-muted);
  font-size: 12px;
  line-height: 1.65;
}

.password-dialog__note .el-icon {
  margin-top: 2px;
  flex: 0 0 auto;
}

:deep(.el-dialog .el-form-item) {
  margin-bottom: 16px;
}

/* ============================== 响应式 ============================== */

@media (max-width: 900px) {
  .profile-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 560px) {
  .overview-card {
    padding: 18px 18px 20px;
  }

  .overview-card__main {
    gap: 13px;
  }

  .profile-avatar {
    width: 52px;
    height: 52px;
    border-radius: 15px;
    font-size: 21px;
  }

  .overview-card__identity h2 {
    font-size: 19px;
  }

  .card-head {
    padding: 16px 16px 12px;
  }

  .info-list,
  .security-list {
    padding-left: 16px;
    padding-right: 16px;
  }

  .info-row {
    grid-template-columns: 80px minmax(0, 1fr);
    gap: 12px;
  }

  .security-item {
    flex-wrap: wrap;
  }

  .security-item__main {
    flex: 1 1 calc(100% - 48px);
  }

  .security-item > .el-button {
    margin-left: 48px;
    margin-top: 0;
  }
}
</style>
