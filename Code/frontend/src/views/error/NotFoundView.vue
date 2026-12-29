<template>
  <div class="error-page">
    <div class="error-page__code">404</div>
    <h1>页面不存在</h1>
    <p>你访问的地址可能已被移除、输入有误，或对应的业务记录不存在。</p>
    <div class="error-page__actions">
      <el-button type="primary" @click="router.push('/')">返回首页</el-button>
      <el-button @click="router.push('/trace')">溯源查询</el-button>
      <el-button text @click="router.back()">返回上一页</el-button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { useRouter } from 'vue-router'

const router = useRouter()
</script>

<style scoped>
.error-page {
  min-height: 100vh;
  padding: 100px 24px;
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
  max-width: 540px;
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
</style>
