<template>
  <div class="login-page">
    <aside class="login-aside">
      <BrandLogo light to="/" />
      <div class="login-aside__middle">
        <div class="login-aside__content">
        <p class="login-aside__eyebrow">FOOD SAFETY ON CHAIN</p>
        <h1>让每一份食品<br />都有可信的来路</h1>
        <p class="login-aside__desc">
          从种植养殖、加工仓储到物流销售，关键环节逐个写入哈希链。监管、企业与消费者共用同一条可信数据链。
        </p>

        <ul class="login-aside__points">
          <li>
            <span class="login-aside__dot" />
            重要记录可进行完整性校验
          </li>
          <li>
            <span class="login-aside__dot" />
            按角色分级授权，主体数据互不可见
          </li>
          <li>
            <span class="login-aside__dot" />
            一物一码，公开查询自动脱敏
          </li>
        </ul>
      </div>

      <div class="login-chain" aria-label="溯源流程：批次创建、环节采集、检测核验、召回通知">
        <div v-for="(node, index) in chainNodes" :key="node" class="login-chain__node">
          <span class="login-chain__index">{{ index + 1 }}</span>
          <span>{{ node }}</span>
        </div>
      </div>
      </div>

      <p class="login-aside__foot">基于哈希链的食品安全溯源平台 · 课程设计演示系统</p>
    </aside>

    <main class="login-main">
      <div class="login-card">
        <div class="login-card__head">
          <h2>账号登录</h2>
          <p>请使用已分配的账号进入对应工作台</p>
        </div>

        <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top" size="large" @submit.prevent="submit">
          <el-form-item label="用户名" prop="userName">
            <el-input v-model="form.userName" placeholder="请输入用户名" autocomplete="username" clearable>
              <template #prefix>
                <el-icon><User /></el-icon>
              </template>
            </el-input>
          </el-form-item>

          <el-form-item label="密码" prop="password">
            <el-input
              v-model="form.password"
              type="password"
              placeholder="请输入密码"
              autocomplete="current-password"
              show-password
            >
              <template #prefix>
                <el-icon><Lock /></el-icon>
              </template>
            </el-input>
          </el-form-item>

          <el-form-item label="图形验证码" prop="captchaCode">
            <div class="captcha-row">
              <el-input
                v-model="form.captchaCode"
                placeholder="请输入验证码"
                maxlength="4"
                autocomplete="off"
                class="captcha-row__input"
                @keyup.enter="submit"
              />
              <button class="captcha-box" type="button" :disabled="captchaLoading" @click="loadCaptcha">
                <img v-if="captcha?.image" :src="captcha.image" alt="图形验证码" class="captcha-box__image" />
                <span v-else class="captcha-box__placeholder">
                  <el-icon v-if="captchaLoading" class="is-loading"><Loading /></el-icon>
                  <template v-else>获取验证码</template>
                </span>
              </button>
            </div>
          </el-form-item>

          <div class="login-card__meta">
            <span v-if="captchaError" class="text-danger">{{ captchaError }}</span>
            <span v-else class="subtle">验证码 5 分钟内有效，点击图片可刷新</span>
            <el-button link type="primary" :disabled="captchaLoading" @click="loadCaptcha">刷新验证码</el-button>
          </div>

          <el-button type="primary" size="large" class="login-submit" :loading="auth.loading" @click="submit">
            登 录
          </el-button>
        </el-form>

        <div class="login-card__footer">
          <span>还没有账号？</span>
          <router-link to="/register">注册消费者 / 主体账号</router-link>
          <span class="login-card__divider">·</span>
          <router-link to="/trace">免登录溯源查询</router-link>
        </div>

        <div class="demo-accounts">
          <div class="demo-accounts__head">
            <span>演示账号（点击填入）</span>
            <span class="subtle">注册主体账号需监管审核后才能登录</span>
          </div>
          <div class="demo-accounts__grid">
            <button
              v-for="account in demoAccounts"
              :key="account.userName"
              type="button"
              class="demo-account"
              @click="fillAccount(account)"
            >
              <span class="demo-account__role">{{ account.role }}</span>
              <span class="demo-account__name mono">{{ account.userName }}</span>
            </button>
          </div>
        </div>
      </div>

      <p class="login-main__tip">
        请妥善保管账号和密码，使用完成后及时退出登录。
      </p>
    </main>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Loading, Lock, User } from '@element-plus/icons-vue'
import BrandLogo from '@/components/layout/BrandLogo.vue'
import { authApi } from '@/api/auth'
import { resolveErrorMessage, showError } from '@/api/error'
import type { CaptchaResponse, LoginRequest } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notification'
import { defaultRouteFor } from '@/router'

interface DemoAccount {
  role: string
  userName: string
  password?: string
}

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const notifications = useNotificationStore()

const formRef = ref<FormInstance>()
const captcha = ref<CaptchaResponse | null>(null)
const captchaLoading = ref(false)
const captchaError = ref('')

const form = reactive<LoginRequest>({
  userName: '',
  password: '',
  captchaId: '',
  captchaCode: '',
})

const rules: FormRules = {
  userName: [
    { required: true, message: '请输入用户名', trigger: 'submit' },
    { min: 3, max: 50, message: '用户名长度需在 3~50 个字符之间', trigger: 'submit' },
  ],
  password: [
    { required: true, message: '请输入密码', trigger: 'submit' },
    { min: 8, max: 128, message: '密码长度需在 8~128 个字符之间', trigger: 'submit' },
  ],
  captchaCode: [{ required: true, message: '请输入验证码', trigger: 'submit' }],
}

// 演示密码只从本地环境变量读取，不写入仓库；未配置时仅填入账号，由使用者手动输入密码
const demoPassword = import.meta.env.VITE_DEMO_PASSWORD ?? ''
const adminPassword = import.meta.env.VITE_ADMIN_PASSWORD ?? ''

const demoAccounts: DemoAccount[] = [
  { role: '管理员', userName: 'admin', password: adminPassword },
  { role: '监管人员', userName: 'regulator1', password: demoPassword },
  { role: '农户', userName: 'farmer1', password: demoPassword },
  { role: '生产企业', userName: 'enterprise1', password: demoPassword },
  { role: '检测机构', userName: 'inspector1', password: demoPassword },
  { role: '消费者', userName: 'consumer1', password: demoPassword },
]

const chainNodes = ['批次创建', '环节采集', '检测核验', '召回通知']

async function loadCaptcha(): Promise<void> {
  captchaLoading.value = true
  captchaError.value = ''
  try {
    const result = await authApi.captcha()
    captcha.value = result
    form.captchaId = result.captchaId
    form.captchaCode = ''
  } catch (error) {
    captcha.value = null
    captchaError.value = resolveErrorMessage(error, '验证码加载失败，请刷新重试')
  } finally {
    captchaLoading.value = false
  }
}

function fillAccount(account: DemoAccount): void {
  form.userName = account.userName
  form.password = account.password ?? ''
  ElMessage.info(account.password
    ? `已填入${account.role}演示账号，请输入验证码后登录`
    : `已填入${account.role}账号，请输入密码与验证码`)
}

function safeRedirect(): string | null {
  const value = route.query.redirect
  if (typeof value === 'string' && value.startsWith('/') && !value.startsWith('//')) {
    return value
  }
  return null
}

async function submit(): Promise<void> {
  if (!formRef.value) {
    return
  }
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }
  if (!form.captchaId) {
    ElMessage.warning('请先获取验证码')
    await loadCaptcha()
    return
  }

  try {
    await auth.login({
      ...form,
      userName: form.userName.trim(),
      captchaCode: form.captchaCode.trim().toUpperCase(),
    })
    await notifications.fetchMine(true)
    ElMessage.success(`欢迎回来，${auth.displayName}`)
    await router.replace(safeRedirect() ?? defaultRouteFor(auth.roles))
  } catch (error) {
    showError(error, '登录失败，请检查账号与验证码')
    // 验证码为一次性使用，失败后立即刷新
    await loadCaptcha()
  }
}

onMounted(() => {
  void loadCaptcha()
})
</script>

<style scoped>
.login-page {
  min-height: 100vh;
  display: grid;
  grid-template-columns: minmax(0, 1.05fr) minmax(0, 1fr);
  background: var(--fs-bg);
}

/* ============================== 左侧品牌区 ============================== */

.login-aside {
  position: relative;
  padding: 34px 48px 30px;
  display: flex;
  flex-direction: column;
  color: #e8f7f3;
  background:
    radial-gradient(circle at 82% 12%, rgba(63, 178, 159, 0.22), transparent 42%),
    linear-gradient(158deg, #072522 0%, #0a3732 52%, #0b443c 100%);
  overflow: hidden;
}

.login-aside::after {
  content: '';
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(rgba(255, 255, 255, 0.035) 1px, transparent 1px),
    linear-gradient(90deg, rgba(255, 255, 255, 0.035) 1px, transparent 1px);
  background-size: 46px 46px;
  mask-image: radial-gradient(circle at 60% 50%, #000 20%, transparent 78%);
  pointer-events: none;
}

.login-aside__middle {
  position: relative;
  z-index: 1;
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: center;
  gap: 30px;
  min-height: 0;
}

.login-aside__content {
  position: relative;
  z-index: 1;
  max-width: 500px;
}

.login-aside__eyebrow {
  font-size: 10.5px;
  letter-spacing: 3px;
  color: rgba(159, 227, 216, 0.7);
  font-weight: 600;
  margin-bottom: 14px;
}

.login-aside h1 {
  font-size: 38px;
  line-height: 1.28;
  font-weight: 700;
  letter-spacing: 1px;
  color: #f4fdfb;
}

.login-aside__desc {
  margin-top: 16px;
  font-size: 13.5px;
  line-height: 1.9;
  color: rgba(222, 243, 238, 0.66);
  max-width: 430px;
}

.login-aside__points {
  list-style: none;
  margin: 22px 0 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.login-aside__points li {
  display: flex;
  align-items: flex-start;
  gap: 9px;
  font-size: 12.5px;
  color: rgba(222, 243, 238, 0.76);
  line-height: 1.6;
}

.login-aside__dot {
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: #63c9b7;
  margin-top: 8px;
  flex: 0 0 auto;
}

.login-chain {
  position: relative;
  z-index: 1;
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 0;
  margin-bottom: 22px;
}

.login-chain__node {
  display: flex;
  align-items: center;
  position: relative;
  gap: 7px;
  min-width: 0;
  padding: 9px 18px 9px 0;
  font-size: 11.5px;
  color: rgba(226, 246, 241, 0.88);
}

.login-chain__node:not(:last-child)::after {
  content: '→';
  position: absolute;
  right: 8px;
  color: #63c9b7;
  font-size: 18px;
  line-height: 1;
}

.login-chain__index {
  width: 18px;
  height: 18px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  background: rgba(99, 201, 183, 0.16);
  color: #8de3d3;
  font-size: 10px;
  font-weight: 700;
  flex: 0 0 auto;
}

.login-aside__foot {
  position: relative;
  z-index: 1;
  margin-top: auto;
  font-size: 11px;
  color: rgba(206, 235, 228, 0.36);
  letter-spacing: 0.4px;
}

/* ============================== 右侧表单 ============================== */

.login-main {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 40px 28px;
}

.login-card {
  width: 100%;
  max-width: 430px;
  background: #fff;
  border: 1px solid var(--fs-border);
  border-radius: 18px;
  box-shadow: 0 24px 60px rgba(13, 52, 47, 0.08);
  padding: 32px 34px 26px;
}

.login-card__head h2 {
  font-size: 23px;
  color: var(--fs-ink);
  font-weight: 700;
  letter-spacing: 0.5px;
}

.login-card__head p {
  margin-top: 6px;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.login-card :deep(.el-form) {
  margin-top: 22px;
}

.login-card :deep(.el-form-item) {
  margin-bottom: 18px;
}

.captcha-row {
  display: flex;
  gap: 10px;
  width: 100%;
}

.captcha-row__input {
  flex: 1;
}

.captcha-box {
  flex: 0 0 124px;
  height: 40px;
  border: 1px solid var(--fs-border);
  border-radius: 8px;
  background: #f4f8f7;
  padding: 0;
  overflow: hidden;
  cursor: pointer;
  display: grid;
  place-items: center;
  transition: border-color 0.18s ease;
}

.captcha-box:hover {
  border-color: #a9cfc9;
}

.captcha-box:disabled {
  cursor: wait;
}

.captcha-box__image {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.captcha-box__placeholder {
  font-size: 12px;
  color: var(--fs-muted);
}

.login-card__meta {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  font-size: 12px;
  margin: -4px 0 16px;
}

.login-submit {
  width: 100%;
  height: 44px;
  font-size: 15px;
  letter-spacing: 6px;
  font-weight: 600;
}

.login-card__footer {
  margin-top: 18px;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  flex-wrap: wrap;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.login-card__divider {
  color: var(--fs-subtle);
}

.demo-accounts {
  margin-top: 22px;
  padding-top: 18px;
  border-top: 1px dashed var(--fs-border-strong);
}

.demo-accounts__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 12px;
  color: var(--fs-muted);
  margin-bottom: 10px;
}

.demo-accounts__grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 7px;
}

.demo-account {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 2px;
  padding: 7px 9px;
  border: 1px solid var(--fs-border);
  border-radius: 8px;
  background: #fbfdfc;
  cursor: pointer;
  transition: border-color 0.16s ease, background 0.16s ease;
  text-align: left;
}

.demo-account:hover {
  border-color: #b4d7d1;
  background: var(--fs-primary-050);
}

.demo-account__role {
  font-size: 11px;
  color: var(--fs-muted);
}

.demo-account__name {
  font-size: 12px;
  color: var(--fs-ink);
  font-weight: 600;
}

.login-main__tip {
  margin-top: 18px;
  max-width: 430px;
  font-size: 11.5px;
  color: var(--fs-subtle);
  text-align: center;
  line-height: 1.7;
}

@media (max-width: 960px) {
  .login-page {
    grid-template-columns: 1fr;
  }

  .login-aside {
    display: none;
  }

  .login-main {
    padding: 28px 16px;
    justify-content: flex-start;
  }
}

@media (max-width: 480px) {
  .login-card {
    padding: 24px 20px 20px;
  }

  .demo-accounts__grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .captcha-box {
    flex-basis: 108px;
  }
}
</style>
