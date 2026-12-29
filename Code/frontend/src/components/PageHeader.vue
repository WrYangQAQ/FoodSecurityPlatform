<template>
  <div class="page-header">
    <div class="page-header__main">
      <h1 class="page-title">
        <slot name="icon" />
        {{ title }}
        <slot name="badge" />
      </h1>
      <p v-if="subtitle" class="page-subtitle">{{ subtitle }}</p>
      <slot name="meta" />
    </div>
    <div v-if="$slots.actions" class="page-header__actions">
      <slot name="actions" />
    </div>
  </div>
</template>

<script setup lang="ts">
defineProps<{
  title: string
  subtitle?: string
}>()
</script>
