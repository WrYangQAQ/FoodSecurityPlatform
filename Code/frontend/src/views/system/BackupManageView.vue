<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="数据备份" subtitle="生成包含 data.json 与附件的 ZIP 全量备份，记录 SHA-256 校验和，可对历史备份做完整性校验。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :loading="loading" @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
        <el-button type="primary" @click="askCreate">
          <el-icon><FolderAdd /></el-icon>
          立即备份
        </el-button>
      </template>
    </PageHeader>

    <section class="panel mt-16">
      <div class="panel-header">
        <div>
          <div class="panel-title">备份记录</div>
          <div class="panel-subtitle">共 {{ backups.length }} 份备份</div>
        </div>
        <InfoTip title="备份与校验说明">
          备份为 ZIP 压缩包，包含业务数据 data.json 与附件文件，保存在后端配置的备份目录。完整性校验会重新计算文件校验和并检查 ZIP 结构与附件摘要，只记录“完整性校验”状态；它不等同于实际恢复验证。
        </InfoTip>
      </div>

      <ErrorState v-if="error" :message="error" @retry="load" />

      <div v-else-if="loading && backups.length === 0" style="padding: 20px">
        <el-skeleton :rows="5" animated />
      </div>

      <EmptyState
        v-else-if="backups.length === 0"
        title="暂无备份记录"
        description="建议在重要操作前执行一次全量备份，并定期校验备份文件完整性。"
      >
        <template #action>
          <el-button type="primary" @click="askCreate">立即备份</el-button>
        </template>
      </EmptyState>

      <div v-else class="table-wrap">
        <el-table :data="backups" stripe>
          <el-table-column label="备份文件" min-width="220">
            <template #default="{ row }">
              <div class="backup-cell">
                <el-icon><Document /></el-icon>
                <div>
                  <strong class="mono">{{ row.backupName }}</strong>
                  <span class="subtle">{{ row.backupTypeText }}备份 · {{ row.fileSize ? formatFileSize(row.fileSize) : '大小未知' }}</span>
                </div>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="结果" width="95">
            <template #default="{ row }">
              <el-tag :type="row.success ? 'success' : 'danger'" effect="light" size="small" round>
                {{ row.success ? '成功' : '失败' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="校验和（短码）" width="160">
            <template #default="{ row }">
              <span v-if="row.checksum" class="hash-chip">{{ row.checksum.slice(0, 16) }}…</span>
              <span v-else class="subtle">—</span>
            </template>
          </el-table-column>
          <el-table-column label="完整性校验" width="135">
            <template #default="{ row }">
              <el-tooltip
                v-if="row.integrityVerified"
                :content="row.integrityVerifiedAt ? `上次校验：${formatDateTime(row.integrityVerifiedAt)}` : '上次完整性校验通过'"
                placement="top"
              >
                <el-tag type="success" effect="plain" size="small" round>上次校验通过</el-tag>
              </el-tooltip>
              <el-tag v-else type="info" effect="plain" size="small" round>未校验</el-tag>
            </template>
          </el-table-column>
          <el-table-column label="恢复验证" width="110">
            <template #default="{ row }">
              <el-tag :type="row.restoreVerified ? 'success' : 'info'" effect="plain" size="small" round>
                {{ row.restoreVerified ? '已验证' : '未执行' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="操作人" width="110">
            <template #default="{ row }">{{ row.createdByName }}</template>
          </el-table-column>
          <el-table-column label="备份时间" width="160">
            <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
          </el-table-column>
          <el-table-column label="操作" width="110" fixed="right">
            <template #default="{ row }">
              <el-button
                link
                type="primary"
                size="small"
                :disabled="!row.success"
                :loading="verifyingId === row.id"
                @click="verify(row)"
              >
                校验完整性
              </el-button>
            </template>
          </el-table-column>
        </el-table>
      </div>
    </section>

    <section class="panel mt-16">
      <div class="panel-header">
        <div class="panel-title">备份说明</div>
      </div>
      <div class="panel-body">
        <ul class="backup-notes">
          <li>备份文件为 ZIP 压缩包，包含 data.json 与附件文件，校验和用于确认文件未被篡改或损坏。</li>
          <li>“完整性校验”表示已重新读取 ZIP、核对校验和、结构与附件摘要；“恢复验证”表示实际执行过恢复演练，两者不是同一状态。</li>
          <li>备份目录与文件数量可在“系统信息”页面查看。</li>
          <li>管理员应定期将备份文件复制到独立存储介质，避免与数据库同盘损坏。</li>
        </ul>
      </div>
    </section>

    <ConfirmDialog
      v-model="createVisible"
      title="执行全量备份"
      message="确认立即执行一次全量数据备份？备份过程可能持续数十秒，期间请勿重复提交。"
      confirm-text="开始备份"
      :loading="creating"
      :danger="false"
      @confirm="confirmCreate"
    />
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { Document, FolderAdd, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import ConfirmDialog from '@/components/ConfirmDialog.vue'
import { systemApi } from '@/api/system'
import { resolveErrorMessage, showError } from '@/api/error'
import type { Backup } from '@/api/types'
import { formatDateTime, formatFileSize } from '@/utils/format'

const backups = ref<Backup[]>([])
const loading = ref(false)
const error = ref('')

const createVisible = ref(false)
const creating = ref(false)
const verifyingId = ref<number | null>(null)

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    backups.value = await systemApi.backups()
  } catch (err) {
    error.value = resolveErrorMessage(err, '备份记录加载失败')
  } finally {
    loading.value = false
  }
}

function askCreate(): void {
  createVisible.value = true
}

async function confirmCreate(): Promise<void> {
  creating.value = true
  try {
    await systemApi.createBackup()
    ElMessage.success('备份完成')
    createVisible.value = false
    await load()
  } catch (err) {
    showError(err, '备份执行失败')
  } finally {
    creating.value = false
  }
}

async function verify(backup: Backup): Promise<void> {
  verifyingId.value = backup.id
  try {
    await systemApi.verifyBackup(backup.id)
    ElMessage.success('备份校验通过')
    await load()
  } catch (err) {
    showError(err, '备份校验失败')
    // 文件丢失或校验失败后刷新列表，避免继续显示上一次的通过状态
    await load()
  } finally {
    verifyingId.value = null
  }
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.mt-16 {
  margin-top: 16px;
}

.table-wrap {
  padding: 6px 8px 12px;
}

.backup-cell {
  display: flex;
  align-items: center;
  gap: 10px;
  color: var(--fs-primary);
  min-width: 0;
}

.backup-cell div {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.backup-cell strong {
  font-size: 12.5px;
  color: var(--fs-ink);
  font-weight: 600;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.backup-cell .subtle {
  font-size: 11px;
}

.backup-notes {
  margin: 0;
  padding-left: 18px;
  font-size: 12.5px;
  line-height: 2;
  color: var(--fs-muted);
}
</style>
