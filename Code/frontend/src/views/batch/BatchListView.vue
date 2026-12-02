<template>
  <div class="fs-page">
    <PageHeader
      :title="pageTitle"
      subtitle="批次是溯源与存证的核心单元。登记批次会自动写入批次存证，并授权生产主体参与。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="refresh" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button v-if="can.createBatch" type="primary" @click="openCreate">
          <el-icon><Plus /></el-icon>
          登记批次
        </el-button>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无批次"
      empty-description="当前筛选条件下没有可访问的批次。登记批次后即可采集环节并生成溯源码。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="批次号 / 产品名称" clearable style="width: 210px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="产品">
            <div style="width: 220px">
              <ProductSelect v-model="query.productId" :subject-id="filterSubjectId" :enabled-only="false" placeholder="全部产品" />
            </div>
          </el-form-item>
          <el-form-item v-if="auth.isStaff" label="生产主体">
            <div style="width: 220px">
              <SubjectSelect v-model="query.subjectId" placeholder="全部主体" />
            </div>
          </el-form-item>
          <el-form-item label="召回状态">
            <el-select v-model="query.recalling" placeholder="全部批次" clearable style="width: 140px">
              <el-option label="召回进行中" :value="true" />
              <el-option label="无进行中召回" :value="false" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <div class="tag-row">
          <el-tag v-if="visibleRecallCount > 0" type="danger" effect="light" round>
            <el-icon><Warning /></el-icon>
            {{ visibleRecallCount }} 个可见批次存在进行中召回
          </el-tag>
          <span class="subtle">点击批次号进入详情，可查看参与方、环节时间线、检测报告与哈希链。</span>
        </div>
      </template>

      <el-table :data="items" stripe row-key="id" :row-class-name="rowClassName">
        <el-table-column label="批次号" width="185">
          <template #default="{ row }">
            <div class="batch-cell">
              <el-button link type="primary" class="mono" @click="router.push(`/batches/${row.id}`)">
                {{ row.batchNo }}
              </el-button>
              <el-tag v-if="row.recalling" type="danger" effect="light" size="small" round>召回中</el-tag>
              <el-tag v-else-if="row.recalledHistory" type="warning" effect="plain" size="small" round>曾召回</el-tag>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="产品" min-width="170">
          <template #default="{ row }">
            <div class="product-cell">
              <strong>{{ row.productName }}</strong>
              <span class="subtle">{{ row.spec || row.categoryName }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="subjectName" label="生产主体" min-width="160" />
        <el-table-column label="生产日期" width="115">
          <template #default="{ row }">{{ formatDate(row.productionDate) }}</template>
        </el-table-column>
        <el-table-column label="数量" width="110" align="right">
          <template #default="{ row }">{{ formatQuantity(row.quantity) }} {{ row.unit }}</template>
        </el-table-column>
        <el-table-column label="环节 / 存证 / 码" width="150" align="center">
          <template #default="{ row }">
            <span class="counts">
              <span>{{ row.stageCount }}</span> / <span>{{ row.evidenceCount }}</span> / <span>{{ row.traceCodeCount }}</span>
            </span>
          </template>
        </el-table-column>
        <el-table-column label="登记时间" width="160">
          <template #default="{ row }">
            <span class="subtle">{{ formatDateTime(row.createdAt) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="170" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="router.push(`/batches/${row.id}`)">详情</el-button>
              <el-button
                v-if="can.generateTraceCodes || auth.isStaff"
                link
                type="primary"
                size="small"
                @click="router.push({ path: '/trace-codes', query: { batchId: row.id } })"
              >
                溯源码
              </el-button>
              <el-button link type="info" size="small" @click="router.push({ path: '/chain', query: { batchId: row.id } })">
                链
              </el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <!-- 登记批次 -->
    <el-dialog v-model="createVisible" width="620px" align-center @closed="resetCreateForm">
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">登记批次</span>
          <InfoTip title="登记说明">
            登记后将生成批次号并保存存证，产品归属主体自动成为参与方。
          </InfoTip>
        </div>
      </template>
      <el-form ref="createFormRef" :model="createForm" :rules="createRules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="产品" prop="productId">
          <ProductSelect
            v-model="createForm.productId"
            :subject-id="auth.isAdmin ? undefined : auth.subject?.id"
            placeholder="搜索并选择本主体已上架产品"
            @change="handleProductChange"
          />
        </el-form-item>

        <div class="form-grid">
          <el-form-item label="生产日期" prop="productionDate">
            <el-date-picker
              v-model="createForm.productionDate"
              type="date"
              value-format="YYYY-MM-DD"
              placeholder="选择生产日期"
              class="w-full"
            />
          </el-form-item>
          <el-form-item label="保质期至" prop="expiryDate">
            <el-date-picker
              v-model="createForm.expiryDate"
              type="date"
              value-format="YYYY-MM-DD"
              placeholder="选填"
              class="w-full"
            />
          </el-form-item>
        </div>

        <div class="form-grid">
          <el-form-item label="数量" prop="quantity">
            <el-input-number v-model="createForm.quantity" :min="0.01" :max="999999999" :precision="2" controls-position="right" class="w-full" />
          </el-form-item>
          <el-form-item label="单位" prop="unit">
            <el-input v-model="createForm.unit" maxlength="10" placeholder="如：kg、箱、袋" />
          </el-form-item>
        </div>

        <el-form-item label="批次产地" prop="originSnapshot">
          <el-input
            v-model="createForm.originSnapshot"
            maxlength="255"
            placeholder="留空时依次使用产品默认产地、主体地址"
            clearable
          />
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="createVisible = false">取消</el-button>
        <el-button type="primary" :loading="creating" @click="createBatch">登记并写入存证</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Refresh, Warning } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import PageTable from '@/components/PageTable.vue'
import ProductSelect from '@/components/selectors/ProductSelect.vue'
import SubjectSelect from '@/components/selectors/SubjectSelect.vue'
import { batchApi } from '@/api/batch'
import { resolveErrorMessage, showError } from '@/api/error'
import type { Batch, BatchCreateRequest, BatchQuery, Product } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { usePagedList } from '@/composables/usePagedList'
import { formatDate, formatDateTime, formatQuantity } from '@/utils/format'

const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()

const filterSubjectId = auth.isStaff ? undefined : auth.subject?.id

const pageTitle = computed(() => {
  if (auth.hasRole('REGULATOR')) return '批次查询'
  if (auth.isAdmin) return '批次管理'
  return '我的批次'
})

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
} = usePagedList<Batch, BatchQuery>(batchApi.list, {
  pageIndex: 1,
  pageSize: 10,
  keyword: '',
  productId: undefined,
  subjectId: undefined,
  recalling: undefined,
})

const visibleRecallCount = ref(0)

// 进行中召回数量取后端按当前用户可见范围统计的总数，不受当前页影响
async function loadVisibleRecallCount(): Promise<void> {
  try {
    const result = await batchApi.list({ pageIndex: 1, pageSize: 1, recalling: true })
    visibleRecallCount.value = result.total
  } catch {
    visibleRecallCount.value = 0
  }
}

async function refresh(): Promise<void> {
  await Promise.all([load(), loadVisibleRecallCount()])
}

function rowClassName({ row }: { row: Batch }): string {
  return row.recalling ? 'row-recalling' : ''
}

/* ============================== 登记批次 ============================== */

const createVisible = ref(false)
const creating = ref(false)
const createFormRef = ref<FormInstance>()

const createForm = reactive<{
  productId?: number
  productionDate: string
  expiryDate: string
  quantity: number
  unit: string
  originSnapshot: string
}>({
  productId: undefined,
  productionDate: '',
  expiryDate: '',
  quantity: 1,
  unit: 'kg',
  originSnapshot: '',
})

const createRules: FormRules = {
  productId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择产品'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  productionDate: [{ required: true, message: '请选择生产日期', trigger: 'submit' }],
  quantity: [
    {
      validator: (_rule, value, callback) => {
        if (!value || Number(value) <= 0) {
          callback(new Error('数量必须大于 0'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  unit: [{ required: true, message: '请输入计量单位', trigger: 'submit' }],
  expiryDate: [
    {
      validator: (_rule, value, callback) => {
        if (value && createForm.productionDate && value < createForm.productionDate) {
          callback(new Error('保质期不能早于生产日期'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
}

function handleProductChange(product: Product | undefined): void {
  if (product?.origin && !createForm.originSnapshot) {
    createForm.originSnapshot = product.origin
  }
}

function openCreate(): void {
  resetCreateForm()
  createVisible.value = true
}

function resetCreateForm(): void {
  createForm.productId = undefined
  createForm.productionDate = ''
  createForm.expiryDate = ''
  createForm.quantity = 1
  createForm.unit = 'kg'
  createForm.originSnapshot = ''
  createFormRef.value?.clearValidate()
}

async function createBatch(): Promise<void> {
  if (!createFormRef.value) {
    return
  }
  const valid = await createFormRef.value.validate().catch(() => false)
  if (!valid || !createForm.productId) {
    return
  }

  creating.value = true
  try {
    const payload: BatchCreateRequest = {
      productId: createForm.productId,
      productionDate: createForm.productionDate,
      expiryDate: createForm.expiryDate || undefined,
      quantity: Number(createForm.quantity),
      unit: createForm.unit.trim(),
      originSnapshot: createForm.originSnapshot.trim() || undefined,
    }
    const result = await batchApi.create(payload)
    ElMessage.success('批次登记成功，已写入存证')
    createVisible.value = false
    await router.push(`/batches/${result.id}`)
  } catch (err) {
    showError(err, '批次登记失败')
  } finally {
    creating.value = false
  }
}

onMounted(() => {
  void loadVisibleRecallCount()
})
</script>

<style scoped>
.batch-cell {
  display: flex;
  align-items: center;
  gap: 6px;
  flex-wrap: wrap;
}

.product-cell {
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.product-cell strong {
  font-size: 13.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.counts {
  font-family: var(--fs-mono);
  font-size: 12px;
  color: var(--fs-text);
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

:deep(.el-table .row-recalling) {
  --el-table-tr-bg-color: #fff8f6;
}

:deep(.el-table .row-recalling:hover > td.el-table__cell) {
  background: #fff1ee !important;
}

@media (max-width: 640px) {
  .form-grid {
    grid-template-columns: 1fr;
  }
}
</style>
