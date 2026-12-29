<template>
  <div class="home">
    <!-- Hero -->
    <section class="hero">
      <div class="hero__grid">
        <div class="hero__content">
          <div class="hero__badge">
            <span class="hero__badge-dot" />
            食品来源可查询 · 生产过程可追溯
          </div>
          <h1 class="hero__title">
            从田间到餐桌，<br />
            每一步都有<span>可信存证</span>
          </h1>
          <p class="hero__desc">
            输入产品包装上的溯源码，即可了解食品的产地、生产过程、检测结果和召回信息，让每一次选择更安心。
          </p>

          <div class="hero__search">
            <el-input
              v-model="codeInput"
              size="large"
              placeholder="请输入产品包装上的溯源码，如 FT2026…"
              class="hero__input"
              clearable
              @keyup.enter="search"
            >
              <template #prefix>
                <el-icon><Search /></el-icon>
              </template>
            </el-input>
            <el-button type="primary" size="large" class="hero__search-btn" @click="search">
              立即查询
            </el-button>
          </div>

          <div class="hero__demo">
            <span class="hero__demo-label">演示溯源码</span>
            <button type="button" class="hero__demo-code mono" @click="useDemo">
              {{ DEMO_TRACE_CODE }}
            </button>
            <el-button link type="primary" size="small" @click="copyDemo">复制</el-button>
            <el-button link size="small" @click="useDemo">填入查询</el-button>
          </div>

          <div class="hero__actions">
            <template v-if="auth.isLoggedIn">
              <el-button type="primary" plain @click="goWorkspace">
                进入工作台
                <el-icon><Right /></el-icon>
              </el-button>
              <el-button text class="hero__link-light" @click="router.push('/notifications')">我的召回通知</el-button>
            </template>
            <template v-else>
              <el-button type="primary" plain @click="router.push('/login')">工作人员登录</el-button>
              <el-button text class="hero__link-light" @click="router.push('/register')">注册账号</el-button>
            </template>
          </div>
        </div>

        <div class="hero__visual">
          <div class="chain-card">
            <div class="chain-card__head">
              <div>
                <p class="chain-card__eyebrow">CHAIN OVERVIEW</p>
                <h2>食品溯源流程示意</h2>
              </div>
              <span class="chain-card__status">
                <el-icon><CircleCheckFilled /></el-icon>
                流程示意
              </span>
            </div>

            <div class="chain-card__nodes">
              <div v-for="(node, index) in chainNodes" :key="node.title" class="chain-node">
                <div class="chain-node__marker">
                  <span>{{ index + 1 }}</span>
                  <i v-if="index < chainNodes.length - 1" class="chain-node__line" />
                </div>
                <div class="chain-node__body">
                  <div class="chain-node__title">{{ node.title }}</div>
                  <div class="chain-node__meta">
                    <span>{{ node.desc }}</span>
                    <span class="chain-node__hash">{{ node.tag }}</span>
                  </div>
                </div>
                <el-icon class="chain-node__check"><Select /></el-icon>
              </div>
            </div>

            <div class="chain-card__foot">
              <span>从生产到检测，重要信息有迹可循</span>
            </div>
          </div>

          <div class="hero__float">
            <el-icon><Lock /></el-icon>
            <div>
              <strong>数据脱敏展示</strong>
              <span>公开查询不暴露个人信息与附件地址</span>
            </div>
          </div>
        </div>
      </div>
    </section>

    <!-- 能力条 -->
    <section class="capabilities">
      <div class="capabilities__inner">
        <div v-for="item in capabilities" :key="item.title" class="capability">
          <div class="capability__icon">
            <el-icon :size="20"><component :is="item.icon" /></el-icon>
          </div>
          <div>
            <h3>{{ item.title }}</h3>
            <p>{{ item.desc }}</p>
          </div>
        </div>
      </div>
    </section>

    <!-- 查询指引 -->
    <section class="section">
      <div class="section__head">
        <div>
          <p class="section__eyebrow">HOW IT WORKS</p>
          <h2 class="section__title">三步完成一次可信溯源</h2>
        </div>
        <el-button text type="primary" @click="router.push('/trace')">
          前往溯源查询
          <el-icon><Right /></el-icon>
        </el-button>
      </div>

      <div class="steps">
        <div v-for="(step, index) in steps" :key="step.title" class="step-card">
          <span class="step-card__index">{{ String(index + 1).padStart(2, '0') }}</span>
          <h3>{{ step.title }}</h3>
          <p>{{ step.desc }}</p>
        </div>
      </div>
    </section>

    <!-- 产品预览 -->
    <section class="section">
      <div class="section__head">
        <div>
          <p class="section__eyebrow">PRODUCT CATALOG</p>
          <h2 class="section__title">在售产品档案</h2>
          <p class="section__desc">以下为平台内已启用的产品档案，公开页仅展示产品本身信息，不包含企业与个人联系方式。</p>
        </div>
        <el-button text type="primary" @click="router.push('/products')">
          查看全部
          <el-icon><Right /></el-icon>
        </el-button>
      </div>

      <div v-if="productsLoading" class="product-grid">
        <div v-for="index in 3" :key="index" class="product-card product-card--skeleton">
          <div class="skeleton-block" style="height: 18px; width: 60%" />
          <div class="skeleton-block" style="height: 12px; width: 40%; margin-top: 12px" />
          <div class="skeleton-block" style="height: 12px; width: 80%; margin-top: 18px" />
        </div>
      </div>
      <div v-else-if="productsError" class="inline-error">
        <span>{{ productsError }}</span>
        <el-button link type="primary" @click="loadProducts">重新加载</el-button>
      </div>
      <div v-else-if="products.length === 0" class="inline-empty">
        暂无公开产品档案，待主体登记产品后展示。
      </div>
      <div v-else class="product-grid">
        <article v-for="product in products" :key="product.id" class="product-card" @click="openProduct(product.id)">
          <div class="product-card__top">
            <span class="product-card__category">{{ product.categoryName }}</span>
            <el-icon class="product-card__arrow"><Right /></el-icon>
          </div>
          <h3 class="product-card__name">{{ product.name }}</h3>
          <p class="product-card__spec">{{ product.spec || '规格未标注' }}</p>
          <div class="product-card__meta">
            <el-icon><Location /></el-icon>
            <span>{{ product.origin || '产地未标注' }}</span>
          </div>
          <div class="product-card__foot">
            <span>{{ product.subjectName }}</span>
            <span>{{ product.batchCount }} 个批次</span>
          </div>
        </article>
      </div>
    </section>

    <!-- 角色入口 -->
    <section class="roles-section">
      <div class="roles-section__inner">
        <div class="roles-section__head">
          <p class="section__eyebrow section__eyebrow--light">ROLE WORKSPACE</p>
          <h2>按角色进入对应工作台</h2>
          <p>登录后即可使用与您身份对应的功能，查看和管理相关信息。</p>
        </div>
        <div class="role-grid">
          <div v-for="role in roleEntries" :key="role.title" class="role-entry">
            <el-icon :size="19"><component :is="role.icon" /></el-icon>
            <h3>{{ role.title }}</h3>
            <p>{{ role.desc }}</p>
            <el-button link type="primary" @click="router.push('/login')">登录使用</el-button>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  CircleCheckFilled,
  Connection,
  DataLine,
  DocumentChecked,
  Goods,
  Lock,
  Location,
  OfficeBuilding,
  Right,
  Search,
  Select,
  Stamp,
  UserFilled,
  Warning,
} from '@element-plus/icons-vue'
import { DEMO_TRACE_CODE } from '@/config'
import { productApi } from '@/api/product'
import { resolveErrorMessage } from '@/api/error'
import type { Product } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { defaultRouteFor } from '@/router'
import { copyText } from '@/utils/format'

const router = useRouter()
const auth = useAuthStore()

const codeInput = ref('')
const products = ref<Product[]>([])
const productsLoading = ref(false)
const productsError = ref('')

const chainNodes = [
  { title: '批次创建', desc: '记录产品与产地信息', tag: '批次登记' },
  { title: '种植养殖', desc: '农户录入农事记录', tag: '环节存证' },
  { title: '加工仓储', desc: '企业补充加工与温控', tag: '环节存证' },
  { title: '检测与召回', desc: '报告核验、召回通知', tag: '业务存证' },
]

const capabilities = [
  { title: '重要信息留存', desc: '记录生产流通中的重要信息，为食品溯源提供依据。', icon: Connection },
  { title: '信息完整性校验', desc: '查询时检查记录是否完整，帮助发现信息异常。', icon: DataLine },
  { title: '检测报告核验', desc: '检测机构上传，监管核验通过后才在公开页展示。', icon: DocumentChecked },
  { title: '召回快速触达', desc: '进行中召回在溯源页显著警示，并向参与主体发送通知。', icon: Warning },
]

const steps = [
  { title: '找到溯源码', desc: '溯源码印在商品包装或标签上，以 FT 开头，一物一码。' },
  { title: '输入并查询', desc: '在本页输入溯源码，即可查看查询结果和信息完整性。' },
  { title: '查看全流程', desc: '核对产品、批次、产地、环节时间线、检测报告与召回记录。' },
]

const roleEntries = [
  { title: '消费者', desc: '公开溯源查询、个人资料、召回通知。', icon: UserFilled },
  { title: '农户 / 企业', desc: '主体档案、产品与批次、环节采集、溯源码。', icon: OfficeBuilding },
  { title: '检测机构', desc: '上传检测报告并查看本机构出具记录。', icon: DocumentChecked },
  { title: '监管人员', desc: '驾驶舱、主体审核、召回、链校验、审计日志。', icon: Stamp },
  { title: '管理员', desc: '账号角色、分类、备份与系统信息管理。', icon: Goods },
]

function search(): void {
  const code = codeInput.value.trim()
  if (!code) {
    ElMessage.warning('请输入溯源码后再查询')
    return
  }
  void router.push({ path: '/trace', query: { code } })
}

function useDemo(): void {
  codeInput.value = DEMO_TRACE_CODE
  void router.push({ path: '/trace', query: { code: DEMO_TRACE_CODE } })
}

async function copyDemo(): Promise<void> {
  const ok = await copyText(DEMO_TRACE_CODE)
  ElMessage[ok ? 'success' : 'error'](ok ? '演示溯源码已复制' : '复制失败，请手动选择复制')
}

function goWorkspace(): void {
  void router.push(defaultRouteFor(auth.roles))
}

function openProduct(id: number): void {
  void router.push(`/products/${id}`)
}

async function loadProducts(): Promise<void> {
  productsLoading.value = true
  productsError.value = ''
  try {
    const result = await productApi.list({ pageIndex: 1, pageSize: 6, enabled: true })
    products.value = result.items
  } catch (error) {
    productsError.value = resolveErrorMessage(error, '产品目录暂时无法加载')
  } finally {
    productsLoading.value = false
  }
}

onMounted(() => {
  void loadProducts()
})
</script>

<style scoped>
.home {
  background: var(--fs-bg);
}

/* ============================== Hero ============================== */

.hero {
  position: relative;
  color: #eaf8f4;
  background:
    radial-gradient(circle at 78% 8%, rgba(66, 187, 166, 0.26), transparent 44%),
    radial-gradient(circle at 6% 90%, rgba(28, 126, 114, 0.2), transparent 46%),
    linear-gradient(155deg, #06231f 0%, #0a342e 48%, #0b4038 100%);
  overflow: hidden;
}

.hero::before {
  content: '';
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(rgba(255, 255, 255, 0.03) 1px, transparent 1px),
    linear-gradient(90deg, rgba(255, 255, 255, 0.03) 1px, transparent 1px);
  background-size: 54px 54px;
  mask-image: radial-gradient(circle at 65% 45%, #000 18%, transparent 80%);
  pointer-events: none;
}

.hero__grid {
  position: relative;
  z-index: 1;
  max-width: 1240px;
  margin: 0 auto;
  padding: 78px 28px 88px;
  display: grid;
  grid-template-columns: minmax(0, 1.08fr) minmax(0, 0.92fr);
  gap: 56px;
  align-items: center;
}

.hero__badge {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 5px 12px;
  border-radius: 999px;
  border: 1px solid rgba(121, 214, 197, 0.24);
  background: rgba(50, 160, 143, 0.14);
  color: #a9e9dc;
  font-size: 11.5px;
  letter-spacing: 0.4px;
}

.hero__badge-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #5fd6bf;
  box-shadow: 0 0 0 3px rgba(95, 214, 191, 0.15);
}

.hero__title {
  margin-top: 22px;
  font-size: 46px;
  line-height: 1.26;
  font-weight: 750;
  letter-spacing: 1px;
  color: #f5fffd;
}

.hero__title span {
  color: #7fe0ce;
  position: relative;
  white-space: nowrap;
}

.hero__title span::after {
  content: '';
  position: absolute;
  left: 0;
  right: 0;
  bottom: 4px;
  height: 7px;
  background: rgba(86, 209, 188, 0.18);
  border-radius: 4px;
  z-index: -1;
}

.hero__desc {
  margin-top: 18px;
  max-width: 540px;
  font-size: 14.5px;
  line-height: 1.9;
  color: rgba(223, 245, 239, 0.7);
}

.hero__search {
  margin-top: 30px;
  display: flex;
  gap: 10px;
  max-width: 590px;
}

.hero__input {
  flex: 1;
}

.hero__input :deep(.el-input__wrapper) {
  background: rgba(255, 255, 255, 0.96);
  box-shadow: 0 10px 30px rgba(3, 27, 24, 0.24);
  border-radius: 11px;
  height: 46px;
}

.hero__search-btn {
  height: 46px;
  padding: 0 24px;
  border-radius: 11px;
  font-weight: 600;
  background: linear-gradient(145deg, #1ba393, #0c7c70);
  border: none;
  box-shadow: 0 10px 24px rgba(20, 137, 123, 0.32);
}

.hero__demo {
  margin-top: 14px;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  font-size: 12.5px;
}

.hero__demo-label {
  color: rgba(203, 236, 229, 0.55);
}

.hero__demo-code {
  background: rgba(255, 255, 255, 0.08);
  border: 1px dashed rgba(126, 216, 199, 0.32);
  border-radius: 7px;
  padding: 3px 10px;
  color: #a9eadc;
  cursor: pointer;
  font-size: 12px;
  letter-spacing: 0.4px;
}

.hero__demo-code:hover {
  background: rgba(255, 255, 255, 0.13);
}

.hero__demo :deep(.el-button.is-link) {
  color: #8fded0;
}

.hero__demo :deep(.el-button.is-link:hover) {
  color: #c4f5ea;
}

.hero__actions {
  margin-top: 26px;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.hero__actions :deep(.el-button--primary.is-plain) {
  background: rgba(126, 224, 206, 0.12);
  border-color: rgba(126, 224, 206, 0.35);
  color: #b6efe3;
}

.hero__actions :deep(.el-button--primary.is-plain:hover) {
  background: rgba(126, 224, 206, 0.2);
  color: #e3fff9;
}

.hero__link-light {
  color: rgba(207, 238, 231, 0.66) !important;
}

.hero__link-light:hover {
  color: #c8f4ea !important;
}

/* 右侧可视化 */

.hero__visual {
  position: relative;
  display: flex;
  justify-content: flex-end;
}

.chain-card {
  width: 100%;
  max-width: 420px;
  border-radius: 18px;
  padding: 20px 22px;
  background: rgba(9, 41, 37, 0.72);
  border: 1px solid rgba(128, 216, 200, 0.18);
  box-shadow: 0 30px 70px rgba(2, 20, 18, 0.38);
  backdrop-filter: blur(10px);
}

.chain-card__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  padding-bottom: 14px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.chain-card__eyebrow {
  font-size: 9.5px;
  letter-spacing: 2px;
  color: rgba(143, 222, 208, 0.56);
}

.chain-card__head h2 {
  margin-top: 3px;
  font-size: 16px;
  color: #eefcf8;
  font-weight: 650;
}

.chain-card__status {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  font-size: 11px;
  color: #8fe3d3;
  background: rgba(64, 189, 167, 0.13);
  border: 1px solid rgba(100, 213, 193, 0.22);
  border-radius: 999px;
  padding: 3px 9px;
  white-space: nowrap;
}

.chain-card__nodes {
  padding: 18px 0 6px;
}

.chain-node {
  display: flex;
  gap: 12px;
  align-items: flex-start;
  position: relative;
  padding-bottom: 18px;
}

.chain-node:last-child {
  padding-bottom: 4px;
}

.chain-node__marker {
  position: relative;
  flex: 0 0 auto;
  width: 24px;
  display: flex;
  justify-content: center;
}

.chain-node__marker span {
  width: 24px;
  height: 24px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  background: rgba(91, 205, 185, 0.14);
  border: 1px solid rgba(111, 219, 199, 0.32);
  color: #9ce9da;
  font-size: 10.5px;
  font-weight: 700;
  z-index: 1;
}

.chain-node__line {
  position: absolute;
  top: 24px;
  left: 50%;
  transform: translateX(-50%);
  width: 1px;
  height: calc(100% - 4px);
  background: linear-gradient(180deg, rgba(103, 211, 192, 0.4), rgba(103, 211, 192, 0.06));
}

.chain-node__body {
  flex: 1;
  min-width: 0;
  padding-top: 1px;
}

.chain-node__title {
  font-size: 13px;
  color: #e2f8f3;
  font-weight: 600;
}

.chain-node__meta {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-top: 2px;
  font-size: 11px;
  color: rgba(205, 238, 231, 0.5);
}

.chain-node__hash {
  font-family: var(--fs-mono);
  font-size: 9.5px;
  color: rgba(130, 219, 202, 0.66);
  border: 1px solid rgba(120, 210, 193, 0.16);
  border-radius: 5px;
  padding: 1px 6px;
  white-space: nowrap;
}

.chain-node__check {
  color: #63d2bd;
  margin-top: 3px;
  font-size: 13px;
}

.chain-card__foot {
  margin-top: 12px;
  padding-top: 12px;
  border-top: 1px solid rgba(255, 255, 255, 0.07);
  font-size: 10.5px;
  color: rgba(197, 233, 225, 0.44);
  letter-spacing: 0.2px;
}

.hero__float {
  position: absolute;
  left: -22px;
  bottom: -40px;
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 11px 14px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.96);
  box-shadow: 0 16px 36px rgba(2, 23, 20, 0.26);
  color: var(--fs-primary);
  max-width: 280px;
}

.hero__float div {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.hero__float strong {
  font-size: 12px;
  color: var(--fs-ink);
}

.hero__float span {
  font-size: 10.5px;
  color: var(--fs-muted);
}

/* ============================== 能力条 ============================== */

.capabilities {
  background: #fff;
  border-bottom: 1px solid var(--fs-border);
}

.capabilities__inner {
  max-width: 1240px;
  margin: 0 auto;
  padding: 26px 28px;
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 24px;
}

.capability {
  display: flex;
  gap: 12px;
  align-items: flex-start;
}

.capability__icon {
  flex: 0 0 auto;
  width: 40px;
  height: 40px;
  border-radius: 10px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
}

.capability h3 {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 650;
}

.capability p {
  margin-top: 3px;
  font-size: 12px;
  line-height: 1.65;
  color: var(--fs-muted);
}

/* ============================== 通用 Section ============================== */

.section {
  max-width: 1240px;
  margin: 0 auto;
  padding: 62px 28px 0;
}

.section__head {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 20px;
  flex-wrap: wrap;
  margin-bottom: 26px;
}

.section__eyebrow {
  font-size: 10px;
  letter-spacing: 2.6px;
  color: var(--fs-primary);
  font-weight: 650;
  margin-bottom: 8px;
}

.section__eyebrow--light {
  color: #7fded0;
}

.section__title {
  font-size: 27px;
  font-weight: 700;
  color: var(--fs-ink);
  letter-spacing: 0.4px;
}

.section__desc {
  margin-top: 7px;
  font-size: 12.5px;
  color: var(--fs-muted);
  max-width: 620px;
  line-height: 1.7;
}

.steps {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 16px;
}

.step-card {
  position: relative;
  padding: 22px 22px 20px;
  border-radius: var(--fs-radius);
  background: #fff;
  border: 1px solid var(--fs-border);
  box-shadow: var(--fs-shadow);
}

.step-card__index {
  font-family: var(--fs-mono);
  font-size: 12px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  border: 1px solid #d9ece8;
  padding: 2px 8px;
  border-radius: 6px;
}

.step-card h3 {
  margin-top: 14px;
  font-size: 15px;
  color: var(--fs-ink);
  font-weight: 650;
}

.step-card p {
  margin-top: 6px;
  font-size: 12.5px;
  line-height: 1.75;
  color: var(--fs-muted);
}

/* ============================== 产品卡 ============================== */

.product-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 16px;
}

.product-card {
  padding: 18px 20px 16px;
  border-radius: var(--fs-radius);
  background: #fff;
  border: 1px solid var(--fs-border);
  box-shadow: var(--fs-shadow);
  cursor: pointer;
  transition: transform 0.18s ease, box-shadow 0.18s ease, border-color 0.18s ease;
}

.product-card:hover {
  transform: translateY(-2px);
  box-shadow: var(--fs-shadow-hover);
  border-color: #c8e2dd;
}

.product-card--skeleton {
  cursor: default;
}

.product-card__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.product-card__category {
  font-size: 11px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  padding: 2px 8px;
  border-radius: 5px;
}

.product-card__arrow {
  color: var(--fs-subtle);
}

.product-card__name {
  margin-top: 12px;
  font-size: 16.5px;
  font-weight: 650;
  color: var(--fs-ink);
}

.product-card__spec {
  margin-top: 3px;
  font-size: 12px;
  color: var(--fs-muted);
}

.product-card__meta {
  display: flex;
  align-items: flex-start;
  gap: 5px;
  margin-top: 12px;
  font-size: 12px;
  color: var(--fs-text);
  line-height: 1.55;
}

.product-card__meta .el-icon {
  color: var(--fs-primary);
  margin-top: 2px;
  flex: 0 0 auto;
}

.product-card__foot {
  margin-top: 14px;
  padding-top: 10px;
  border-top: 1px dashed var(--fs-border);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.inline-error,
.inline-empty {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 22px;
  border-radius: var(--fs-radius);
  border: 1px dashed var(--fs-border-strong);
  background: #fff;
  color: var(--fs-muted);
  font-size: 13px;
}

/* ============================== 角色区 ============================== */

.roles-section {
  margin-top: 68px;
  padding: 58px 0 66px;
  background:
    radial-gradient(circle at 88% 10%, rgba(53, 163, 147, 0.2), transparent 42%),
    linear-gradient(160deg, #082622, #0a3731 58%, #0b3f38);
  color: #e8f7f3;
}

.roles-section__inner {
  max-width: 1240px;
  margin: 0 auto;
  padding: 0 28px;
}

.roles-section__head h2 {
  font-size: 27px;
  color: #f2fcf9;
  font-weight: 700;
}

.roles-section__head p:last-child {
  margin-top: 8px;
  font-size: 12.5px;
  color: rgba(211, 240, 234, 0.56);
  max-width: 620px;
  line-height: 1.7;
}

.role-grid {
  margin-top: 28px;
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 12px;
}

.role-entry {
  padding: 18px 16px;
  border-radius: 12px;
  border: 1px solid rgba(255, 255, 255, 0.09);
  background: rgba(255, 255, 255, 0.045);
  color: #b9e8df;
  transition: background 0.18s ease, border-color 0.18s ease;
}

.role-entry:hover {
  background: rgba(255, 255, 255, 0.075);
  border-color: rgba(126, 216, 199, 0.28);
}

.role-entry h3 {
  margin-top: 10px;
  font-size: 14px;
  color: #effcf8;
  font-weight: 650;
}

.role-entry p {
  margin-top: 5px;
  font-size: 11.5px;
  line-height: 1.7;
  color: rgba(205, 237, 230, 0.58);
  min-height: 40px;
}

.role-entry :deep(.el-button.is-link) {
  color: #8fe0d1;
  padding: 0;
  margin-top: 8px;
}

@media (max-width: 1024px) {
  .hero__grid {
    grid-template-columns: 1fr;
    gap: 40px;
    padding: 56px 24px 64px;
  }

  .hero__visual {
    justify-content: flex-start;
  }

  .chain-card {
    max-width: 520px;
  }

  .hero__float {
    display: none;
  }

  .capabilities__inner {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .role-grid {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }

  .product-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 720px) {
  .hero__title {
    font-size: 33px;
  }

  .hero__search {
    flex-direction: column;
  }

  .hero__search-btn {
    width: 100%;
  }

  .capabilities__inner {
    grid-template-columns: 1fr;
    gap: 16px;
    padding: 20px 18px;
  }

  .section {
    padding: 42px 16px 0;
  }

  .section__title {
    font-size: 22px;
  }

  .steps,
  .product-grid,
  .role-grid {
    grid-template-columns: 1fr;
  }

  .roles-section__inner {
    padding: 0 16px;
  }

  .roles-section {
    padding: 42px 0 48px;
  }
}
</style>
