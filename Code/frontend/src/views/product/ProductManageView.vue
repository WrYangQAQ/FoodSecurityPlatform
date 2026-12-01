<template>
  <div class="fs-page">
    <PageHeader
      title="产品档案"
      subtitle="维护本主体的产品信息。产品下架后不能再登记新批次，已登记批次不受影响。"
    >
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button v-if="can.manageProducts" type="primary" @click="openCreate">
          <el-icon><Plus /></el-icon>
          新增产品
        </el-button>
      </template>
    </PageHeader>

    <PageTable
      :loading="loading"
      :error="error"
      :total="total"
      :page-index="pageIndex"
      :page-size="pageSize"
      empty-title="暂无产品档案"
      empty-description="当前筛选条件下没有产品，可调整条件或新增产品。"
      @update:page-index="changePage"
      @update:page-size="changeSize"
      @retry="load"
    >
      <template #search>
        <el-form inline @submit.prevent="search">
          <el-form-item label="关键字">
            <el-input v-model="query.keyword" placeholder="产品名称" clearable style="width: 200px" @keyup.enter="search" />
          </el-form-item>
          <el-form-item label="分类">
            <el-select v-model="query.categoryId" placeholder="全部分类" clearable style="width: 160px">
              <el-option v-for="category in categories" :key="category.id" :label="category.name" :value="category.id" />
            </el-select>
          </el-form-item>
          <el-form-item label="状态">
            <el-select v-model="query.enabled" placeholder="全部状态" clearable style="width: 130px">
              <el-option label="已上架" :value="true" />
              <el-option label="已下架" :value="false" />
            </el-select>
          </el-form-item>
          <div class="filter-actions">
            <el-button type="primary" @click="search">查询</el-button>
            <el-button @click="reset">重置</el-button>
          </div>
        </el-form>
      </template>

      <template #toolbar>
        <span class="subtle">
          {{ auth.isAdmin ? '管理员可查看并维护全部主体产品' : `仅展示本主体（${auth.subject?.name || '未关联主体'}）的产品` }}
        </span>
      </template>

      <el-table :data="items" stripe row-key="id">
        <el-table-column label="产品名称" min-width="190">
          <template #default="{ row }">
            <div class="product-cell">
              <strong>{{ row.name }}</strong>
              <span class="subtle">{{ row.spec || '未标注规格' }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="categoryName" label="分类" width="120" />
        <el-table-column prop="subjectName" label="生产主体" min-width="180" v-if="auth.isAdmin" />
        <el-table-column label="默认产地" min-width="180">
          <template #default="{ row }">
            <span>{{ row.origin || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag :type="row.enabled ? 'success' : 'info'" effect="light" size="small" round>
              {{ row.enabled ? '已上架' : '已下架' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="batchCount" label="批次数" width="90" align="right" />
        <el-table-column label="创建时间" width="160">
          <template #default="{ row }">
            <span class="subtle">{{ formatDateTime(row.createdAt) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="170" fixed="right">
          <template #default="{ row }">
            <div class="table-actions">
              <el-button link type="primary" size="small" @click="openEdit(row)">编辑</el-button>
              <el-button
                link
                :type="row.enabled ? 'warning' : 'success'"
                size="small"
                @click="toggleEnabled(row)"
              >
                {{ row.enabled ? '下架' : '上架' }}
              </el-button>
              <el-button link type="info" size="small" @click="router.push(`/products/${row.id}`)">预览</el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </PageTable>

    <el-dialog
      v-model="dialogVisible"
      width="580px"
      align-center
      @closed="resetForm"
    >
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">{{ editingId ? '编辑产品' : '新增产品' }}</span>
          <InfoTip v-if="!auth.isAdmin" title="产品录入说明">
            新增产品要求主体资质审核通过；产品归属主体自动使用当前账号关联主体。
          </InfoTip>
        </div>
      </template>
      <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top">
        <el-form-item v-if="auth.isAdmin" label="归属主体" prop="subjectId">
          <SubjectSelect v-model="form.subjectId" approved-only placeholder="搜索并选择已审核通过的主体" />
        </el-form-item>
        <div class="form-grid">
          <el-form-item label="产品分类" prop="categoryId">
            <el-select v-model="form.categoryId" placeholder="请选择分类" class="w-full">
              <el-option v-for="category in categories" :key="category.id" :label="category.name" :value="category.id" />
            </el-select>
          </el-form-item>
          <el-form-item label="产品名称" prop="name">
            <el-input v-model="form.name" maxlength="100" placeholder="如：奶油生菜" clearable />
          </el-form-item>
        </div>
        <div class="form-grid">
          <el-form-item label="规格" prop="spec">
            <el-input v-model="form.spec" maxlength="50" placeholder="如：500g/袋" clearable />
          </el-form-item>
          <el-form-item label="默认产地" prop="origin">
            <el-input v-model="form.origin" maxlength="255" placeholder="如：浙江省杭州市余杭区" clearable />
          </el-form-item>
        </div>
        <el-form-item label="产品描述" prop="description">
          <el-input
            v-model="form.description"
            type="textarea"
            :rows="3"
            maxlength="500"
            show-word-limit
            placeholder="简要描述产品特点、种植或加工方式"
          />
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import PageTable from '@/components/PageTable.vue'
import SubjectSelect from '@/components/selectors/SubjectSelect.vue'
import { categoryApi, productApi } from '@/api/product'
import { resolveErrorMessage, showError } from '@/api/error'
import type { Category, Product, ProductQuery, ProductSaveRequest } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { useConfirm } from '@/composables/useConfirm'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime } from '@/utils/format'

const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()
const { confirm } = useConfirm()

const categories = ref<Category[]>([])

const ownSubjectId = auth.isAdmin ? undefined : auth.subject?.id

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
} = usePagedList<Product, ProductQuery>(productApi.list, {
  pageIndex: 1,
  pageSize: 10,
  keyword: '',
  categoryId: undefined,
  subjectId: ownSubjectId,
  enabled: undefined,
})

const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const saving = ref(false)
const formRef = ref<FormInstance>()

const form = reactive<ProductSaveRequest>({
  subjectId: undefined,
  categoryId: 0,
  name: '',
  spec: '',
  origin: '',
  description: '',
})

const rules: FormRules = {
  subjectId: [
    {
      validator: (_rule, value, callback) => {
        if (auth.isAdmin && !value) {
          callback(new Error('管理员新增产品时必须选择归属主体'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  categoryId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择产品分类'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  name: [
    { required: true, message: '请输入产品名称', trigger: 'submit' },
    { max: 100, message: '产品名称不能超过 100 个字符', trigger: 'submit' },
  ],
  spec: [{ max: 50, message: '规格不能超过 50 个字符', trigger: 'submit' }],
  origin: [{ max: 255, message: '产地不能超过 255 个字符', trigger: 'submit' }],
  description: [{ max: 500, message: '描述不能超过 500 个字符', trigger: 'submit' }],
}

function resetForm(): void {
  editingId.value = null
  form.subjectId = undefined
  form.categoryId = 0
  form.name = ''
  form.spec = ''
  form.origin = ''
  form.description = ''
  formRef.value?.clearValidate()
}

function openCreate(): void {
  resetForm()
  dialogVisible.value = true
}

function openEdit(product: Product): void {
  editingId.value = product.id
  form.subjectId = product.subjectId
  form.categoryId = product.categoryId
  form.name = product.name
  form.spec = product.spec ?? ''
  form.origin = product.origin ?? ''
  form.description = product.description ?? ''
  dialogVisible.value = true
}

async function save(): Promise<void> {
  if (!formRef.value) {
    return
  }
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) {
    return
  }

  saving.value = true
  try {
    const payload: ProductSaveRequest = {
      categoryId: form.categoryId,
      name: form.name.trim(),
      spec: form.spec?.trim() || undefined,
      origin: form.origin?.trim() || undefined,
      description: form.description?.trim() || undefined,
    }
    if (auth.isAdmin) {
      payload.subjectId = form.subjectId
    }

    if (editingId.value) {
      await productApi.update(editingId.value, payload)
      ElMessage.success('产品已更新')
    } else {
      await productApi.create(payload)
      ElMessage.success('产品已创建')
    }
    dialogVisible.value = false
    await load()
  } catch (err) {
    showError(err, '产品保存失败')
  } finally {
    saving.value = false
  }
}

async function toggleEnabled(product: Product): Promise<void> {
  const next = !product.enabled
  const approved = await confirm({
    title: next ? '上架产品' : '下架产品',
    message: next
      ? `确认上架「${product.name}」？上架后可用于登记新批次。`
      : `确认下架「${product.name}」？下架后不能登记新批次，且非监管账号的公开产品列表将不再显示该产品，如需重新上架请联系管理员。`,
    confirmText: next ? '上架' : '下架',
    danger: !next,
  })
  if (!approved) {
    return
  }

  try {
    await productApi.setEnabled(product.id, next)
    ElMessage.success(next ? '产品已上架' : '产品已下架')
    await load()
  } catch (err) {
    showError(err, '产品状态更新失败')
  }
}

onMounted(async () => {
  try {
    categories.value = await categoryApi.list()
  } catch (err) {
    showError(err, '产品分类加载失败')
  }
})
</script>

<style scoped>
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

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

@media (max-width: 640px) {
  .form-grid {
    grid-template-columns: 1fr;
  }
}
</style>
