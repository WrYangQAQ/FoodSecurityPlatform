<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="产品分类管理" subtitle="维护产品分类树。分类编码全局唯一，存在产品或子分类时不可删除。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button type="primary" @click="openCreate">
          <el-icon><Plus /></el-icon>
          新增分类
        </el-button>
      </template>
    </PageHeader>

    <section class="panel">
      <div class="panel-header">
        <div>
          <div class="panel-title">分类列表</div>
          <div class="panel-subtitle">共 {{ categories.length }} 个分类，按父级关系展示</div>
        </div>
      </div>

      <ErrorState v-if="error" :message="error" @retry="load" />

      <div v-else-if="loading" class="loading-block">
        <el-skeleton :rows="6" animated />
      </div>

      <EmptyState
        v-else-if="categories.length === 0"
        title="暂无产品分类"
        description="请先创建分类，再登记产品档案。"
      >
        <template #action>
          <el-button type="primary" @click="openCreate">新增分类</el-button>
        </template>
      </EmptyState>

      <div v-else class="table-wrap">
        <el-table :data="treeData" row-key="id" :tree-props="{ children: 'children' }" default-expand-all>
          <el-table-column label="分类名称" min-width="220">
            <template #default="{ row }">
              <div class="category-name">
                <el-icon><FolderOpened /></el-icon>
                <span>{{ row.name }}</span>
                <el-tag v-if="row.productCount > 0" type="info" effect="plain" size="small">
                  {{ row.productCount }} 个产品
                </el-tag>
              </div>
            </template>
          </el-table-column>
          <el-table-column prop="code" label="分类编码" width="160">
            <template #default="{ row }">
              <span class="mono">{{ row.code }}</span>
            </template>
          </el-table-column>
          <el-table-column prop="sortOrder" label="排序值" width="90" align="center" />
          <el-table-column label="操作" width="150" fixed="right">
            <template #default="{ row }">
              <div class="table-actions">
                <el-button link type="primary" size="small" @click="openEdit(row)">编辑</el-button>
                <el-button link type="danger" size="small" @click="remove(row)">删除</el-button>
              </div>
            </template>
          </el-table-column>
        </el-table>
      </div>
    </section>

    <el-dialog
      v-model="dialogVisible"
      :title="editingId ? '编辑分类' : '新增分类'"
      width="480px"
      align-center
      @closed="resetForm"
    >
      <el-form ref="formRef" :model="form" :rules="rules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="分类名称" prop="name">
          <el-input v-model="form.name" maxlength="50" placeholder="如：叶菜类" clearable />
        </el-form-item>
        <el-form-item label="分类编码" prop="code">
          <el-input
            v-model="form.code"
            maxlength="32"
            placeholder="仅字母、数字与下划线，如 LEAFY_VEG"
            :disabled="Boolean(editingId)"
            clearable
          />
          <span class="subtle">分类编码须保持唯一，创建后建议保持不变。</span>
        </el-form-item>
        <el-form-item label="父分类" prop="parentId">
          <el-select v-model="form.parentId" placeholder="顶级分类" clearable class="w-full">
            <el-option
              v-for="category in parentCandidates"
              :key="category.id"
              :label="category.name"
              :value="category.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="排序值" prop="sortOrder">
          <el-input-number v-model="form.sortOrder" :min="0" :max="9999" controls-position="right" class="w-full" />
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
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { FolderOpened, Plus, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import { categoryApi } from '@/api/product'
import { resolveErrorMessage, showError } from '@/api/error'
import type { Category, CategorySaveRequest } from '@/api/types'
import { useConfirm } from '@/composables/useConfirm'

interface CategoryNode extends Category {
  children?: CategoryNode[]
}

const categories = ref<Category[]>([])
const loading = ref(false)
const error = ref('')

const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const saving = ref(false)
const formRef = ref<FormInstance>()
const { confirm } = useConfirm()

const form = reactive<CategorySaveRequest>({
  name: '',
  code: '',
  parentId: null,
  sortOrder: 0,
})

const rules: FormRules = {
  name: [{ required: true, message: '请输入分类名称', trigger: 'submit' }],
  code: [
    { required: true, message: '请输入分类编码', trigger: 'submit' },
    { min: 2, max: 32, message: '编码长度需在 2~32 个字符之间', trigger: 'submit' },
    {
      pattern: /^[A-Za-z0-9_]+$/,
      message: '分类编码只能包含字母、数字与下划线',
      trigger: 'submit',
    },
  ],
}

const treeData = computed<CategoryNode[]>(() => {
  const map = new Map<number, CategoryNode>()
  categories.value.forEach((item) => map.set(item.id, { ...item, children: [] }))
  const roots: CategoryNode[] = []
  map.forEach((node) => {
    if (node.parentId && map.has(node.parentId)) {
      map.get(node.parentId)?.children?.push(node)
    } else {
      roots.push(node)
    }
  })
  return roots.map((node) => ({
    ...node,
    children: node.children && node.children.length > 0 ? node.children : undefined,
  }))
})

const parentCandidates = computed(() => {
  if (!editingId.value) {
    return categories.value
  }
  // 排除自身及其后代，避免形成环
  const excluded = new Set<number>([editingId.value])
  let changed = true
  while (changed) {
    changed = false
    categories.value.forEach((item) => {
      if (item.parentId && excluded.has(item.parentId) && !excluded.has(item.id)) {
        excluded.add(item.id)
        changed = true
      }
    })
  }
  return categories.value.filter((item) => !excluded.has(item.id))
})

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    categories.value = await categoryApi.list()
  } catch (err) {
    error.value = resolveErrorMessage(err, '分类列表加载失败')
  } finally {
    loading.value = false
  }
}

function resetForm(): void {
  form.name = ''
  form.code = ''
  form.parentId = null
  form.sortOrder = 0
  editingId.value = null
  formRef.value?.clearValidate()
}

function openCreate(): void {
  resetForm()
  dialogVisible.value = true
}

function openEdit(category: Category): void {
  editingId.value = category.id
  form.name = category.name
  form.code = category.code
  form.parentId = category.parentId
  form.sortOrder = category.sortOrder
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
    const payload: CategorySaveRequest = {
      name: form.name.trim(),
      code: form.code.trim().toUpperCase(),
      parentId: form.parentId ?? null,
      sortOrder: form.sortOrder,
    }
    if (editingId.value) {
      await categoryApi.update(editingId.value, payload)
      ElMessage.success('分类已更新')
    } else {
      await categoryApi.create(payload)
      ElMessage.success('分类已创建')
    }
    dialogVisible.value = false
    await load()
  } catch (err) {
    showError(err, '分类保存失败')
  } finally {
    saving.value = false
  }
}

async function remove(category: Category): Promise<void> {
  const approved = await confirm({
    title: '删除分类',
    message: `确认删除分类「${category.name}」？包含产品或子分类的分类无法删除。`,
    confirmText: '删除',
  })
  if (!approved) {
    return
  }

  try {
    await categoryApi.remove(category.id)
    ElMessage.success('分类已删除')
    await load()
  } catch (err) {
    showError(err, '分类删除失败')
  }
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.loading-block {
  padding: 20px;
}

.table-wrap {
  padding: 6px 8px 10px;
}

.category-name {
  display: flex;
  align-items: center;
  gap: 8px;
  color: var(--fs-ink);
}

.category-name .el-icon {
  color: var(--fs-primary);
}
</style>
