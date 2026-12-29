<template>
  <div class="error-page">
    <div class="error-page__code">403</div>
    <h1>没有访问该页面的权限</h1>
    <p>
      当前账号
      <template v-if="auth.isLoggedIn">
        （{{ auth.displayName }} · {{ auth.mainRoleLabel }}）
      </template>
      当前账号暂时无法使用此功能。如需访问，请联系管理员。
    </p>
    <div class="error-page__actions">
      <el-button @click="router.back()">返回上一页</el-button>
      <el-button type="primary" @click="goWorkspace">返回工作台</el-button>
      <el-button text @click="router.push('/')">平台首页</el-button>
    </div>
    <p class="error-page__hint">
      角色权限说明：农户 / 企业 / 检测机构仅能维护本主体数据；监管人员负责审核、召回与链校验；管理员拥有系统管理能力。
    </p>
  </div>
</template>

<script setup lang="ts">
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { defaultRouteFor } from '@/router'

const router = useRouter()
const auth = useAuthStore()

function goWorkspace(): void {
  void router.push(auth.isLoggedIn ? defaultRouteFor(auth.roles) : '/login')
}
</script>

<style scoped>
.error-page {
  min-height: 100vh;
  padding: 80px 24px;
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  background:
    radial-gradient(circle at 50% 0%, rgba(14, 118, 110, 0.1), transparent 46%),
    var(--fs-bg);
}

.error-page__code {
  font-size: 86px;
  font-weight: 800;
  letter-spacing: 4px;
  line-height: 1;
  color: transparent;
  background: linear-gradient(140deg, #16897e, #0a5b55 70%);
  -webkit-background-clip: text;
  background-clip: text;
  opacity: 0.9;
}

.error-page h1 {
  margin-top: 14px;
  font-size: 22px;
  color: var(--fs-ink);
}

.error-page p {
  margin-top: 12px;
  max-width: 600px;
  color: var(--fs-muted);
  font-size: 13.5px;
  line-height: 1.8;
}

.error-page__actions {
  margin-top: 24px;
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
  justify-content: center;
}

.error-page__hint {
  margin-top: 34px;
  padding-top: 18px;
  border-top: 1px dashed var(--fs-border-strong);
  font-size: 12px;
  color: var(--fs-subtle);
}
</style>
