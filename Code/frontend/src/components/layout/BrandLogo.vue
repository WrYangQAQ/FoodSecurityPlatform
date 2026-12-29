<template>
  <router-link :to="to" class="brand" :class="{ 'brand--light': light }">
    <span class="brand__mark" aria-hidden="true">
      <svg viewBox="0 0 32 32" fill="none" xmlns="http://www.w3.org/2000/svg">
        <path
          d="M16 3.2 26.4 7v8.1c0 6.4-4.2 11.4-10.4 13.7C9.8 26.5 5.6 21.5 5.6 15.1V7L16 3.2Z"
          fill="currentColor"
          opacity="0.16"
        />
        <path
          d="M16 3.2 26.4 7v8.1c0 6.4-4.2 11.4-10.4 13.7C9.8 26.5 5.6 21.5 5.6 15.1V7L16 3.2Z"
          stroke="currentColor"
          stroke-width="1.5"
          stroke-linejoin="round"
        />
        <path d="m11 16.2 3.3 3.3L21 12.9" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" />
      </svg>
    </span>
    <span class="brand__text">
      <strong>食安链</strong>
      <em>食品安全溯源平台</em>
    </span>
  </router-link>
</template>

<script setup lang="ts">
withDefaults(
  defineProps<{
    to?: string
    light?: boolean
  }>(),
  {
    to: '/',
    light: false,
  },
)
</script>

<style scoped>
.brand {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  color: var(--fs-primary);
  text-decoration: none;
  min-width: 0;
}

.brand__mark {
  width: 38px;
  height: 38px;
  border-radius: 11px;
  display: grid;
  place-items: center;
  background: linear-gradient(145deg, #128b80, #0a5b55);
  color: #eafffb;
  box-shadow: 0 6px 14px rgba(10, 91, 85, 0.25);
  flex: 0 0 auto;
}

.brand__mark svg {
  width: 24px;
  height: 24px;
}

.brand__text {
  display: flex;
  flex-direction: column;
  line-height: 1.2;
  min-width: 0;
}

.brand__text strong {
  font-size: 18px;
  font-weight: 750;
  letter-spacing: 2px;
  color: var(--fs-ink);
}

.brand__text em {
  font-style: normal;
  font-size: 10.5px;
  letter-spacing: 0.6px;
  color: var(--fs-muted);
  margin-top: 2px;
  white-space: nowrap;
}

.brand--light .brand__text strong {
  color: #f2fbf9;
}

.brand--light .brand__text em {
  color: rgba(233, 247, 244, 0.62);
}

.brand--light .brand__mark {
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.18);
  box-shadow: none;
  color: #9fe3d8;
}
</style>
