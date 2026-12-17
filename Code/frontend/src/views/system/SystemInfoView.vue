<template>
  <div class="fs-page fs-page--narrow">
    <PageHeader title="系统信息" subtitle="查看后端运行环境、数据库可用性、文件存储与哈希链存证规模。">
      <template #actions>
        <el-tooltip content="刷新" placement="top">
          <el-button :loading="loading" @click="load" circle aria-label="刷新">
            <el-icon><Refresh /></el-icon>
          </el-button>
        </el-tooltip>
      </template>
    </PageHeader>

    <ErrorState v-if="error" :message="error" @retry="load" />

    <div v-else-if="loading && !info" class="panel" style="padding: 24px">
      <el-skeleton :rows="6" animated />
    </div>

    <template v-else-if="info">
      <section class="info-hero panel">
        <div class="info-hero__icon">
          <el-icon :size="28"><Monitor /></el-icon>
        </div>
        <div class="info-hero__main">
          <h2>{{ info.name }}</h2>
          <p class="subtle">版本 {{ info.version }} · 服务器时间 {{ formatDateTime(info.serverTime) }}</p>
        </div>
        <el-tag :type="info.databaseAvailable ? 'success' : 'danger'" effect="dark" round size="large">
          {{ info.databaseAvailable ? '数据库连接正常' : '数据库连接异常' }}
        </el-tag>
      </section>

      <div class="info-grid mt-16">
        <section class="info-card panel">
          <div class="info-card__label">文件存储目录</div>
          <div class="info-card__value mono">{{ info.storageRoot }}</div>
          <p class="subtle">后端配置文件上传根目录，仅管理员可见</p>
        </section>
        <section class="info-card panel">
          <div class="info-card__label">已上传文件</div>
          <div class="info-card__value">{{ info.fileCount }} <span>个</span></div>
          <p class="subtle">图片与 PDF 附件累计数量</p>
        </section>
        <section class="info-card panel">
          <div class="info-card__label">哈希链存证</div>
          <div class="info-card__value">{{ info.chainRecordCount }} <span>条</span></div>
          <p class="subtle">全部业务事件上链总数</p>
        </section>
        <section class="info-card panel">
          <div class="info-card__label">服务器时间</div>
          <div class="info-card__value info-card__value--small">{{ formatDateTime(info.serverTime) }}</div>
          <p class="subtle">以 UTC 存储，页面按本地时区展示</p>
        </section>
      </div>

      <section class="panel mt-16">
        <div class="panel-header">
          <div class="panel-title">部署检查清单</div>
          <InfoTip title="部署安全提示">
            生产部署前请替换 JWT 签名密钥、数据库口令与演示账号密码，并关闭种子数据开关；本页展示的存储路径不应对外公开。
          </InfoTip>
        </div>
        <div class="panel-body">
          <div class="check-list">
            <div class="check-item">
              <el-icon :class="info.databaseAvailable ? 'check-ok' : 'check-bad'">
                <component :is="info.databaseAvailable ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
              </el-icon>
              <div>
                <strong>数据库连接</strong>
                <span>{{ info.databaseAvailable ? 'SQL Server 连接可用，接口可正常读写' : '数据库不可用，请检查连接字符串与服务状态' }}</span>
              </div>
            </div>
            <div class="check-item">
              <el-icon :class="info.fileCount >= 0 ? 'check-ok' : 'check-bad'">
                <CircleCheckFilled />
              </el-icon>
              <div>
                <strong>文件存储</strong>
                <span>存储目录可访问，当前包含 {{ info.fileCount }} 个文件</span>
              </div>
            </div>
            <div class="check-item">
              <el-icon :class="info.chainRecordCount > 0 ? 'check-ok' : 'check-warn'">
                <component :is="info.chainRecordCount > 0 ? 'CircleCheckFilled' : 'WarningFilled'" />
              </el-icon>
              <div>
                <strong>哈希链存证</strong>
                <span>
                  {{ info.chainRecordCount > 0 ? `已产生 ${info.chainRecordCount} 条存证，可执行链校验` : '尚无存证数据，登记批次后自动写入' }}
                </span>
              </div>
            </div>
            <div class="check-item">
              <el-icon class="check-ok"><CircleCheckFilled /></el-icon>
              <div>
                <strong>前端环境</strong>
                <span>API 基础地址 {{ API_BASE_URL }}；生产部署请通过环境变量 VITE_API_BASE_URL 覆盖</span>
              </div>
            </div>
          </div>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { CircleCheckFilled, Monitor, Refresh } from '@element-plus/icons-vue'
import PageHeader from '@/components/PageHeader.vue'
import InfoTip from '@/components/InfoTip.vue'
import ErrorState from '@/components/ErrorState.vue'
import { systemApi } from '@/api/system'
import { resolveErrorMessage } from '@/api/error'
import type { SystemInfo } from '@/api/types'
import { API_BASE_URL } from '@/config'
import { formatDateTime } from '@/utils/format'

const info = ref<SystemInfo | null>(null)
const loading = ref(false)
const error = ref('')

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    info.value = await systemApi.info()
  } catch (err) {
    error.value = resolveErrorMessage(err, '系统信息加载失败')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void load()
})
</script>

<style scoped>
.info-hero {
  display: flex;
  align-items: center;
  gap: 18px;
  padding: 22px 24px;
  flex-wrap: wrap;
  background:
    radial-gradient(circle at 90% 0%, rgba(37, 155, 140, 0.12), transparent 48%),
    #fff;
}

.info-hero__icon {
  width: 54px;
  height: 54px;
  border-radius: 14px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
  flex: 0 0 auto;
}

.info-hero__main {
  flex: 1;
  min-width: 200px;
}

.info-hero__main h2 {
  font-size: 20px;
  font-weight: 700;
  color: var(--fs-ink);
}

.info-hero__main p {
  margin-top: 3px;
  font-size: 12px;
}

.info-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 14px;
}

.info-card {
  padding: 18px 20px;
}

.info-card__label {
  font-size: 11.5px;
  color: var(--fs-muted);
  letter-spacing: 0.2px;
}

.info-card__value {
  margin-top: 8px;
  font-size: 26px;
  font-weight: 700;
  color: var(--fs-ink);
  font-variant-numeric: tabular-nums;
  word-break: break-all;
}

.info-card__value span {
  font-size: 12px;
  color: var(--fs-muted);
  font-weight: 500;
}

.info-card__value--small {
  font-size: 17px;
  font-family: var(--fs-mono);
}

.info-card p {
  margin-top: 5px;
  font-size: 11.5px;
  line-height: 1.6;
}

.check-list {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.check-item {
  display: flex;
  gap: 10px;
  align-items: flex-start;
}

.check-item > .el-icon {
  font-size: 17px;
  margin-top: 2px;
  flex: 0 0 auto;
}

.check-item div {
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.check-item strong {
  font-size: 13px;
  color: var(--fs-ink);
  font-weight: 600;
}

.check-item span {
  font-size: 11.5px;
  color: var(--fs-muted);
  line-height: 1.65;
  word-break: break-all;
}

.check-ok {
  color: var(--fs-success);
}

.check-bad {
  color: var(--fs-danger);
}

.check-warn {
  color: var(--fs-warning);
}

.mt-16 {
  margin-top: 16px;
}

@media (max-width: 700px) {
  .info-grid {
    grid-template-columns: 1fr;
  }
}
</style>
