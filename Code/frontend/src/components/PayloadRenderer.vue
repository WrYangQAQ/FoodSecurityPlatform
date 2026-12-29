<template>
  <div v-if="entries.length" class="payload-renderer">
    <div v-for="entry in entries" :key="entry.key" class="payload-renderer__item">
      <div class="payload-renderer__label">{{ entry.label }}</div>
      <div class="payload-renderer__value" :class="{ 'is-block': entry.isLong }">{{ entry.value }}</div>
    </div>
  </div>
  <p v-else class="payload-renderer__empty">该环节未填写业务字段</p>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { payloadEntries } from '@/utils/payload'

const props = defineProps<{ payload: unknown }>()

const entries = computed(() => payloadEntries(props.payload))
</script>

<style scoped>
.payload-renderer {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(210px, 1fr));
  gap: 10px 20px;
}

.payload-renderer__item {
  min-width: 0;
  padding: 8px 10px;
  border-radius: 8px;
  background: #f8fbfa;
  border: 1px solid #edf4f2;
}

.payload-renderer__label {
  font-size: 11.5px;
  color: var(--fs-muted);
  margin-bottom: 3px;
}

.payload-renderer__value {
  font-size: 13px;
  color: var(--fs-ink);
  word-break: break-word;
  line-height: 1.6;
}

.payload-renderer__value.is-block {
  white-space: pre-wrap;
  font-family: var(--fs-mono);
  font-size: 12px;
  max-height: 150px;
  overflow: auto;
}

.payload-renderer__empty {
  color: var(--fs-subtle);
  font-size: 13px;
}
</style>
