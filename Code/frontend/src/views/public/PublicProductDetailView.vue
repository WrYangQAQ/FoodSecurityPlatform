<template>
  <div class="product-detail">
    <div class="product-detail__inner">
      <el-button link class="back-link" @click="router.back()">
        <el-icon><ArrowLeft /></el-icon>
        返回产品目录
      </el-button>

      <div v-if="loading" class="panel product-skeleton">
        <div class="skeleton-block" style="height: 28px; width: 40%" />
        <div class="skeleton-block" style="height: 14px; width: 60%; margin-top: 16px" />
        <div class="skeleton-block" style="height: 120px; margin-top: 24px" />
      </div>

      <ErrorState
        v-else-if="error"
        :title="notFound ? '产品不存在或已停用' : '产品加载失败'"
        :message="error"
        :retryable="!notFound"
        @retry="load"
      >
        <template #action>
          <el-button @click="router.push('/products')">返回产品目录</el-button>
        </template>
      </ErrorState>

      <template v-else-if="product">
        <section class="product-hero panel">
          <div class="product-hero__main">
            <div class="tag-row">
              <span class="product-category">{{ product.categoryName }}</span>
              <el-tag :type="product.enabled ? 'success' : 'info'" effect="plain" size="small" round>
                {{ product.enabled ? '在售' : '已下架' }}
              </el-tag>
            </div>
            <h1>{{ product.name }}</h1>
            <p class="product-hero__spec">{{ product.spec || '规格未标注' }}</p>
            <p class="product-hero__desc">{{ product.description || '该产品暂未填写描述信息。' }}</p>
          </div>
          <div class="product-hero__aside">
            <div class="aside-item">
              <span>生产主体</span>
              <strong>{{ product.subjectName }}</strong>
            </div>
            <div class="aside-item">
              <span>默认产地</span>
              <strong>{{ product.origin || '未标注' }}</strong>
            </div>
            <div class="aside-item">
              <span>已登记批次</span>
              <strong>{{ product.batchCount }} 个</strong>
            </div>
          </div>
        </section>

        <section class="panel mt-18">
          <div class="panel-header">
            <div class="panel-title">溯源说明</div>
          </div>
          <div class="panel-body">
            <div class="trace-guide">
              <div class="trace-guide__icon">
                <el-icon :size="24"><Tickets /></el-icon>
              </div>
              <div class="trace-guide__body">
                <h3>如何查看该产品的批次溯源信息？</h3>
                <p>
                  产品档案仅展示公开的产品本身信息。具体的批次、环节、检测报告与召回记录属于溯源数据，需使用商品包装上的溯源码查询。
                  平台不会公开产品关联的全部批次清单，避免泄露生产经营数据。
                </p>
              </div>
              <div class="trace-guide__actions">
                <el-button type="primary" @click="router.push('/trace')">去溯源查询</el-button>
                <el-button @click="goDemo">使用演示溯源码</el-button>
              </div>
            </div>
          </div>
        </section>
      </template>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ArrowLeft, Tickets } from '@element-plus/icons-vue'
import ErrorState from '@/components/ErrorState.vue'
import { productApi } from '@/api/product'
import { ApiError, resolveErrorMessage } from '@/api/error'
import type { Product } from '@/api/types'
import { DEMO_TRACE_CODE } from '@/config'

const route = useRoute()
const router = useRouter()

const product = ref<Product | null>(null)
const loading = ref(false)
const error = ref('')
const notFound = ref(false)

const productId = computed(() => Number(route.params.id))

async function load(): Promise<void> {
  const id = productId.value
  if (!Number.isFinite(id) || id <= 0) {
    notFound.value = true
    error.value = '产品编号格式不正确'
    return
  }

  loading.value = true
  error.value = ''
  notFound.value = false
  product.value = null
  try {
    product.value = await productApi.get(id)
  } catch (err) {
    if (err instanceof ApiError && err.isNotFound) {
      notFound.value = true
    }
    error.value = resolveErrorMessage(err, '产品加载失败')
  } finally {
    loading.value = false
  }
}

function goDemo(): void {
  void router.push({ path: '/trace', query: { code: DEMO_TRACE_CODE } })
}

watch(
  () => route.params.id,
  () => {
    void load()
  },
  { immediate: true },
)
</script>

<style scoped>
.product-detail {
  padding-bottom: 56px;
}

.product-detail__inner {
  max-width: 1020px;
  margin: 0 auto;
  padding: 22px 28px 0;
}

.back-link {
  margin-bottom: 14px;
  color: var(--fs-muted);
}

.product-skeleton {
  padding: 28px;
}

.mt-18 {
  margin-top: 18px;
}

.product-hero {
  display: flex;
  gap: 32px;
  justify-content: space-between;
  padding: 28px 30px;
  flex-wrap: wrap;
}

.product-hero__main {
  flex: 1;
  min-width: 280px;
}

.product-category {
  font-size: 11.5px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  padding: 2px 9px;
  border-radius: 5px;
}

.product-hero h1 {
  margin-top: 12px;
  font-size: 30px;
  font-weight: 750;
  color: var(--fs-ink);
  letter-spacing: 0.4px;
}

.product-hero__spec {
  margin-top: 4px;
  font-size: 13px;
  color: var(--fs-muted);
}

.product-hero__desc {
  margin-top: 16px;
  font-size: 13px;
  line-height: 1.85;
  color: var(--fs-text);
  max-width: 560px;
}

.product-hero__aside {
  flex: 0 0 auto;
  min-width: 220px;
  padding: 16px 18px;
  border-radius: 12px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.aside-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.aside-item span {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.aside-item strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.trace-guide {
  display: flex;
  gap: 16px;
  align-items: flex-start;
  flex-wrap: wrap;
}

.trace-guide__icon {
  flex: 0 0 auto;
  width: 46px;
  height: 46px;
  border-radius: 12px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
}

.trace-guide__body {
  flex: 1;
  min-width: 260px;
}

.trace-guide__body h3 {
  font-size: 14.5px;
  color: var(--fs-ink);
  font-weight: 650;
}

.trace-guide__body p {
  margin-top: 6px;
  font-size: 12.5px;
  line-height: 1.8;
  color: var(--fs-muted);
}

.trace-guide__actions {
  display: flex;
  flex-direction: column;
  gap: 8px;
  flex: 0 0 auto;
}

.trace-guide__actions > .el-button + .el-button {
  margin-left: 0;
}

@media (max-width: 640px) {
  .product-detail__inner {
    padding: 16px 14px 0;
  }

  .product-hero {
    padding: 20px 18px;
  }

  .product-hero h1 {
    font-size: 24px;
  }

  .trace-guide__actions {
    flex-direction: row;
    flex-wrap: wrap;
  }

  .trace-guide__actions > .el-button {
    flex: 1 1 140px;
  }
}
</style>
