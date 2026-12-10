<template>
  <div class="register-page">
    <header class="register-header">
      <BrandLogo />
      <div class="register-header__links">
        <span class="muted">已有账号？</span>
        <el-button link type="primary" @click="router.push('/login')">直接登录</el-button>
      </div>
    </header>

    <main class="register-main">
      <section class="register-intro">
        <InfoTip class="register-intro__tip" title="信息保护说明">
          注册信息用于身份核验和业务办理，手机号、证件号等信息会经过保护后展示。
        </InfoTip>
        <p class="register-intro__eyebrow">ACCOUNT REGISTRATION</p>
        <h1>加入可信的食品溯源网络</h1>
        <p class="register-intro__desc">
          消费者注册后可查询溯源信息并接收召回通知；农户、生产企业与检测机构注册后需提交主体资质，由监管人员审核通过后开通业务权限。
        </p>

        <div class="register-intro__roles">
          <div v-for="role in roleCards" :key="role.title" class="role-card">
            <div class="role-card__icon">
              <el-icon :size="18"><component :is="role.icon" /></el-icon>
            </div>
            <div>
              <h3>{{ role.title }}</h3>
              <p>{{ role.desc }}</p>
            </div>
          </div>
        </div>
      </section>

      <section class="register-card">
        <el-tabs v-model="mode" class="register-tabs" @tab-change="handleTabChange">
          <el-tab-pane label="消费者注册" name="consumer" />
          <el-tab-pane label="主体注册" name="subject" />
        </el-tabs>

        <div class="register-card__hint">
          <template v-if="mode === 'consumer'">
            消费者账号注册后可立即登录，用于溯源查询、查看召回通知与个人资料。
          </template>
          <template v-else>
            主体账号需填写真实资质信息，提交后进入待审核状态，监管人员审核通过后方可登录。
          </template>
        </div>

        <el-form
          ref="formRef"
          :model="form"
          :rules="rules" :validate-on-rule-change="false"
          label-position="top"
          size="large"
          @submit.prevent="submit"
        >
          <div class="form-grid">
            <el-form-item label="用户名" prop="userName">
              <el-input v-model="form.userName" placeholder="字母、数字或下划线，3~50 位" clearable />
            </el-form-item>
            <el-form-item label="真实姓名 / 联系人" prop="realName">
              <el-input v-model="form.realName" placeholder="选填，最多 50 个字符" clearable />
            </el-form-item>
          </div>

          <div class="form-grid">
            <el-form-item label="密码" prop="password">
              <el-input v-model="form.password" type="password" show-password placeholder="8~128 位，需含字母与数字" />
            </el-form-item>
            <el-form-item label="确认密码" prop="confirmPassword">
              <el-input v-model="form.confirmPassword" type="password" show-password placeholder="请再次输入密码" />
            </el-form-item>
          </div>

          <template v-if="mode === 'subject'">
            <el-divider content-position="left">主体信息</el-divider>

            <div class="form-grid">
              <el-form-item label="主体类型" prop="subjectType">
                <el-select v-model="form.subjectType" placeholder="请选择主体类型" class="w-full">
                  <el-option
                    v-for="option in subjectTypeOptions"
                    :key="option.value"
                    :label="option.label"
                    :value="option.value"
                  />
                </el-select>
              </el-form-item>
              <el-form-item label="主体名称" prop="subjectName">
                <el-input v-model="form.subjectName" placeholder="营业执照或登记名称" clearable />
              </el-form-item>
            </div>

            <div class="form-grid">
              <el-form-item label="营业执照 / 资质编号" prop="licenseNo">
                <el-input v-model="form.licenseNo" placeholder="选填，最多 50 个字符" clearable />
              </el-form-item>
              <el-form-item label="联系电话" prop="contactPhone">
                <el-input v-model="form.contactPhone" placeholder="选填，手机号或座机" clearable />
              </el-form-item>
            </div>

            <el-form-item label="主体地址" prop="address">
              <el-input v-model="form.address" placeholder="选填，详细经营地址" clearable />
            </el-form-item>
          </template>

          <el-alert v-if="submitError" :title="submitError" type="error" :closable="false" show-icon class="mb-14" />

          <el-button type="primary" size="large" class="register-submit" :loading="submitting" @click="submit">
            {{ mode === 'consumer' ? '注册消费者账号' : '提交主体注册申请' }}
          </el-button>
        </el-form>

        <p class="register-card__agreement">
          注册即表示你确认提交的信息真实有效，并同意平台记录必要的审计日志。
        </p>
      </section>
    </main>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import {
  OfficeBuilding,
  ShoppingCart,
  UserFilled,
} from '@element-plus/icons-vue'
import BrandLogo from '@/components/layout/BrandLogo.vue'
import InfoTip from '@/components/InfoTip.vue'
import { authApi } from '@/api/auth'
import { resolveErrorMessage, showError } from '@/api/error'
import { SubjectType, type RegisterSubjectRequest } from '@/api/types'
import { subjectTypeOptions } from '@/constants/enums'
import { isValidPassword, isValidUsername } from '@/utils/validate'

type RegisterMode = 'consumer' | 'subject'

interface RegisterForm {
  userName: string
  password: string
  confirmPassword: string
  realName: string
  subjectType: SubjectType | undefined
  subjectName: string
  licenseNo: string
  address: string
  contactPhone: string
}

const router = useRouter()
const formRef = ref<FormInstance>()
const mode = ref<RegisterMode>('consumer')
const submitting = ref(false)
const submitError = ref('')

const form = reactive<RegisterForm>({
  userName: '',
  password: '',
  confirmPassword: '',
  realName: '',
  subjectType: undefined,
  subjectName: '',
  licenseNo: '',
  address: '',
  contactPhone: '',
})

const roleCards = [
  { title: '农户 / 生产企业', desc: '维护主体与产品档案，登记批次、采集环节并生成溯源码。', icon: OfficeBuilding },
  { title: '检测机构', desc: '为已授权批次上传检测报告，由监管核验后对外展示。', icon: UserFilled },
  { title: '消费者', desc: '扫码查询全流程溯源信息，接收进行中的召回警示。', icon: ShoppingCart },
]

const validateConfirm = (_rule: unknown, value: string, callback: (error?: Error) => void): void => {
  if (!value) {
    callback(new Error('请再次输入密码'))
    return
  }
  if (value !== form.password) {
    callback(new Error('两次输入的密码不一致'))
    return
  }
  callback()
}

const rules = computed<FormRules>(() => ({
  userName: [
    { required: true, message: '请输入用户名', trigger: 'submit' },
    {
      validator: (_rule, value: string, callback) => {
        if (!value) {
          callback(new Error('请输入用户名'))
          return
        }
        if (!isValidUsername(value)) {
          callback(new Error('用户名只能包含字母、数字与下划线，长度 3~50 个字符'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  password: [
    { required: true, message: '请输入密码', trigger: 'submit' },
    {
      validator: (_rule, value: string, callback) => {
        if (!value) {
          callback(new Error('请输入密码'))
          return
        }
        if (!isValidPassword(value)) {
          callback(new Error('密码需为 8~128 位，且同时包含字母与数字'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  confirmPassword: [
    { required: true, message: '请再次输入密码', trigger: 'submit' },
    { validator: validateConfirm, trigger: 'submit' },
  ],
  realName: [{ max: 50, message: '姓名不能超过 50 个字符', trigger: 'submit' }],
  subjectType: [
    {
      required: mode.value === 'subject',
      message: '请选择主体类型',
      trigger: 'submit',
    },
  ],
  subjectName: [
    {
      required: mode.value === 'subject',
      message: '请输入主体名称',
      trigger: 'submit',
    },
    {
      min: 2,
      max: 100,
      message: '主体名称长度需在 2~100 个字符之间',
      trigger: 'submit',
    },
  ],
  licenseNo: [{ max: 50, message: '资质编号不能超过 50 个字符', trigger: 'submit' }],
  address: [{ max: 255, message: '地址不能超过 255 个字符', trigger: 'submit' }],
  contactPhone: [
    {
      pattern: /^[0-9+\-\s]{6,20}$/,
      message: '请输入 6~20 位的联系电话',
      trigger: 'submit',
    },
  ],
}))

function handleTabChange(): void {
  submitError.value = ''
  formRef.value?.clearValidate()
}

function normalizeOptional(value: string): string | undefined {
  const trimmed = value.trim()
  return trimmed ? trimmed : undefined
}

async function submit(): Promise<void> {
  if (!formRef.value) {
    return
  }
  submitError.value = ''
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }

  submitting.value = true
  try {
    if (mode.value === 'consumer') {
      await authApi.register({
        userName: form.userName.trim(),
        password: form.password,
        confirmPassword: form.confirmPassword,
        realName: normalizeOptional(form.realName),
      })
      await ElMessageBox.alert('消费者账号注册成功，请使用新账号登录。', '注册成功', {
        confirmButtonText: '去登录',
        type: 'success',
      })
      await router.replace('/login')
      return
    }

    if (!form.subjectType) {
      submitError.value = '请选择主体类型'
      return
    }

    const payload: RegisterSubjectRequest = {
      userName: form.userName.trim(),
      password: form.password,
      confirmPassword: form.confirmPassword,
      realName: normalizeOptional(form.realName),
      subjectType: form.subjectType,
      subjectName: form.subjectName.trim(),
      licenseNo: normalizeOptional(form.licenseNo),
      address: normalizeOptional(form.address),
      contactPhone: normalizeOptional(form.contactPhone),
    }
    await authApi.registerSubject(payload)
    await ElMessageBox.alert(
      '主体注册申请已提交。账号当前处于待审核状态，监管人员审核通过后即可登录，请留意审核意见。',
      '提交成功',
      { confirmButtonText: '返回登录', type: 'success' },
    )
    await router.replace('/login')
  } catch (error) {
    submitError.value = resolveErrorMessage(error, '注册失败，请稍后重试')
    showError(error, submitError.value)
  } finally {
    submitting.value = false
  }
}
</script>

<style scoped>
.register-page {
  min-height: 100vh;
  background:
    radial-gradient(circle at 8% 0%, rgba(14, 118, 110, 0.09), transparent 38%),
    var(--fs-bg);
}

.register-header {
  max-width: 1180px;
  margin: 0 auto;
  padding: 22px 28px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
}

.register-header__links {
  display: flex;
  align-items: center;
  gap: 4px;
  font-size: 13px;
}

.register-main {
  max-width: 1180px;
  margin: 0 auto;
  padding: 20px 28px 60px;
  display: grid;
  grid-template-columns: minmax(0, 0.92fr) minmax(0, 1.08fr);
  gap: 46px;
  align-items: start;
}

.register-intro {
  padding-top: 26px;
  position: sticky;
  top: 100px;
}

.register-intro__tip {
  position: absolute;
  top: 20px;
  right: 0;
}

.register-intro__eyebrow {
  font-size: 10.5px;
  letter-spacing: 3px;
  color: var(--fs-primary);
  font-weight: 650;
  margin-bottom: 12px;
}

.register-intro h1 {
  font-size: 32px;
  line-height: 1.35;
  color: var(--fs-ink);
  font-weight: 750;
  letter-spacing: 0.5px;
}

.register-intro__desc {
  margin-top: 14px;
  font-size: 13.5px;
  line-height: 1.9;
  color: var(--fs-muted);
  max-width: 460px;
}

.register-intro__roles {
  margin-top: 26px;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.role-card {
  display: flex;
  gap: 12px;
  padding: 14px 16px;
  border-radius: 12px;
  background: #fff;
  border: 1px solid var(--fs-border);
  box-shadow: var(--fs-shadow);
}

.role-card__icon {
  flex: 0 0 auto;
  width: 38px;
  height: 38px;
  border-radius: 10px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
}

.role-card h3 {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 650;
}

.role-card p {
  margin-top: 3px;
  font-size: 12.5px;
  color: var(--fs-muted);
  line-height: 1.65;
}

.register-card {
  background: #fff;
  border: 1px solid var(--fs-border);
  border-radius: 18px;
  box-shadow: 0 24px 60px rgba(13, 52, 47, 0.07);
  padding: 24px 30px 26px;
}

.register-tabs :deep(.el-tabs__header) {
  margin-bottom: 12px;
}

.register-tabs :deep(.el-tabs__item) {
  font-size: 15px;
  height: 42px;
}

.register-card__hint {
  font-size: 12.5px;
  color: var(--fs-muted);
  line-height: 1.7;
  padding: 9px 12px;
  background: var(--fs-primary-050);
  border-radius: 8px;
  margin-bottom: 18px;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

.register-card :deep(.el-form-item) {
  margin-bottom: 16px;
}

.register-card :deep(.el-divider) {
  margin: 4px 0 18px;
}

.register-card :deep(.el-divider__text) {
  font-size: 12px;
  color: var(--fs-muted);
  background: #fff;
  padding-right: 10px;
}

.register-submit {
  width: 100%;
  height: 44px;
  font-size: 15px;
  letter-spacing: 1px;
  margin-top: 2px;
}

.register-card__agreement {
  margin-top: 14px;
  text-align: center;
  font-size: 11.5px;
  color: var(--fs-subtle);
  line-height: 1.7;
}

.mb-14 {
  margin-bottom: 14px;
}

@media (max-width: 960px) {
  .register-main {
    grid-template-columns: 1fr;
    gap: 22px;
    padding: 10px 16px 40px;
  }

  .register-intro {
    position: static;
    padding-top: 0;
  }

  .register-intro h1 {
    font-size: 25px;
  }

  .register-intro__roles {
    display: none;
  }

  .register-header {
    padding: 16px;
  }
}

@media (max-width: 560px) {
  .form-grid {
    grid-template-columns: 1fr;
  }

  .register-card {
    padding: 18px 16px 20px;
  }
}
</style>
