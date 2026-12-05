<template>
  <div class="trace-page">
    <!-- 查询栏 -->
    <section class="trace-search">
      <div class="trace-search__inner">
        <div class="trace-search__copy">
          <p class="trace-search__eyebrow">PUBLIC TRACEABILITY</p>
          <h1>食品溯源查询</h1>
          <p>输入包装上的溯源码，查看食品来源、生产过程和检测信息。</p>
        </div>
        <div class="trace-search__form">
          <el-input
            v-model="codeInput"
            size="large"
            placeholder="请输入溯源码，例如 FT202611275B64ED8DF61BB7AA"
            clearable
            maxlength="64"
            @keyup.enter="search"
          >
            <template #prefix>
              <el-icon><Search /></el-icon>
            </template>
          </el-input>
          <el-button type="primary" size="large" :loading="loading" @click="search">查询</el-button>
        </div>
        <div class="trace-search__demo">
          <span>演示溯源码：</span>
          <button type="button" class="mono trace-search__demo-code" @click="runDemo">{{ DEMO_TRACE_CODE }}</button>
          <el-button link type="primary" size="small" @click="copyDemo">复制</el-button>
        </div>
      </div>
    </section>

    <div class="trace-body">
      <!-- 未输入溯源码 -->
      <section v-if="!loading && !trace && !invalidCode && !errorMessage" class="idle-card panel">
        <div class="idle-card__icon">
          <el-icon :size="30"><Tickets /></el-icon>
        </div>
        <h2>输入溯源码开始查询</h2>
        <p>
          溯源码通常印刷在产品标签、包装封口或随货单据上。查询为公开能力，无需登录；平台只展示脱敏后的生产与流通信息。
        </p>
        <div class="idle-card__actions">
          <el-button type="primary" @click="runDemo">使用演示溯源码</el-button>
          <el-button @click="router.push('/products')">浏览产品目录</el-button>
        </div>
        <div class="idle-card__tips">
          <div v-for="tip in tips" :key="tip.title" class="idle-tip">
            <el-icon><component :is="tip.icon" /></el-icon>
            <div>
              <strong>{{ tip.title }}</strong>
              <span>{{ tip.desc }}</span>
            </div>
          </div>
        </div>
      </section>

      <!-- 加载中 -->
      <section v-else-if="loading" class="loading-card panel">
        <div class="skeleton-block" style="height: 90px" />
        <div class="skeleton-block" style="height: 130px; margin-top: 16px" />
        <div class="skeleton-block" style="height: 260px; margin-top: 16px" />
      </section>

      <!-- 网络或服务异常 -->
      <ErrorState
        v-else-if="errorMessage"
        title="溯源查询失败"
        :message="errorMessage"
        @retry="retry"
      >
        <template #action>
          <el-button @click="resetResult">重新输入</el-button>
        </template>
      </ErrorState>

      <!-- 无效溯源码 -->
      <section v-else-if="invalidCode" class="state-card panel">
        <div class="state-card__icon state-card__icon--danger">
          <el-icon :size="30"><CircleCloseFilled /></el-icon>
        </div>
        <span class="state-card__badge">溯源码无效</span>
        <h2>未找到该溯源码对应的有效记录</h2>
        <p class="state-card__message">{{ invalidMessage }}</p>
        <div class="state-card__reasons">
          <p>可能的原因：</p>
          <ul>
            <li>溯源码输入有误（多余空格、字母大小写不影响，但字符需完全一致）</li>
            <li>该溯源码尚未激活，或已被停用</li>
            <li>产品并非本平台登记批次，请核对包装来源</li>
          </ul>
        </div>
        <div class="state-card__actions">
          <el-button type="primary" @click="resetResult">重新输入溯源码</el-button>
          <el-button @click="runDemo">查看演示溯源码</el-button>
          <el-button text @click="router.push('/')">返回首页</el-button>
        </div>
        <p class="state-card__hint">本次无效查询已记录用于监管追溯，不会展示任何内部数据。</p>
      </section>

      <!-- 查询结果 -->
      <template v-else-if="trace">
        <!-- 结论横幅 -->
        <section class="verdict" :class="verdictClass">
          <div class="verdict__main">
            <div class="verdict__icon">
              <el-icon :size="30">
                <CircleCheckFilled v-if="trace.verifyResult === TraceVerifyResult.Valid" />
                <CircleCloseFilled v-else />
              </el-icon>
            </div>
            <div class="verdict__copy">
              <div class="verdict__eyebrow">哈希链校验结论</div>
              <h2>{{ trace.verifyResultText }}</h2>
              <p>{{ verdictDescription }}</p>
            </div>
          </div>
          <div class="verdict__meta">
            <div class="verdict__meta-item">
              <span>存证数量</span>
              <strong>{{ trace.evidenceCount }} 条</strong>
            </div>
            <div class="verdict__meta-item">
              <span>链尾摘要（短码）</span>
              <strong class="mono">{{ trace.tailHashShort || '—' }}</strong>
            </div>
            <div class="verdict__meta-item">
              <span>查询时间</span>
              <strong>{{ formatDateTime(trace.queriedAt) }}</strong>
            </div>
            <div class="verdict__meta-item">
              <span>溯源码状态</span>
              <strong>{{ trace.codeStatusText }}</strong>
            </div>
          </div>
          <div class="verdict__actions">
            <el-button type="primary" plain @click="openVerify">
              <el-icon><Stamp /></el-icon>
              验证存证
            </el-button>
            <el-button @click="resetResult">查询其他溯源码</el-button>
          </div>
        </section>

        <div v-if="trace.recall" class="mt-16">
          <div
            class="alert-strip"
            :class="trace.recall.status === RecallStatus.InProgress ? 'alert-strip--danger' : 'alert-strip--warning'"
          >
            <el-icon class="alert-strip__icon" :size="18"><WarningFilled /></el-icon>
            <div class="alert-strip__body">
              <div class="alert-strip__title">
                召回{{ trace.recall.status === RecallStatus.InProgress ? '进行中' : '记录' }} ·
                {{ trace.recall.levelText }}级 · {{ trace.recall.recallNo }}
                <StatusTag kind="recallStatus" :value="trace.recall.status" :text="trace.recall.statusText" class="ml-6" />
              </div>
              <p>{{ trace.recall.reason }}</p>
              <p class="subtle">
                发起时间 {{ formatDateTime(trace.recall.createdAt) }}
                <template v-if="trace.recall.completedAt"> · 完成时间 {{ formatDateTime(trace.recall.completedAt) }}</template>
              </p>
            </div>
          </div>
        </div>

        <!-- 产品与批次 -->
        <section class="panel mt-18">
          <div class="panel-header">
            <div>
              <div class="panel-title">产品与批次信息</div>
              <div class="panel-subtitle">查看该批次的产品和产地信息</div>
            </div>
            <span class="hash-chip">溯源码 {{ trace.code }}</span>
          </div>
          <div class="panel-body">
            <div class="product-head">
              <div>
                <div class="product-head__tags">
                  <span class="product-head__category">{{ trace.categoryName || '未分类' }}</span>
                  <span class="product-head__batch mono">批次 {{ trace.batchNo }}</span>
                </div>
                <h2 class="product-head__name">{{ trace.productName }}</h2>
                <p class="product-head__spec">{{ trace.spec || '规格未标注' }}</p>
              </div>
              <div class="product-head__subject">
                <span>生产主体</span>
                <strong>{{ trace.subjectName }}</strong>
              </div>
            </div>

            <div class="kv-grid mt-16">
              <div class="kv-item">
                <div class="kv-item__label">产地</div>
                <div class="kv-item__value">{{ trace.origin || '—' }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">生产日期</div>
                <div class="kv-item__value">{{ formatDate(trace.productionDate) }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">保质期至</div>
                <div class="kv-item__value">{{ trace.expiryDate ? formatDate(trace.expiryDate) : '未标注' }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">数量</div>
                <div class="kv-item__value">{{ formatQuantity(trace.quantity) }} {{ trace.unit }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">产品分类</div>
                <div class="kv-item__value">{{ trace.categoryName || '—' }}</div>
              </div>
              <div class="kv-item">
                <div class="kv-item__label">环节数量</div>
                <div class="kv-item__value">{{ trace.timeline.length }} 个环节</div>
              </div>
            </div>
          </div>
        </section>

        <!-- 环节时间线 -->
        <section class="panel mt-18">
          <div class="panel-header">
            <div>
              <div class="panel-title">全流程时间线</div>
              <div class="panel-subtitle">按时间查看食品生产和流通过程</div>
            </div>
            <span class="subtle">共 {{ trace.timeline.length }} 个环节</span>
          </div>
          <div class="panel-body">
            <EmptyState
              v-if="trace.timeline.length === 0"
              title="暂无环节记录"
              description="该批次尚未采集可公开的环节信息。"
            />
            <el-timeline v-else class="trace-timeline">
              <el-timeline-item
                v-for="(item, index) in trace.timeline"
                :key="`${item.recordTime}-${index}`"
                :timestamp="formatDateTime(item.recordTime)"
                placement="top"
                :color="index === 0 ? '#0e766e' : '#9bbdb7'"
                :hollow="index !== 0"
              >
                <div class="timeline-card">
                  <div class="timeline-card__head">
                    <div class="tag-row">
                      <StatusTag kind="stageType" :value="item.stageType" :text="item.stageTypeText" size="default" />
                      <el-tag v-if="item.isCorrection" type="warning" effect="plain" size="small" round>更正记录</el-tag>
                    </div>
                    <span class="timeline-card__subject">{{ item.subjectName }}</span>
                  </div>

                  <PayloadRenderer :payload="item.payload" class="mt-12" />

                  <p v-if="item.remark" class="timeline-card__remark">
                    <span>备注</span>{{ item.remark }}
                  </p>

                  <div v-if="item.attachments.length" class="timeline-attachments">
                    <div class="timeline-attachments__head">
                      <span>附件 {{ item.attachments.length }} 个</span>
                      <span class="subtle">公开页仅展示名称、类型与摘要，不提供下载</span>
                    </div>
                    <div class="timeline-attachments__list">
                      <div v-for="file in item.attachments" :key="`${file.fileName}-${file.fileHashShort}`" class="attachment">
                        <el-icon><Document /></el-icon>
                        <div class="attachment__meta">
                          <span class="attachment__name">{{ file.fileName }}</span>
                          <span class="attachment__sub">
                            {{ (file.fileType || '').replace('.', '').toUpperCase() || '文件' }} · 摘要
                            {{ file.fileHashShort }}
                          </span>
                        </div>
                      </div>
                    </div>
                  </div>

                  <div class="timeline-card__foot">
                    <span class="subtle">
                      录入人 {{ item.operatorNameMasked || '已脱敏' }}
                    </span>
                    <span v-if="item.evidenceNo" class="hash-chip">存证 {{ item.evidenceNo }}</span>
                    <span v-if="item.blockHashShort" class="hash-chip">块摘要 {{ item.blockHashShort }}</span>
                  </div>
                </div>
              </el-timeline-item>
            </el-timeline>
          </div>
        </section>

        <!-- 检测报告 -->
        <section class="panel mt-18">
          <div class="panel-header">
            <div>
              <div class="panel-title">检测报告摘要</div>
              <div class="panel-subtitle">仅展示已由监管核验通过的检测报告</div>
            </div>
            <span class="subtle">共 {{ trace.inspections.length }} 份</span>
          </div>
          <div class="panel-body">
            <EmptyState
              v-if="trace.inspections.length === 0"
              title="暂无公开的检测报告"
              description="报告上传后需经监管核验通过才会在公开页展示。"
            />
            <div v-else class="inspection-list">
              <div v-for="report in trace.inspections" :key="report.id" class="inspection-item">
                <div class="inspection-item__head">
                  <div>
                    <div class="inspection-item__no mono">{{ report.reportNo }}</div>
                    <div class="inspection-item__name">{{ report.reportName }}</div>
                  </div>
                  <div class="tag-row">
                    <StatusTag kind="conclusion" :value="report.conclusion" :text="report.conclusionText" size="default" />
                    <StatusTag kind="reportVerify" :value="report.verifyStatus" :text="report.verifyStatusText" />
                  </div>
                </div>
                <div class="inspection-item__meta">
                  <span>检测机构：{{ report.agencyName }}</span>
                  <span>检测时间：{{ formatDateTime(report.inspectedAt) }}</span>
                </div>
              </div>
            </div>
          </div>
        </section>

        <!-- 存证校验入口 -->
        <section class="verify-cta mt-18">
          <div>
            <h3>对存证数据存疑？</h3>
            <p>您可以再次检查溯源记录是否完整、是否存在异常。</p>
          </div>
          <el-button type="primary" @click="openVerify">
            <el-icon><Stamp /></el-icon>
            验证存证
          </el-button>
        </section>

        <p class="privacy-note">
          <el-icon><Lock /></el-icon>
          为保护个人信息，公开查询仅展示溯源所需的信息。
        </p>
      </template>
    </div>

    <!-- 验证存证抽屉 -->
    <el-drawer
      v-model="verifyDrawer"
      size="760px"
      :destroy-on-close="false"
      append-to-body
    >
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-drawer__title">存证逐条验证</span>
          <InfoTip title="验证范围">
            此次验证不包括附件文件内容。如需核验附件，请联系监管人员。
          </InfoTip>
        </div>
      </template>
      <div v-if="verifyLoading" class="verify-loading">
        <el-skeleton :rows="8" animated />
      </div>

      <ErrorState
        v-else-if="verifyError"
        title="验证失败"
        :message="verifyError"
        @retry="loadVerifyReport"
      />

      <template v-else-if="verifyReport">
        <div class="verify-summary">
          <div class="verify-summary__item" :class="verifyReport.chainValid ? 'is-ok' : 'is-bad'">
            <span>哈希链完整性</span>
            <strong>
              <el-icon><component :is="verifyReport.chainValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" /></el-icon>
              {{ verifyReport.chainValid ? '完整' : '异常' }}
            </strong>
          </div>
          <div class="verify-summary__item" :class="verifyReport.businessValid ? 'is-ok' : 'is-bad'">
            <span>业务快照一致性</span>
            <strong>
              <el-icon><component :is="verifyReport.businessValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" /></el-icon>
              {{ verifyReport.businessValid ? '一致' : '不一致' }}
            </strong>
          </div>
          <div class="verify-summary__item">
            <span>存证条数</span>
            <strong>{{ verifyReport.recordCount }}</strong>
          </div>
          <div class="verify-summary__item">
            <span>文件内容校验</span>
            <strong>{{ verifyReport.filesChecked ? '已校验' : '未校验' }}</strong>
          </div>
        </div>

        <div class="verify-tail">
          <span>链尾摘要（短码）</span>
          <span class="hash-chip">{{ verifyReport.tailHash ? verifyReport.tailHash.slice(0, 16) + '…' : '—' }}</span>
          <span class="subtle">校验时间 {{ formatDateTime(verifyReport.checkedAt) }}</span>
        </div>

        <div v-if="verifyReport.messages.length" class="verify-messages">
          <div v-for="message in verifyReport.messages" :key="message" class="alert-strip alert-strip--success">
            <el-icon class="alert-strip__icon"><InfoFilled /></el-icon>
            <div class="alert-strip__body">{{ message }}</div>
          </div>
        </div>

        <div class="verify-table mt-16">
          <el-table :data="verifyReport.records" size="small" border stripe>
            <el-table-column prop="seqNo" label="序号" width="64" align="center" />
            <el-table-column prop="bizTypeText" label="业务类型" width="110" />
            <el-table-column prop="evidenceNo" label="存证编号" min-width="160">
              <template #default="{ row }">
                <span class="mono" style="font-size: 12px">{{ row.evidenceNo }}</span>
              </template>
            </el-table-column>
            <el-table-column label="快照摘要" width="82" align="center">
              <template #default="{ row }">
                <el-icon :class="row.payloadHashValid ? 'check-ok' : 'check-bad'">
                  <component :is="row.payloadHashValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
                </el-icon>
              </template>
            </el-table-column>
            <el-table-column label="块摘要" width="74" align="center">
              <template #default="{ row }">
                <el-icon :class="row.blockHashValid ? 'check-ok' : 'check-bad'">
                  <component :is="row.blockHashValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
                </el-icon>
              </template>
            </el-table-column>
            <el-table-column label="链接" width="70" align="center">
              <template #default="{ row }">
                <el-icon :class="row.linkValid ? 'check-ok' : 'check-bad'">
                  <component :is="row.linkValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
                </el-icon>
              </template>
            </el-table-column>
            <el-table-column label="业务数据" width="82" align="center">
              <template #default="{ row }">
                <el-icon :class="row.businessValid ? 'check-ok' : 'check-bad'">
                  <component :is="row.businessValid ? 'CircleCheckFilled' : 'CircleCloseFilled'" />
                </el-icon>
              </template>
            </el-table-column>
            <el-table-column prop="message" label="说明" min-width="120">
              <template #default="{ row }">
                <span :class="row.message ? 'text-danger' : 'subtle'">{{ row.message || '通过' }}</span>
              </template>
            </el-table-column>
          </el-table>
        </div>
      </template>

      <template #footer>
        <el-button @click="verifyDrawer = false">关闭</el-button>
        <el-button type="primary" :loading="verifyLoading" @click="loadVerifyReport">重新校验</el-button>
      </template>
    </el-drawer>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  CircleCheckFilled,
  CircleCloseFilled,
  Connection,
  Document,
  InfoFilled,
  Lock,
  Search,
  Stamp,
  Tickets,
  WarningFilled,
} from '@element-plus/icons-vue'
import StatusTag from '@/components/StatusTag.vue'
import InfoTip from '@/components/InfoTip.vue'
import EmptyState from '@/components/EmptyState.vue'
import ErrorState from '@/components/ErrorState.vue'
import PayloadRenderer from '@/components/PayloadRenderer.vue'
import { traceApi } from '@/api/trace'
import { ApiError, resolveErrorMessage, showError } from '@/api/error'
import {
  RecallStatus,
  TraceVerifyResult,
  type ChainVerifyReport,
  type TraceView,
} from '@/api/types'
import { DEMO_TRACE_CODE } from '@/config'
import { copyText, formatDate, formatDateTime, formatQuantity } from '@/utils/format'

const route = useRoute()
const router = useRouter()

const codeInput = ref('')
const searchedCode = ref('')
const trace = ref<TraceView | null>(null)
const loading = ref(false)
const invalidCode = ref(false)
const invalidMessage = ref('')
const errorMessage = ref('')

const verifyDrawer = ref(false)
const verifyLoading = ref(false)
const verifyError = ref('')
const verifyReport = ref<ChainVerifyReport | null>(null)

const tips = [
  { title: '公开可查', desc: '无需登录，输入溯源码即可查看产品与批次信息。', icon: Search },
  { title: '实时核验', desc: '查询时检查溯源记录，及时提示信息异常。', icon: Connection },
  { title: '隐私保护', desc: '操作人姓名、联系方式与附件地址均不公开。', icon: Lock },
]

const verdictClass = computed(() => {
  if (!trace.value) {
    return ''
  }
  if (trace.value.verifyResult === TraceVerifyResult.Valid) {
    return 'is-valid'
  }
  return 'is-invalid'
})

const verdictDescription = computed(() => {
  if (!trace.value) {
    return ''
  }
  if (trace.value.verifyResult === TraceVerifyResult.Valid) {
    return '该溯源码对应的批次哈希链完整，业务数据与存证快照一致，未发现被篡改的迹象。'
  }
  if (trace.value.verifyResult === TraceVerifyResult.InvalidChain) {
    return '哈希链校验未通过，数据可能已被篡改。请谨慎判断商品真伪，并向属地监管部门反映。'
  }
  return '当前溯源码未通过校验，请核对包装来源。'
})

async function load(code: string): Promise<void> {
  const normalized = code.trim().toUpperCase()
  if (!normalized) {
    resetResult()
    return
  }
  if (normalized.length > 64) {
    ElMessage.warning('溯源码长度不能超过 64 个字符')
    return
  }

  searchedCode.value = normalized
  codeInput.value = normalized
  loading.value = true
  trace.value = null
  invalidCode.value = false
  invalidMessage.value = ''
  errorMessage.value = ''

  try {
    trace.value = await traceApi.query(normalized)
  } catch (error) {
    if (error instanceof ApiError && error.isNotFound) {
      invalidCode.value = true
      invalidMessage.value = error.message || '溯源码不存在或已停用'
    } else {
      errorMessage.value = resolveErrorMessage(error, '溯源查询失败，请稍后重试')
    }
  } finally {
    loading.value = false
  }
}

function search(): void {
  const code = codeInput.value.trim().toUpperCase()
  if (!code) {
    ElMessage.warning('请输入溯源码后再查询')
    return
  }
  if (code.length > 64) {
    ElMessage.warning('溯源码长度不能超过 64 个字符')
    return
  }

  const current = typeof route.query.code === 'string' ? route.query.code.toUpperCase() : ''
  if (current === code) {
    void load(code)
    return
  }
  void router.push({ path: '/trace', query: { code } })
}

function runDemo(): void {
  codeInput.value = DEMO_TRACE_CODE
  void router.push({ path: '/trace', query: { code: DEMO_TRACE_CODE } })
}

async function copyDemo(): Promise<void> {
  const ok = await copyText(DEMO_TRACE_CODE)
  ElMessage[ok ? 'success' : 'error'](ok ? '演示溯源码已复制' : '复制失败，请手动选择复制')
}

function resetResult(): void {
  trace.value = null
  invalidCode.value = false
  invalidMessage.value = ''
  errorMessage.value = ''
  searchedCode.value = ''
  if (route.query.code) {
    void router.replace({ path: '/trace' })
  }
}

function retry(): void {
  if (searchedCode.value) {
    void load(searchedCode.value)
  }
}

async function openVerify(): Promise<void> {
  if (!trace.value) {
    return
  }
  verifyDrawer.value = true
  await loadVerifyReport()
}

async function loadVerifyReport(): Promise<void> {
  if (!searchedCode.value) {
    return
  }
  verifyLoading.value = true
  verifyError.value = ''
  verifyReport.value = null
  try {
    verifyReport.value = await traceApi.verify(searchedCode.value)
  } catch (error) {
    verifyError.value = resolveErrorMessage(error, '存证校验失败，请稍后重试')
    showError(error, verifyError.value)
  } finally {
    verifyLoading.value = false
  }
}

watch(
  () => route.query.code,
  (value) => {
    const code = typeof value === 'string' ? value : ''
    if (!code) {
      if (trace.value || invalidCode.value || errorMessage.value) {
        resetResult()
      }
      return
    }
    if (code.toUpperCase() === searchedCode.value) {
      return
    }
    void load(code)
  },
  { immediate: true },
)
</script>

<style scoped>
.trace-page {
  min-height: 70vh;
  padding-bottom: 50px;
}

/* ============================== 顶部查询 ============================== */

.trace-search {
  background:
    radial-gradient(circle at 82% 8%, rgba(63, 178, 159, 0.22), transparent 44%),
    linear-gradient(150deg, #072522 0%, #0a3732 56%, #0b4038 100%);
  color: #e9f8f4;
}

.trace-search__inner {
  max-width: 1120px;
  margin: 0 auto;
  padding: 38px 28px 32px;
}

.trace-search__eyebrow {
  font-size: 10px;
  letter-spacing: 2.6px;
  color: rgba(143, 222, 208, 0.72);
  font-weight: 600;
}

.trace-search__copy h1 {
  margin-top: 7px;
  font-size: 28px;
  font-weight: 700;
  color: #f2fffb;
  letter-spacing: 0.6px;
}

.trace-search__copy p:last-child {
  margin-top: 6px;
  font-size: 12.5px;
  color: rgba(209, 238, 232, 0.62);
}

.trace-search__form {
  margin-top: 20px;
  display: flex;
  gap: 10px;
  max-width: 780px;
}

.trace-search__form :deep(.el-input__wrapper) {
  height: 46px;
  border-radius: 11px;
  background: rgba(255, 255, 255, 0.97);
  box-shadow: 0 12px 30px rgba(2, 24, 21, 0.22);
}

.trace-search__form .el-button {
  height: 46px;
  padding: 0 28px;
  border-radius: 11px;
  font-weight: 600;
  background: linear-gradient(145deg, #1ba393, #0c7c70);
  border: none;
}

.trace-search__demo {
  margin-top: 12px;
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  color: rgba(200, 234, 227, 0.52);
  flex-wrap: wrap;
}

.trace-search__demo-code {
  background: rgba(255, 255, 255, 0.07);
  border: 1px dashed rgba(126, 216, 199, 0.3);
  border-radius: 6px;
  padding: 2px 8px;
  color: #a4e9db;
  cursor: pointer;
  font-size: 11.5px;
}

.trace-search__demo :deep(.el-button.is-link) {
  color: #8fded0;
}

.trace-body {
  max-width: 1120px;
  margin: 0 auto;
  padding: 24px 28px 0;
}

/* ============================== 初始 / 无效状态 ============================== */

.idle-card {
  padding: 40px 32px 34px;
  text-align: center;
}

.idle-card__icon {
  width: 64px;
  height: 64px;
  margin: 0 auto 14px;
  border-radius: 18px;
  display: grid;
  place-items: center;
  background: var(--fs-primary-050);
  color: var(--fs-primary);
}

.idle-card h2 {
  font-size: 20px;
  color: var(--fs-ink);
  font-weight: 700;
}

.idle-card > p {
  margin: 8px auto 0;
  max-width: 520px;
  font-size: 13px;
  line-height: 1.8;
  color: var(--fs-muted);
}

.idle-card__actions {
  margin-top: 18px;
  display: flex;
  gap: 10px;
  justify-content: center;
  flex-wrap: wrap;
}

.idle-card__tips {
  margin-top: 32px;
  padding-top: 22px;
  border-top: 1px dashed var(--fs-border-strong);
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
  text-align: left;
}

.idle-tip {
  display: flex;
  gap: 10px;
  align-items: flex-start;
  color: var(--fs-primary);
}

.idle-tip div {
  display: flex;
  flex-direction: column;
}

.idle-tip strong {
  font-size: 13px;
  color: var(--fs-ink);
  font-weight: 650;
}

.idle-tip span {
  margin-top: 3px;
  font-size: 11.5px;
  line-height: 1.65;
  color: var(--fs-muted);
}

.loading-card {
  padding: 26px;
}

.state-card {
  padding: 40px 34px 30px;
  text-align: center;
}

.state-card__icon {
  width: 64px;
  height: 64px;
  margin: 0 auto 14px;
  border-radius: 18px;
  display: grid;
  place-items: center;
}

.state-card__icon--danger {
  background: var(--fs-danger-soft);
  color: var(--fs-danger);
}

.state-card__badge {
  display: inline-block;
  font-size: 11.5px;
  color: var(--fs-danger);
  background: var(--fs-danger-soft);
  border-radius: 999px;
  padding: 3px 12px;
}

.state-card h2 {
  margin-top: 12px;
  font-size: 21px;
  color: var(--fs-ink);
  font-weight: 700;
}

.state-card__message {
  margin-top: 8px;
  font-size: 13.5px;
  color: var(--fs-muted);
}

.state-card__reasons {
  max-width: 540px;
  margin: 20px auto 0;
  text-align: left;
  padding: 14px 18px;
  border-radius: 10px;
  background: #fafcfc;
  border: 1px solid var(--fs-border);
  font-size: 12.5px;
  color: var(--fs-muted);
}

.state-card__reasons p {
  font-weight: 600;
  color: var(--fs-text);
  margin-bottom: 4px;
}

.state-card__reasons ul {
  margin: 0;
  padding-left: 18px;
  line-height: 1.9;
}

.state-card__actions {
  margin-top: 22px;
  display: flex;
  gap: 10px;
  justify-content: center;
  flex-wrap: wrap;
}

.state-card__hint {
  margin-top: 18px;
  font-size: 11.5px;
  color: var(--fs-subtle);
}

/* ============================== 结论横幅 ============================== */

.verdict {
  border-radius: var(--fs-radius);
  padding: 22px 24px;
  border: 1px solid var(--fs-border);
  background: #fff;
  box-shadow: var(--fs-shadow);
  display: grid;
  grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr);
  gap: 18px 30px;
  align-items: center;
}

.verdict.is-valid {
  background: linear-gradient(135deg, #f2fbf7, #ffffff 60%);
  border-color: #cfe9dc;
}

.verdict.is-invalid {
  background: linear-gradient(135deg, #fdf3f0, #ffffff 60%);
  border-color: #f0d3cc;
}

.verdict__main {
  display: flex;
  gap: 16px;
  align-items: center;
}

.verdict__icon {
  flex: 0 0 auto;
  width: 58px;
  height: 58px;
  border-radius: 16px;
  display: grid;
  place-items: center;
}

.is-valid .verdict__icon {
  background: var(--fs-success-soft);
  color: var(--fs-success);
}

.is-invalid .verdict__icon {
  background: var(--fs-danger-soft);
  color: var(--fs-danger);
}

.verdict__eyebrow {
  font-size: 10.5px;
  letter-spacing: 1.4px;
  color: var(--fs-muted);
}

.verdict__copy h2 {
  margin-top: 2px;
  font-size: 25px;
  font-weight: 750;
  letter-spacing: 0.5px;
  color: var(--fs-ink);
}

.is-valid .verdict__copy h2 {
  color: #14603f;
}

.is-invalid .verdict__copy h2 {
  color: #97281d;
}

.verdict__copy p {
  margin-top: 5px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--fs-muted);
  max-width: 480px;
}

.verdict__meta {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px 22px;
  padding-left: 24px;
  border-left: 1px dashed var(--fs-border-strong);
}

.verdict__meta-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.verdict__meta-item span {
  font-size: 11px;
  color: var(--fs-muted);
}

.verdict__meta-item strong {
  font-size: 13px;
  color: var(--fs-ink);
  font-weight: 600;
  word-break: break-all;
}

.verdict__actions {
  grid-column: 1 / -1;
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
  padding-top: 14px;
  border-top: 1px solid var(--fs-border);
}

/* ============================== 产品信息 ============================== */

.mt-18 {
  margin-top: 18px;
}

.ml-6 {
  margin-left: 6px;
}

.product-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 20px;
  flex-wrap: wrap;
}

.product-head__tags {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.product-head__category {
  font-size: 11.5px;
  color: var(--fs-primary);
  background: var(--fs-primary-050);
  padding: 2px 9px;
  border-radius: 5px;
}

.product-head__batch {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.product-head__name {
  margin-top: 9px;
  font-size: 26px;
  font-weight: 750;
  color: var(--fs-ink);
  letter-spacing: 0.4px;
}

.product-head__spec {
  margin-top: 3px;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.product-head__subject {
  display: flex;
  flex-direction: column;
  gap: 2px;
  text-align: right;
  padding: 8px 14px;
  border-radius: 10px;
  background: #f8fbfa;
  border: 1px solid var(--fs-border);
}

.product-head__subject span {
  font-size: 11px;
  color: var(--fs-muted);
}

.product-head__subject strong {
  font-size: 13.5px;
  color: var(--fs-ink);
}

/* ============================== 时间线 ============================== */

.trace-timeline {
  padding-left: 2px;
}

.trace-timeline :deep(.el-timeline-item__timestamp) {
  font-size: 11.5px;
  color: var(--fs-muted);
  font-family: var(--fs-mono);
}

.trace-timeline :deep(.el-timeline-item__node) {
  box-shadow: 0 0 0 3px #fff;
}

.timeline-card {
  border: 1px solid var(--fs-border);
  border-radius: 12px;
  background: #fff;
  padding: 14px 16px;
  box-shadow: 0 1px 2px rgba(16, 42, 39, 0.03);
}

.timeline-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.timeline-card__subject {
  font-size: 12.5px;
  color: var(--fs-ink);
  font-weight: 600;
}

.timeline-card__remark {
  margin-top: 10px;
  font-size: 12.5px;
  color: var(--fs-text);
  line-height: 1.7;
}

.timeline-card__remark span {
  color: var(--fs-muted);
  margin-right: 6px;
}

.timeline-attachments {
  margin-top: 12px;
  padding: 10px 12px;
  border-radius: 9px;
  background: #f9fcfb;
  border: 1px dashed var(--fs-border-strong);
}

.timeline-attachments__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-text);
  margin-bottom: 8px;
}

.timeline-attachments__list {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 8px;
}

.attachment {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 7px 9px;
  border-radius: 8px;
  background: #fff;
  border: 1px solid var(--fs-border);
  color: var(--fs-primary);
  min-width: 0;
}

.attachment__meta {
  display: flex;
  flex-direction: column;
  min-width: 0;
  line-height: 1.4;
}

.attachment__name {
  font-size: 12px;
  color: var(--fs-ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.attachment__sub {
  font-size: 10.5px;
  color: var(--fs-muted);
}

.timeline-card__foot {
  margin-top: 12px;
  padding-top: 10px;
  border-top: 1px dashed var(--fs-border);
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

/* ============================== 检测报告 ============================== */

.inspection-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.inspection-item {
  padding: 14px 16px;
  border-radius: 10px;
  border: 1px solid var(--fs-border);
  background: #fbfdfc;
}

.inspection-item__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.inspection-item__no {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.inspection-item__name {
  font-size: 14px;
  color: var(--fs-ink);
  font-weight: 600;
  margin-top: 2px;
}

.inspection-item__meta {
  margin-top: 8px;
  display: flex;
  gap: 18px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-muted);
}

/* ============================== 验证 CTA ============================== */

.verify-cta {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 18px;
  flex-wrap: wrap;
  padding: 20px 24px;
  border-radius: var(--fs-radius);
  border: 1px solid #cfe5e0;
  background: linear-gradient(120deg, #f1faf7, #ffffff);
}

.verify-cta h3 {
  font-size: 15px;
  color: var(--fs-ink);
  font-weight: 650;
}

.verify-cta p {
  margin-top: 3px;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.privacy-note {
  margin-top: 18px;
  display: flex;
  align-items: flex-start;
  gap: 6px;
  font-size: 11.5px;
  line-height: 1.7;
  color: var(--fs-subtle);
}

/* ============================== 验证抽屉 ============================== */

.verify-loading {
  padding: 10px 4px;
}

.verify-summary {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px;
}

.verify-summary__item {
  padding: 12px 14px;
  border-radius: 10px;
  border: 1px solid var(--fs-border);
  background: #fbfdfc;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.verify-summary__item span {
  font-size: 11.5px;
  color: var(--fs-muted);
}

.verify-summary__item strong {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  font-size: 15px;
  color: var(--fs-ink);
}

.verify-summary__item.is-ok strong {
  color: var(--fs-success);
}

.verify-summary__item.is-bad strong {
  color: var(--fs-danger);
}

.verify-tail {
  margin-top: 12px;
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  font-size: 11.5px;
  color: var(--fs-muted);
}

.verify-messages {
  margin-top: 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.check-ok {
  color: var(--fs-success);
  font-size: 16px;
}

.check-bad {
  color: var(--fs-danger);
  font-size: 16px;
}

@media (max-width: 900px) {
  .verdict {
    grid-template-columns: 1fr;
  }

  .verdict__meta {
    padding-left: 0;
    border-left: none;
    border-top: 1px dashed var(--fs-border-strong);
    padding-top: 14px;
  }

  .idle-card__tips {
    grid-template-columns: 1fr;
    gap: 12px;
  }
}

@media (max-width: 640px) {
  .trace-search__inner {
    padding: 26px 16px 24px;
  }

  .trace-search__form {
    flex-direction: column;
  }

  .trace-body {
    padding: 16px 14px 0;
  }

  .product-head__subject {
    text-align: left;
  }

  .product-head__name {
    font-size: 22px;
  }

  .verdict__copy h2 {
    font-size: 21px;
  }

  .verify-summary {
    grid-template-columns: 1fr;
  }

  .idle-card {
    padding: 28px 18px;
  }

  .state-card {
    padding: 28px 18px;
  }
}
</style>
