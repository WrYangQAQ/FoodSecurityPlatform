<template>
  <el-tag
    :type="meta.type"
    :effect="effect"
    :size="size"
    round
    class="status-tag"
    :class="{ 'status-tag--pulse': pulsing }"
  >
    <span v-if="pulsing" class="status-tag__dot" />
    {{ meta.label }}
  </el-tag>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import type { TagType } from '@/constants/enums'
import {
  auditResultMeta,
  chainBizTypeMeta,
  inspectionConclusionMeta,
  participantStatusMeta,
  recallLevelMeta,
  recallStatusMeta,
  reportVerifyMeta,
  resolveMeta,
  roleMeta,
  stageStatusMeta,
  stageTypeMeta,
  subjectAuditMeta,
  subjectTypeMeta,
  traceCodeStatusMeta,
  traceVerifyMeta,
  userStatusMeta,
  type StatusMeta,
} from '@/constants/enums'
import { RecallStatus, StageRecordStatus } from '@/api/types'

type StatusKind =
  | 'subjectAudit'
  | 'subjectType'
  | 'participantStatus'
  | 'stageStatus'
  | 'stageType'
  | 'chainBizType'
  | 'traceVerify'
  | 'traceCodeStatus'
  | 'conclusion'
  | 'reportVerify'
  | 'recallLevel'
  | 'recallStatus'
  | 'userStatus'
  | 'auditResult'
  | 'role'

const props = withDefaults(
  defineProps<{
    kind: StatusKind
    value?: number | string | boolean | null
    /** 后端返回的 xxxText，枚举值缺失时作为兜底文案 */
    text?: string | null
    size?: 'large' | 'default' | 'small'
    effect?: 'dark' | 'light' | 'plain'
  }>(),
  {
    value: null,
    text: null,
    size: 'small',
    effect: 'light',
  },
)

const maps: Record<Exclude<StatusKind, 'role'>, Record<number, StatusMeta>> = {
  subjectAudit: subjectAuditMeta,
  subjectType: subjectTypeMeta,
  participantStatus: participantStatusMeta,
  stageStatus: stageStatusMeta,
  stageType: stageTypeMeta,
  chainBizType: chainBizTypeMeta,
  traceVerify: traceVerifyMeta,
  traceCodeStatus: traceCodeStatusMeta,
  conclusion: inspectionConclusionMeta,
  reportVerify: reportVerifyMeta,
  recallLevel: recallLevelMeta,
  recallStatus: recallStatusMeta,
  userStatus: userStatusMeta,
  auditResult: auditResultMeta,
}

const meta = computed<StatusMeta>(() => {
  if (props.kind === 'role') {
    const code = String(props.value ?? '')
    return roleMeta[code] ?? { label: props.text || code || '未知', type: 'info' as TagType }
  }

  if (typeof props.value === 'boolean') {
    return props.value ? { label: props.text || '是', type: 'success' } : { label: props.text || '否', type: 'info' }
  }

  return resolveMeta(maps[props.kind], Number(props.value), props.text ?? undefined)
})

const pulsing = computed(
  () =>
    (props.kind === 'recallStatus' && Number(props.value) === RecallStatus.InProgress) ||
    (props.kind === 'stageStatus' && Number(props.value) === StageRecordStatus.Draft),
)
</script>

<style scoped>
.status-tag {
  font-weight: 500;
  letter-spacing: 0.2px;
}

.status-tag__dot {
  display: inline-block;
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
  margin-right: 4px;
  vertical-align: 1px;
  animation: status-pulse 1.6s ease-in-out infinite;
}

@keyframes status-pulse {
  0%,
  100% {
    opacity: 1;
    transform: scale(1);
  }
  50% {
    opacity: 0.35;
    transform: scale(0.82);
  }
}
</style>
