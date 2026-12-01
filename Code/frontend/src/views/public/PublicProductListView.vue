<template>
  <div class="public-products">
    <section class="products-hero">
      <div class="products-hero__inner">
        <p class="products-hero__eyebrow">PRODUCT CATALOG</p>
        <h1>产品目录</h1>
        <p>浏览平台内已启用的产品档案。产品关联的批次与环节信息需凭溯源码查询，以保护生产经营主体数据。</p>
      </div>
    </section>

    <div class="products-body">
      <section class="filter-panel">
        <div class="filter-bar">
          <el-input
            v-model="query.keyword"
            placeholder="搜索产品名称"
            clearable
            class="filter-input"
            @keyup.enter="search"
          >
            <template #prefix>
              <el-icon><Search /></el-icon>
            </template>
          </el-input>
          <el-select v-model="query.categoryId" placeholder="全部分类" clearable class="filter-select">
            <el-option v-for="category in categories" :key="category.id" :label="category.name" :value="category.id" />
          </el-select>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </div>
      </section>

      <div class="products-result">
        <ErrorState v-if="error" :message="error" @retry="load" />
        <template v-else>
          <div v-if="loading" class="product-grid">
            <div v-for="index in 6" :key="index" class="product-card product-card--skeleton">
              <div class="skeleton-block" style="height: 16px; width: 40%" />
              <div class="skeleton-block" style="height: 22px; width: 70%; margin-top: 14px" />
              <div class="skeleton-block" style="height: 12px; width: 85%; margin-top: 18px" />
            </div>
          </div>

          <EmptyState
            v-else-if="items.length === 0"
            title="暂无产品"
            description="当前筛选条件下没有已启用的产品档案。"
          >
            <template #action>
              <el-button @click="reset">重置筛选</el-button>
            </template>
          </EmptyState>

          <template v-else>
            <div class="product-grid">
              <article
                v-for="product in items"
                :key="product.id"
                class="product-card"
                @click="router.push(`/products/${product.id}`)"
              >
                <div class="product-card__top">
                  <span class="product-card__category">{{ product.categoryName }}</span>
                  <span class="product-card__batch">{{ product.batchCount }} 个批次</span>
                </div>
                <h2 class="product-card__name">{{ product.name }}</h2>
                <p class="product-card__spec">{{ product.spec || '规格未标注' }}</p>
                <p class="product-card__desc">{{ product.description || '暂无产品描述' }}</p>
                <div class="product-card__meta">
                  <span><el-icon><Location /></el-icon>{{ product.origin || '产地未标注' }}</span>
                  <span>{{ product.subjectName }}</span>
                </div>
                <div class="product-card__foot">
                  <span class="subtle">查看产品档案</span>
                  <el-icon><Right /></el-icon>
                </div>
              </article>
            </div>

            <div class="pagination-bar">
              <span class="subtle">共 {{ total }} 个产品</span>
              <el-pagination
                :current-page="pageIndex"
                :page-size="pageSize"
                :total="total"
                :page-sizes="PAGE_SIZE_OPTIONS"
                background
                layout="sizes, prev, pager, next"
                @update:current-page="changePage"
                @update:page-size="changeSize"
              />
            </div>
          </template>
        </template>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { Location, Right, Search } from '@element-plus/icons-vue'
import EmptyState from '@/components/EmptyState.vue'
import ErrorState from '@/components/ErrorState.vue'
import { categoryApi, productApi } from '@/api/product'
import { resolveErrorMessage } from '@/api/error'
import { PAGE_SIZE_OPTIONS } from '@/config'
import type { Category, Product } from '@/api/types'

const router = useRouter()

const query = reactive<{ keyword: string; categoryId?: number }>({
  keyword: '',
  categoryId: undefined,
})

const categories = ref<Category[]>([])
const items = ref<Product[]>([])
const total = ref(0)
const pageIndex = ref(1)
const pageSize = ref(10)
const loading = ref(false)
const error = ref('')
let seq = 0

async function load(): Promise<void> {
  const current = ++seq
  loading.value = true
  error.value = ''
  try {
    const result = await productApi.list({
      keyword: query.keyword.trim() || undefined,
      categoryId: query.categoryId,
      enabled: true,
      pageIndex: pageIndex.value,
      pageSize: pageSize.value,
    })
    if (current !== seq) {
      return
    }
    items.value = result.items
    total.value = result.total
  } catch (err) {
    if (current !== seq) {
      return
    }
    items.value = []
    total.value = 0
    error.value = resolveErrorMessage(err, '产品目录加载失败')
  } finally {
    if (current === seq) {
      loading.value = false
    }
  }
}

function search(): void {
  pageIndex.value = 1
  void load()
}

function reset(): void {
  query.keyword = ''
  query.categoryId = undefined
  pageIndex.value = 1
  void load()
}

function changePage(page: number): void {
  pageIndex.value = page
  void load()
}

function changeSize(size: number): void {
  pageSize.value = size
  pageIndex.value = 1
  void load()
}

onMounted(async () => {
  try {
    categories.value = await categoryApi.list()
  } catch {
    categories.value = []
  }
  await load()
})
</script>

<style scoped>
.public-products {
  padding-bottom: 56px;
}

.products-hero {
  background:
    radial-gradient(circle at 85% 10%, rgba(63, 178, 159, 0.2), transparent 42%),
    linear-gradient(150deg, #072522 0%, #0a3732 58%, #0b4038 100%);
  color: #e9f8f4;
}

.products-hero__inner {
  max-width: 1120px;
  margin: 0 auto;
  padding: 42px 28px 36px;
}

.products-hero__eyebrow {
  font-size: 10px;
  letter-spacing: 2.6px;
  color: rgba(143, 222, 208, 0.7);
  font-weight: 600;
}

.products-hero h1 {
  margin-top: 8px;
  font-size: 30px;
  font-weight: 700;
  letter-spacing: 0.6px;
  color: #f2fffb;
}

.products-hero p:last-child {
  margin-top: 8px;
  max-width: 640px;
  font-size: 12.5px;
  line-height: 1.8;
  color: rgba(209, 238, 232, 0.62);
}

.products-body {
  max-width: 1120px;
  margin: 0 auto;
  padding: 22px 28px 0;
}

.filter-panel {
  padding: 16px 20px 6px;
}

.filter-input {
  width: 280px;
}

.filter-select {
  width: 180px;
}

.products-result {
  margin-top: 18px;
}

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
  display: flex;
  flex-direction: column;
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
  gap: 8px;
}

.product-card__category {
  font-size: 11px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  padding: 2px 8px;
  border-radius: 5px;
}

.product-card__batch {
  font-size: 11px;
  color: var(--fs-muted);
}

.product-card__name {
  margin-top: 12px;
  font-size: 18px;
  font-weight: 650;
  color: var(--fs-ink);
}

.product-card__spec {
  margin-top: 3px;
  font-size: 12px;
  color: var(--fs-muted);
}

.product-card__desc {
  margin-top: 10px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--fs-text);
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  min-height: 43px;
}

.product-card__meta {
  margin-top: 12px;
  display: flex;
  flex-direction: column;
  gap: 5px;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.product-card__meta span {
  display: flex;
  align-items: center;
  gap: 5px;
}

.product-card__meta .el-icon {
  color: var(--fs-primary);
}

.product-card__foot {
  margin-top: 14px;
  padding-top: 10px;
  border-top: 1px dashed var(--fs-border);
  display: flex;
  align-items: center;
  justify-content: space-between;
  color: var(--fs-primary);
  font-size: 12px;
}

.pagination-bar {
  margin-top: 22px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

@media (max-width: 960px) {
  .product-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 640px) {
  .products-hero__inner {
    padding: 30px 16px 26px;
  }

  .products-body {
    padding: 16px 14px 0;
  }

  .filter-input,
  .filter-select {
    width: 100%;
  }

  .product-grid {
    grid-template-columns: 1fr;
  }
}
</style>
