<template>
  <div class="fs-page">
    <div class="detail-top">
      <el-button link class="back-link" @click="router.push('/batches')">
        <el-icon><ArrowLeft /></el-icon>
        返回批次列表
      </el-button>
    </div>

    <ErrorState v-if="error" :message="error" @retry="loadAll" />

    <div v-else-if="loading && !detail" class="panel" style="padding: 24px">
      <el-skeleton :rows="7" animated />
    </div>

    <template v-else-if="detail">
      <section class="batch-hero panel">
        <div class="batch-hero__main">
          <div class="tag-row">
            <span class="mono batch-hero__no">{{ detail.batch.batchNo }}</span>
            <el-tag v-if="detail.batch.recalling" type="danger" effect="dark" round size="small">
              <el-icon><Warning /></el-icon>
              召回进行中
            </el-tag>
            <el-tag v-else-if="detail.batch.recalledHistory" type="warning" effect="plain" round size="small">
              曾发生召回
            </el-tag>
          </div>
          <h1>{{ detail.batch.productName }}</h1>
          <p class="batch-hero__meta">
            {{ detail.batch.subjectName }} · {{ detail.batch.categoryName }}
            <template v-if="detail.batch.spec"> · {{ detail.batch.spec }}</template>
          </p>
          <div class="batch-hero__tags">
            <span>生产日期 {{ formatDate(detail.batch.productionDate) }}</span>
            <span>保质期 {{ detail.batch.expiryDate ? formatDate(detail.batch.expiryDate) : '未标注' }}</span>
            <span>{{ formatQuantity(detail.batch.quantity) }} {{ detail.batch.unit }}</span>
            <span>产地 {{ detail.batch.originSnapshot }}</span>
          </div>
        </div>

        <div class="batch-hero__side">
          <div class="hero-stat">
            <span>环节</span>
            <strong>{{ detail.batch.stageCount }}</strong>
          </div>
          <div class="hero-stat">
            <span>存证</span>
            <strong>{{ detail.batch.evidenceCount }}</strong>
          </div>
          <div class="hero-stat">
            <span>溯源码</span>
            <strong>{{ detail.batch.traceCodeCount }}</strong>
          </div>
          <div class="hero-stat">
            <span>参与方</span>
            <strong>{{ detail.participants.length }}</strong>
          </div>
        </div>

        <div class="batch-hero__actions">
          <el-tooltip content="刷新" placement="top">
            <el-button @click="refresh" circle aria-label="刷新">
              <el-icon><Refresh /></el-icon>
            </el-button>
          </el-tooltip>
          <el-button
            v-if="(can.generateTraceCodes && (isOwner || auth.isAdmin)) || auth.isStaff"
            type="primary"
            plain
            @click="router.push({ path: '/trace-codes', query: { batchId: batchId } })"
          >
            <el-icon><Tickets /></el-icon>
            溯源码管理
          </el-button>
          <el-button v-if="can.viewChain" @click="router.push({ path: '/chain', query: { batchId: batchId } })">
            <el-icon><Connection /></el-icon>
            批次哈希链
          </el-button>
        </div>
      </section>

      <div v-if="detail.recall" class="mt-16">
        <div
          class="alert-strip"
          :class="detail.recall.status === RecallStatus.InProgress ? 'alert-strip--danger' : 'alert-strip--warning'"
        >
          <el-icon class="alert-strip__icon" :size="18"><WarningFilled /></el-icon>
          <div class="alert-strip__body">
            <div class="alert-strip__title">
              {{ detail.recall.recallNo }} · {{ detail.recall.levelText }}级召回 ·
              {{ detail.recall.statusText }}
            </div>
            <p>{{ detail.recall.reason }}</p>
          </div>
        </div>
      </div>

      <section class="panel mt-16">
        <el-tabs v-model="activeTab" class="batch-tabs" @tab-change="handleTabChange">
          <!-- 概览 -->
          <el-tab-pane label="概览" name="overview">
            <div class="tab-body">
              <div class="kv-grid">
                <div class="kv-item">
                  <div class="kv-item__label">批次号</div>
                  <div class="kv-item__value mono">{{ detail.batch.batchNo }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">产品</div>
                  <div class="kv-item__value">{{ detail.batch.productName }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">生产主体</div>
                  <div class="kv-item__value">{{ detail.batch.subjectName }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">分类</div>
                  <div class="kv-item__value">{{ detail.batch.categoryName }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">生产日期</div>
                  <div class="kv-item__value">{{ formatDate(detail.batch.productionDate) }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">保质期至</div>
                  <div class="kv-item__value">{{ detail.batch.expiryDate ? formatDate(detail.batch.expiryDate) : '未标注' }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">数量</div>
                  <div class="kv-item__value">{{ formatQuantity(detail.batch.quantity) }} {{ detail.batch.unit }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">产地快照</div>
                  <div class="kv-item__value">{{ detail.batch.originSnapshot }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">登记人</div>
                  <div class="kv-item__value">{{ detail.batch.createdByName }}</div>
                </div>
                <div class="kv-item">
                  <div class="kv-item__label">登记时间</div>
                  <div class="kv-item__value">{{ formatDateTime(detail.batch.createdAt) }}</div>
                </div>
              </div>

              <div class="section-title mt-24">哈希链摘要</div>
              <div class="chain-summary">
                <div class="chain-summary__item">
                  <span>存证条数</span>
                  <strong>{{ detail.chain.recordCount }}</strong>
                </div>
                <div class="chain-summary__item">
                  <span>链尾摘要（短码）</span>
                  <strong class="mono">{{ detail.chain.tailHash ? detail.chain.tailHash.slice(0, 16) + '…' : '—' }}</strong>
                </div>
                <div class="chain-summary__item">
                  <span>最新存证编号</span>
                  <strong class="mono">{{ detail.chain.lastEvidenceNo || '—' }}</strong>
                </div>
                <div class="chain-summary__item">
                  <span>最新存证时间</span>
                  <strong>{{ detail.chain.lastRecordedAt ? formatDateTime(detail.chain.lastRecordedAt) : '—' }}</strong>
                </div>
              </div>

              <div class="overview-actions mt-16">
                <el-button
                  size="small"
                  type="primary"
                  plain
                  @click="activeTab = 'chain'"
                >
                  查看完整哈希链
                </el-button>
                <el-button size="small" @click="activeTab = 'stages'">查看环节时间线</el-button>
                <el-button size="small" @click="activeTab = 'inspections'">查看检测报告</el-button>
              </div>
            </div>
          </el-tab-pane>

          <!-- 参与主体 -->
          <el-tab-pane label="参与主体" name="participants">
            <div class="tab-body">
              <div class="tab-toolbar">
                <span class="subtle">参与授权决定各主体可录入的环节类型；撤销后该主体将无法继续录入。</span>
                <el-button v-if="canAddParticipant" type="primary" size="small" @click="openParticipantDialog">
                  <el-icon><Plus /></el-icon>
                  新增参与方
                </el-button>
              </div>

              <el-table :data="detail.participants" stripe>
                <el-table-column prop="subjectName" label="参与主体" min-width="190" />
                <el-table-column label="主体类型" width="110">
                  <template #default="{ row }">
                    <StatusTag kind="subjectType" :value="row.subjectType" :text="row.subjectTypeText" />
                  </template>
                </el-table-column>
                <el-table-column label="批次内角色" width="120">
                  <template #default="{ row }">
                    <el-tag type="info" effect="plain" size="small">{{ row.roleInBatchText }}</el-tag>
                  </template>
                </el-table-column>
                <el-table-column label="授权状态" width="110">
                  <template #default="{ row }">
                    <StatusTag kind="participantStatus" :value="row.status" :text="row.statusText" />
                  </template>
                </el-table-column>
                <el-table-column label="授权时间" width="160">
                  <template #default="{ row }">
                    <span class="subtle">{{ row.authorizedAt ? formatDateTime(row.authorizedAt) : '—' }}</span>
                  </template>
                </el-table-column>
                <el-table-column label="撤销时间" width="160">
                  <template #default="{ row }">
                    <span class="subtle">{{ row.revokedAt ? formatDateTime(row.revokedAt) : '—' }}</span>
                  </template>
                </el-table-column>
                <el-table-column v-if="canAddParticipant" label="操作" width="100" fixed="right">
                  <template #default="{ row }">
                    <el-button
                      v-if="row.status === 1"
                      link
                      type="danger"
                      size="small"
                      @click="askRevoke(row)"
                    >
                      撤销
                    </el-button>
                    <span v-else class="subtle">—</span>
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </el-tab-pane>

          <!-- 环节时间线 -->
          <el-tab-pane label="环节时间线" name="stages">
            <div class="tab-body">
              <div class="tab-toolbar">
                <span class="subtle">
                  草稿仅本人可见；已存证记录不可编辑，如需修正请新增更正记录。
                </span>
                <div class="flex-gap">
                  <InfoTip v-if="auth.isAdmin" title="管理员提示">
                    当前管理员账号未关联主体档案。请使用已获授权的主体账号录入环节信息。
                  </InfoTip>
                  <el-tooltip content="刷新" placement="top">
                    <el-button size="small" :loading="stagesLoading" @click="loadStages" circle aria-label="刷新">
                      <el-icon><Refresh /></el-icon>
                    </el-button>
                  </el-tooltip>
                  <el-button
                    v-if="can.writeStages && !auth.isAdmin"
                    type="primary"
                    size="small"
                    @click="router.push({ path: '/stages/edit', query: { batchId } })"
                  >
                    <el-icon><Plus /></el-icon>
                    新增环节
                  </el-button>
                </div>
              </div>

              <ErrorState v-if="stagesError" :message="stagesError" @retry="loadStages" />
              <div v-else-if="stagesLoading" style="padding: 10px">
                <el-skeleton :rows="4" animated />
              </div>
              <EmptyState
                v-else-if="stages.length === 0"
                title="暂无环节记录"
                description="该批次尚未采集环节信息。完成种植、加工、仓储或物流环节后在此展示。"
              >
                <template #action>
                  <el-button
                    v-if="can.writeStages && !auth.isAdmin"
                    type="primary"
                    @click="router.push({ path: '/stages/edit', query: { batchId } })"
                  >
                    录入第一个环节
                  </el-button>
                </template>
              </EmptyState>

              <el-table v-else :data="stages" stripe>
                <el-table-column label="环节类型" width="120">
                  <template #default="{ row }">
                    <StatusTag kind="stageType" :value="row.stageType" :text="row.stageTypeText" />
                  </template>
                </el-table-column>
                <el-table-column label="发生时间" width="160">
                  <template #default="{ row }">{{ formatDateTime(row.recordTime) }}</template>
                </el-table-column>
                <el-table-column label="状态" width="100">
                  <template #default="{ row }">
                    <StatusTag kind="stageStatus" :value="row.status" :text="row.statusText" />
                  </template>
                </el-table-column>
                <el-table-column prop="operatorSubjectName" label="录入主体" min-width="160" />
                <el-table-column label="存证编号" min-width="160">
                  <template #default="{ row }">
                    <span v-if="row.evidence" class="mono" style="font-size: 11.5px">{{ row.evidence.evidenceNo }}</span>
                    <span v-else class="subtle">未存证</span>
                  </template>
                </el-table-column>
                <el-table-column label="附件" width="70" align="center">
                  <template #default="{ row }">{{ row.attachments.length }}</template>
                </el-table-column>
                <el-table-column label="操作" width="190" fixed="right">
                  <template #default="{ row }">
                    <div class="table-actions">
                      <el-button link type="primary" size="small" @click="openStage(row.id)">查看</el-button>
                      <template v-if="row.status === 0 && row.operatorUserId === auth.user?.id">
                        <el-button
                          link
                          type="primary"
                          size="small"
                          @click="router.push({ path: '/stages/edit', query: { batchId, recordId: row.id } })"
                        >
                          编辑
                        </el-button>
                        <el-button link type="success" size="small" @click="submitStage(row)">提交存证</el-button>
                      </template>
                      <el-button
                        v-else-if="row.status === 1 && can.writeStages && !auth.isAdmin"
                        link
                        type="warning"
                        size="small"
                        @click="router.push({ path: '/stages/edit', query: { batchId, correctFrom: row.id } })"
                      >
                        更正
                      </el-button>
                    </div>
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </el-tab-pane>

          <!-- 检测报告 -->
          <el-tab-pane label="检测报告" name="inspections">
            <div class="tab-body">
              <div class="tab-toolbar">
                <span class="subtle">检测报告需由检测机构上传并经监管核验，公开页仅展示核验通过的摘要。</span>
                <el-button
                  size="small"
                  @click="router.push({ path: '/inspections', query: { batchId } })"
                >
                  查看完整报告列表
                </el-button>
              </div>

              <EmptyState
                v-if="detail.inspections.length === 0"
                title="暂无检测报告"
                description="该批次尚未上传检测报告，或报告未在可见范围内。"
              />
              <el-table v-else :data="detail.inspections" stripe>
                <el-table-column prop="reportNo" label="报告编号" width="150">
                  <template #default="{ row }">
                    <span class="mono">{{ row.reportNo }}</span>
                  </template>
                </el-table-column>
                <el-table-column prop="reportName" label="报告名称" min-width="170" />
                <el-table-column prop="agencyName" label="检测机构" min-width="150" />
                <el-table-column label="检测时间" width="160">
                  <template #default="{ row }">{{ formatDateTime(row.inspectedAt) }}</template>
                </el-table-column>
                <el-table-column label="结论" width="100">
                  <template #default="{ row }">
                    <StatusTag kind="conclusion" :value="row.conclusion" :text="row.conclusionText" />
                  </template>
                </el-table-column>
                <el-table-column label="核验状态" width="110">
                  <template #default="{ row }">
                    <StatusTag kind="reportVerify" :value="row.verifyStatus" :text="row.verifyStatusText" />
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </el-tab-pane>

          <!-- 溯源码 -->
          <el-tab-pane label="溯源码" name="codes">
            <div class="tab-body">
              <div class="tab-toolbar">
                <span class="subtle">每个溯源码对应一个查询地址，消费者扫码后可查看溯源信息。</span>
                <div class="flex-gap">
                  <el-tooltip content="刷新" placement="top">
                    <el-button size="small" :loading="codesLoading" @click="loadCodes" circle aria-label="刷新">
                      <el-icon><Refresh /></el-icon>
                    </el-button>
                  </el-tooltip>
                  <el-button
                    v-if="can.generateTraceCodes && (isOwner || auth.isAdmin)"
                    type="primary"
                    size="small"
                    @click="openGenerateDialog"
                  >
                    <el-icon><Plus /></el-icon>
                    生成溯源码
                  </el-button>
                </div>
              </div>

              <ErrorState v-if="codesError" :message="codesError" @retry="loadCodes" />
              <div v-else-if="codesLoading" style="padding: 10px">
                <el-skeleton :rows="4" animated />
              </div>
              <EmptyState
                v-else-if="codes.length === 0"
                title="尚未生成溯源码"
                description="生成后可下载二维码并印刷到商品包装上，消费者扫码即可查询。"
              >
                <template #action>
                  <el-button
                    v-if="can.generateTraceCodes && (isOwner || auth.isAdmin)"
                    type="primary"
                    @click="openGenerateDialog"
                  >
                    批量生成溯源码
                  </el-button>
                </template>
              </EmptyState>
              <el-table v-else :data="codes" stripe max-height="420">
                <el-table-column label="溯源码" min-width="200">
                  <template #default="{ row }">
                    <span class="mono">{{ row.code }}</span>
                  </template>
                </el-table-column>
                <el-table-column label="状态" width="100">
                  <template #default="{ row }">
                    <StatusTag kind="traceCodeStatus" :value="row.status" :text="row.statusText" />
                  </template>
                </el-table-column>
                <el-table-column label="生成时间" width="160">
                  <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
                </el-table-column>
                <el-table-column label="操作" width="200" fixed="right">
                  <template #default="{ row }">
                    <div class="table-actions">
                      <el-button link type="primary" size="small" @click="showQr(row)">二维码</el-button>
                      <el-button link type="primary" size="small" @click="copyCode(row)">复制</el-button>
                      <el-button link type="info" size="small" @click="openTrace(row)">溯源页</el-button>
                    </div>
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </el-tab-pane>

          <!-- 哈希链 -->
          <el-tab-pane label="哈希链" name="chain">
            <div class="tab-body">
              <ChainPanel v-if="activeTab === 'chain'" :batch-id="batchId" />
            </div>
          </el-tab-pane>

          <!-- 召回记录 -->
          <el-tab-pane label="召回记录" name="recalls">
            <div class="tab-body">
              <div class="tab-toolbar">
                <span class="subtle">召回由监管人员发起，同一批次同时最多一个进行中召回单。</span>
                <el-button
                  v-if="can.manageRecalls"
                  size="small"
                  @click="router.push('/recalls')"
                >
                  前往召回管理
                </el-button>
              </div>

              <ErrorState v-if="recallsError" :message="recallsError" @retry="loadRecalls" />
              <div v-else-if="recallsLoading" style="padding: 10px">
                <el-skeleton :rows="3" animated />
              </div>
              <EmptyState
                v-else-if="recalls.length === 0"
                title="该批次暂无召回记录"
                description="如发现食品安全风险，监管人员可从召回管理页面发起召回。"
              />
              <el-table v-else :data="recalls" stripe>
                <el-table-column prop="recallNo" label="召回编号" width="160">
                  <template #default="{ row }">
                    <span class="mono">{{ row.recallNo }}</span>
                  </template>
                </el-table-column>
                <el-table-column label="级别" width="90">
                  <template #default="{ row }">
                    <StatusTag kind="recallLevel" :value="row.level" :text="row.levelText" />
                  </template>
                </el-table-column>
                <el-table-column label="状态" width="100">
                  <template #default="{ row }">
                    <StatusTag kind="recallStatus" :value="row.status" :text="row.statusText" />
                  </template>
                </el-table-column>
                <el-table-column prop="reason" label="召回原因" min-width="220" show-overflow-tooltip />
                <el-table-column label="发起时间" width="160">
                  <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
                </el-table-column>
                <el-table-column label="完成时间" width="160">
                  <template #default="{ row }">
                    {{ row.completedAt ? formatDateTime(row.completedAt) : '—' }}
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </el-tab-pane>
        </el-tabs>
      </section>
    </template>

    <!-- 新增参与方 -->
    <el-dialog v-model="participantVisible" title="新增批次参与方" width="520px" align-center @closed="resetParticipantForm">
      <el-form ref="participantFormRef" :model="participantForm" :rules="participantRules" :validate-on-rule-change="false" label-position="top">
        <el-form-item label="参与主体" prop="subjectId">
          <SubjectSelect
            v-if="auth.isStaff"
            v-model="participantForm.subjectId"
            placeholder="搜索并选择主体"
            @change="handleSubjectPicked"
          />
          <template v-else>
            <el-input-number
              v-model="participantForm.subjectId"
              :min="1"
              :controls="false"
              placeholder="请输入参与方主体编号"
              class="w-full"
            />
            <span class="subtle" style="margin-top: 4px; display: block">
              请输入参与方提供的主体编号，或联系管理员协助授权。
            </span>
          </template>
        </el-form-item>

        <el-form-item label="批次内角色" prop="roleInBatch">
          <el-select v-model="participantForm.roleInBatch" placeholder="请选择角色" class="w-full">
            <el-option
              v-for="option in availableRoleOptions"
              :key="option.value"
              :label="option.label"
              :value="option.value"
            />
          </el-select>
          <span class="subtle" style="margin-top: 4px; display: block">
            角色须与主体类型匹配：农户仅可担任农户；企业可担任加工、仓储、物流、销售；检测机构仅可担任检测机构。
          </span>
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="participantVisible = false">取消</el-button>
        <el-button type="primary" :loading="participantSubmitting" @click="submitParticipant">确认授权</el-button>
      </template>
    </el-dialog>

    <!-- 生成溯源码 -->
    <el-dialog v-model="generateVisible" width="420px" align-center>
      <template #header>
        <div class="dialog-header-with-tip">
          <span class="el-dialog__title">批量生成溯源码</span>
          <InfoTip title="生成说明">
            单次最多生成 500 个。生成后状态为“已激活”，可直接用于印刷与查询。
          </InfoTip>
        </div>
      </template>
      <el-form label-position="top">
        <el-form-item label="生成数量">
          <el-input-number v-model="generateCount" :min="1" :max="500" controls-position="right" class="w-full" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="generateVisible = false">取消</el-button>
        <el-button type="primary" :loading="generating" @click="generateCodes">生成</el-button>
      </template>
    </el-dialog>

    <!-- 环节详情 -->
    <el-drawer v-model="stageDrawer" title="环节记录详情" size="680px">
      <div v-if="stageLoading" style="padding: 8px"><el-skeleton :rows="6" animated /></div>
      <ErrorState v-else-if="stageError" :message="stageError" @retry="loadStageDetail" />
      <template v-else-if="stageDetail">
        <div class="stage-detail__head">
          <div class="tag-row">
            <StatusTag kind="stageType" :value="stageDetail.stageType" :text="stageDetail.stageTypeText" size="default" />
            <StatusTag kind="stageStatus" :value="stageDetail.status" :text="stageDetail.statusText" />
            <el-tag v-if="stageDetail.correctsRecordId" type="warning" effect="plain" size="small">更正记录</el-tag>
          </div>
          <span class="subtle">{{ formatDateTime(stageDetail.recordTime) }}</span>
        </div>

        <div class="kv-grid mt-16">
          <div class="kv-item">
            <div class="kv-item__label">录入主体</div>
            <div class="kv-item__value">{{ stageDetail.operatorSubjectName }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">录入人</div>
            <div class="kv-item__value">{{ stageDetail.operatorName }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">创建时间</div>
            <div class="kv-item__value">{{ formatDateTime(stageDetail.createdAt) }}</div>
          </div>
          <div class="kv-item">
            <div class="kv-item__label">备注</div>
            <div class="kv-item__value">{{ stageDetail.remark || '—' }}</div>
          </div>
        </div>

        <div class="section-title mt-24">业务字段</div>
        <PayloadRenderer :payload="stageDetail.payload" />

        <template v-if="stageDetail.evidence">
          <div class="section-title mt-24">存证信息</div>
          <div class="evidence-card">
            <div class="evidence-card__row">
              <span>存证编号</span>
              <strong class="mono">{{ stageDetail.evidence.evidenceNo }}</strong>
            </div>
            <div class="evidence-card__row">
              <span>链内序号</span>
              <strong class="mono">#{{ stageDetail.evidence.seqNo }}</strong>
            </div>
            <div class="evidence-card__row">
              <span>块摘要（短码）</span>
              <strong class="mono">{{ stageDetail.evidence.blockHash.slice(0, 24) }}…</strong>
            </div>
            <div class="evidence-card__row">
              <span>写入时间</span>
              <strong>{{ formatDateTime(stageDetail.evidence.createdAt) }}</strong>
            </div>
          </div>
          <div class="alert-strip mt-12">
            <el-icon class="alert-strip__icon"><Lock /></el-icon>
            <div class="alert-strip__body">该记录已存证，不可编辑。如内容有误，请新增一条更正记录关联原存证。</div>
          </div>
        </template>

        <div class="section-title mt-24">附件</div>
        <el-table v-if="stageDetail.attachments.length" :data="stageDetail.attachments" size="small">
          <el-table-column prop="originalFileName" label="文件名" min-width="180" />
          <el-table-column label="类型" width="80">
            <template #default="{ row }">{{ row.fileType.replace('.', '').toUpperCase() }}</template>
          </el-table-column>
          <el-table-column label="大小" width="90">
            <template #default="{ row }">{{ formatFileSize(row.fileSize) }}</template>
          </el-table-column>
          <el-table-column label="摘要" width="130">
            <template #default="{ row }">
              <span class="mono" style="font-size: 11.5px">{{ row.fileHashShort }}</span>
            </template>
          </el-table-column>
          <el-table-column label="操作" width="80">
            <template #default="{ row }">
              <el-button link type="primary" size="small" @click="downloadStageFile(row.id, row.originalFileName)">
                下载
              </el-button>
            </template>
          </el-table-column>
        </el-table>
        <p v-else class="subtle">该环节无附件。</p>
      </template>
    </el-drawer>

    <QrCodeDialog
      v-model="qrVisible"
      :content="qrContent"
      :code="qrCode"
      subtitle="扫描二维码可打开公开溯源页面"
    />

    <ConfirmDialog
      v-model="revokeVisible"
      title="撤销参与授权"
      :message="`确认撤销「${revokeTarget?.subjectName || ''}」在本批次的授权？撤销后该主体将无法继续录入环节。`"
      confirm-text="撤销授权"
      :loading="revoking"
      @confirm="confirmRevoke"
    />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import {
  ArrowLeft,
  Connection,
  Lock,
  Plus,
  Refresh,
  Tickets,
  Warning,
  WarningFilled,
} from '@element-plus/icons-vue'
import StatusTag from '@/components/StatusTag.vue'
import InfoTip from '@/components/InfoTip.vue'
import ErrorState from '@/components/ErrorState.vue'
import EmptyState from '@/components/EmptyState.vue'
import PayloadRenderer from '@/components/PayloadRenderer.vue'
import ChainPanel from '@/components/ChainPanel.vue'
import QrCodeDialog from '@/components/QrCodeDialog.vue'
import ConfirmDialog from '@/components/ConfirmDialog.vue'
import SubjectSelect from '@/components/selectors/SubjectSelect.vue'
import { batchApi } from '@/api/batch'
import { stageApi } from '@/api/stage'
import { traceApi } from '@/api/trace'
import { recallApi } from '@/api/recall'
import { resolveErrorMessage, showError } from '@/api/error'
import {
  BatchParticipantRole,
  RecallStatus,
  type BatchDetail,
  type Participant,
  type ParticipantAddRequest,
  type Recall,
  type RecallQuery,
  type StageRecord,
  type Subject,
  type TraceCode,
} from '@/api/types'
import { participantRoleOptions } from '@/constants/enums'
import { useAuthStore } from '@/stores/auth'
import { usePermission } from '@/composables/usePermission'
import { useConfirm } from '@/composables/useConfirm'
import { copyText, formatDate, formatDateTime, formatFileSize, formatQuantity } from '@/utils/format'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const { can } = usePermission()
const { confirm } = useConfirm()

const batchId = computed(() => Number(route.params.id))

const detail = ref<BatchDetail | null>(null)
const loading = ref(false)
const error = ref('')
const activeTab = ref('overview')

const stages = ref<StageRecord[]>([])
const stagesLoading = ref(false)
const stagesError = ref('')

const codes = ref<TraceCode[]>([])
const codesLoading = ref(false)
const codesError = ref('')

const recalls = ref<Recall[]>([])
const recallsLoading = ref(false)
const recallsError = ref('')

const isOwner = computed(() => {
  if (!detail.value || !auth.subject) {
    return false
  }
  return detail.value.batch.subjectId === auth.subject.id
})

const canAddParticipant = computed(
  () => can.value.manageParticipants && (isOwner.value || auth.isAdmin),
)
const canGenerateTraceCodes = computed(() => can.value.generateTraceCodes)
const canWriteStages = computed(() => can.value.writeStages)

/* ============================== 加载 ============================== */

async function loadDetail(): Promise<void> {
  if (!Number.isFinite(batchId.value) || batchId.value <= 0) {
    error.value = '批次编号不正确'
    return
  }
  loading.value = true
  error.value = ''
  try {
    detail.value = await batchApi.get(batchId.value)
  } catch (err) {
    error.value = resolveErrorMessage(err, '批次详情加载失败')
  } finally {
    loading.value = false
  }
}

async function loadStages(): Promise<void> {
  stagesLoading.value = true
  stagesError.value = ''
  try {
    stages.value = await batchApi.stages(batchId.value)
  } catch (err) {
    stages.value = []
    stagesError.value = resolveErrorMessage(err, '环节记录加载失败')
  } finally {
    stagesLoading.value = false
  }
}

async function loadCodes(): Promise<void> {
  codesLoading.value = true
  codesError.value = ''
  try {
    codes.value = await traceApi.listCodes(batchId.value)
  } catch (err) {
    codes.value = []
    codesError.value = resolveErrorMessage(err, '溯源码加载失败')
  } finally {
    codesLoading.value = false
  }
}

async function loadRecalls(): Promise<void> {
  recallsLoading.value = true
  recallsError.value = ''
  try {
    const query: RecallQuery = { batchId: batchId.value, pageIndex: 1, pageSize: 50 }
    const result = await recallApi.list(query)
    recalls.value = result.items
  } catch (err) {
    recalls.value = []
    recallsError.value = resolveErrorMessage(err, '召回记录加载失败')
  } finally {
    recallsLoading.value = false
  }
}

async function loadAll(force = false): Promise<void> {
  await loadDetail()
  if (!detail.value) {
    return
  }
  await loadTab(activeTab.value, force)
}

async function loadTab(tab: string, force = false): Promise<void> {
  if (tab === 'stages' && (force || stages.value.length === 0)) {
    await loadStages()
  } else if (tab === 'codes' && (force || codes.value.length === 0)) {
    await loadCodes()
  } else if (tab === 'recalls' && (force || recalls.value.length === 0)) {
    await loadRecalls()
  } else if (tab === 'participants') {
    try {
      const participants = await batchApi.participants(batchId.value)
      if (detail.value) {
        detail.value.participants = participants
      }
    } catch {
      // 参与方列表已在详情中返回，忽略单独刷新失败
    }
  }
}

function handleTabChange(tab: string | number): void {
  void loadTab(String(tab))
}

async function refresh(): Promise<void> {
  // 手动刷新强制重载当前标签，避免已有数组导致看到旧数据
  await loadAll(true)
}

/* ============================== 参与方 ============================== */

const participantVisible = ref(false)
const participantSubmitting = ref(false)
const participantFormRef = ref<FormInstance>()
const pickedSubject = ref<Subject | undefined>(undefined)
const participantForm = reactive<{ subjectId?: number; roleInBatch?: BatchParticipantRole }>({
  subjectId: undefined,
  roleInBatch: undefined,
})

const availableRoleOptions = computed(() => {
  const subjectType = pickedSubject.value?.subjectType
  if (!subjectType) {
    return participantRoleOptions
  }
  switch (subjectType) {
    case 1:
      return participantRoleOptions.filter((item) => item.value === BatchParticipantRole.Farmer)
    case 2:
      return participantRoleOptions.filter((item) =>
        [
          BatchParticipantRole.Processor,
          BatchParticipantRole.Warehouse,
          BatchParticipantRole.Logistics,
          BatchParticipantRole.Seller,
        ].includes(item.value),
      )
    case 3:
      return participantRoleOptions.filter((item) => item.value === BatchParticipantRole.InspectionAgency)
    default:
      return participantRoleOptions
  }
})

const participantRules: FormRules = {
  subjectId: [
    {
      validator: (_rule, value, callback) => {
        if (!value) {
          callback(new Error('请选择或填写参与主体编号'))
          return
        }
        callback()
      },
      trigger: 'submit',
    },
  ],
  roleInBatch: [{ required: true, message: '请选择批次内角色', trigger: 'submit' }],
}

function openParticipantDialog(): void {
  participantForm.subjectId = undefined
  participantForm.roleInBatch = undefined
  pickedSubject.value = undefined
  participantVisible.value = true
}

function resetParticipantForm(): void {
  participantFormRef.value?.clearValidate()
  pickedSubject.value = undefined
}

function handleSubjectPicked(subject: Subject | undefined): void {
  pickedSubject.value = subject
  participantForm.roleInBatch = undefined
}

async function submitParticipant(): Promise<void> {
  if (!participantFormRef.value) {
    return
  }
  const valid = await participantFormRef.value.validate().catch(() => false)
  if (!valid || !participantForm.subjectId || !participantForm.roleInBatch) {
    return
  }

  participantSubmitting.value = true
  try {
    const payload: ParticipantAddRequest = {
      subjectId: participantForm.subjectId,
      roleInBatch: participantForm.roleInBatch,
    }
    await batchApi.addParticipant(batchId.value, payload)
    ElMessage.success('参与方授权成功')
    participantVisible.value = false
    await loadDetail()
  } catch (err) {
    showError(err, '参与方授权失败')
  } finally {
    participantSubmitting.value = false
  }
}

const revokeVisible = ref(false)
const revoking = ref(false)
const revokeTarget = ref<Participant | null>(null)

function askRevoke(participant: Participant): void {
  revokeTarget.value = participant
  revokeVisible.value = true
}

async function confirmRevoke(): Promise<void> {
  if (!revokeTarget.value) {
    return
  }
  revoking.value = true
  try {
    await batchApi.revokeParticipant(batchId.value, revokeTarget.value.id)
    ElMessage.success('参与授权已撤销')
    revokeVisible.value = false
    await loadDetail()
  } catch (err) {
    showError(err, '撤销授权失败')
  } finally {
    revoking.value = false
  }
}

/* ============================== 环节 ============================== */

async function submitStage(stage: StageRecord): Promise<void> {
  const approved = await confirm({
    title: '提交环节存证',
    message: `确认提交「${stage.stageTypeText}」环节并写入哈希链？提交后不可编辑。`,
    confirmText: '提交存证',
    danger: false,
  })
  if (!approved) {
    return
  }

  try {
    await stageApi.submit(stage.id)
    ElMessage.success('环节存证成功')
    await loadDetail()
    await loadStages()
  } catch (err) {
    showError(err, '环节提交存证失败')
  }
}

const stageDrawer = ref(false)
const stageLoading = ref(false)
const stageError = ref('')
const stageDetail = ref<StageRecord | null>(null)
const activeStageId = ref<number | null>(null)

async function openStage(id: number): Promise<void> {
  activeStageId.value = id
  stageDrawer.value = true
  await loadStageDetail()
}

async function loadStageDetail(): Promise<void> {
  if (!activeStageId.value) {
    return
  }
  stageLoading.value = true
  stageError.value = ''
  stageDetail.value = null
  try {
    stageDetail.value = await stageApi.get(activeStageId.value)
  } catch (err) {
    stageError.value = resolveErrorMessage(err, '环节详情加载失败')
  } finally {
    stageLoading.value = false
  }
}

async function downloadStageFile(attachmentId: number, fileName: string): Promise<void> {
  try {
    await stageApi.downloadAttachment(batchId.value, attachmentId, fileName)
  } catch (err) {
    showError(err, '附件下载失败')
  }
}

/* ============================== 溯源码 ============================== */

const generateVisible = ref(false)
const generateCount = ref(1)
const generating = ref(false)
const qrVisible = ref(false)
const qrContent = ref('')
const qrCode = ref('')

function openGenerateDialog(): void {
  generateCount.value = 1
  generateVisible.value = true
}

async function generateCodes(): Promise<void> {
  generating.value = true
  try {
    const result = await traceApi.generateCodes(batchId.value, generateCount.value)
    ElMessage.success(`已生成 ${result.length} 个溯源码`)
    generateVisible.value = false
    codes.value = [...result, ...codes.value]
    await loadDetail()
  } catch (err) {
    showError(err, '溯源码生成失败')
  } finally {
    generating.value = false
  }
}

function showQr(code: TraceCode): void {
  qrContent.value = code.qrContent
  qrCode.value = code.code
  qrVisible.value = true
}

async function copyCode(code: TraceCode): Promise<void> {
  const ok = await copyText(code.code)
  ElMessage[ok ? 'success' : 'error'](ok ? '溯源码已复制' : '复制失败，请手动复制')
}

function openTrace(code: TraceCode): void {
  const href = router.resolve({ path: '/trace', query: { code: code.code } }).href
  window.open(href, '_blank', 'noopener')
}

onMounted(() => {
  const tab = route.query.tab
  if (typeof tab === 'string' && ['overview', 'participants', 'stages', 'inspections', 'codes', 'chain', 'recalls'].includes(tab)) {
    activeTab.value = tab
  }
  void loadAll()
})

watch(
  () => route.params.id,
  () => {
    activeTab.value = 'overview'
    stages.value = []
    codes.value = []
    recalls.value = []
    void loadAll()
  },
)
</script>

<style scoped>
.back-link {
  color: var(--fs-muted);
  margin-bottom: 10px;
}

.batch-hero {
  padding: 22px 24px;
  display: flex;
  align-items: flex-start;
  gap: 26px;
  flex-wrap: wrap;
  background:
    radial-gradient(circle at 92% 0%, rgba(37, 155, 140, 0.12), transparent 46%),
    #fff;
}

.batch-hero__main {
  flex: 1;
  min-width: 260px;
}

.batch-hero__no {
  font-size: 12px;
  color: var(--fs-muted);
  background: #f4f9f8;
  border: 1px solid var(--fs-border);
  border-radius: 6px;
  padding: 2px 9px;
}

.batch-hero__main h1 {
  margin-top: 9px;
  font-size: 27px;
  font-weight: 750;
  color: var(--fs-ink);
  letter-spacing: 0.4px;
}

.batch-hero__meta {
  margin-top: 3px;
  font-size: 12.5px;
  color: var(--fs-muted);
}

.batch-hero__tags {
  margin-top: 12px;
  display: flex;
  gap: 8px 18px;
  flex-wrap: wrap;
  font-size: 12px;
  color: var(--fs-text);
}

.batch-hero__side {
  display: grid;
  grid-template-columns: repeat(2, minmax(84px, 1fr));
  gap: 8px 18px;
  padding: 6px 18px;
  border-left: 1px dashed var(--fs-border-strong);
}

.hero-stat {
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.hero-stat span {
  font-size: 11px;
  color: var(--fs-muted);
}

.hero-stat strong {
  font-size: 20px;
  font-family: var(--fs-mono);
  color: var(--fs-ink);
}

.batch-hero__actions {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  width: 100%;
  padding-top: 14px;
  border-top: 1px solid var(--fs-border);
}

.mt-12 {
  margin-top: 12px;
}

.mt-16 {
  margin-top: 16px;
}

.mt-24 {
  margin-top: 24px;
}

.batch-tabs :deep(.el-tabs__header) {
  padding: 0 22px;
  margin-bottom: 0;
}

.batch-tabs :deep(.el-tabs__content) {
  padding: 0;
}

.tab-body {
  padding: 18px 22px 24px;
}

.tab-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  margin-bottom: 14px;
}

.chain-summary {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
  gap: 10px;
}

.chain-summary__item {
  padding: 12px 14px;
  border-radius: 10px;
  border: 1px solid var(--fs-border);
  background: #fbfdfc;
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.chain-summary__item span {
  font-size: 11px;
  color: var(--fs-muted);
}

.chain-summary__item strong {
  font-size: 13px;
  color: var(--fs-ink);
  font-weight: 600;
  word-break: break-all;
}

.overview-actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.stage-detail__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding-bottom: 12px;
  border-bottom: 1px solid var(--fs-border);
}

.evidence-card {
  border: 1px solid #d5e7e2;
  border-radius: 10px;
  background: #f5fbf9;
  padding: 12px 14px;
  display: flex;
  flex-direction: column;
  gap: 7px;
}

.evidence-card__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12.5px;
}

.evidence-card__row span {
  color: var(--fs-muted);
}

.evidence-card__row strong {
  color: var(--fs-ink);
  font-weight: 600;
  word-break: break-all;
  text-align: right;
}

@media (max-width: 900px) {
  .batch-hero__side {
    border-left: none;
    border-top: 1px dashed var(--fs-border-strong);
    padding: 12px 0 0;
    width: 100%;
    grid-template-columns: repeat(4, minmax(0, 1fr));
  }
}

@media (max-width: 640px) {
  .batch-hero {
    padding: 18px 16px;
  }

  .batch-tabs :deep(.el-tabs__header) {
    padding: 0 12px;
  }

  .tab-body {
    padding: 14px 12px 20px;
  }
}
</style>
