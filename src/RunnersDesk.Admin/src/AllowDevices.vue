<script setup lang="ts">
/** Stands where an address for other devices would be while the firewall of this computer keeps them out, and offers to let them in. */
import { onUnmounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ServerAddresses } from './serverAddress'

const emit = defineEmits<{
  /** Other devices can reach the server now. Comes with its answer to GET /api/timing/join-code. */
  allowed: [answer: ServerAddresses]
}>()

const { t } = useI18n()

/** What is going on; `opening` is the moment in which the server changes over to the network and answers nobody. */
const step = ref<'allow' | 'asking' | 'opening'>('allow')
/** Nobody has agreed to the last question of Windows, or the server did not come back. */
const refused = ref(false)
/** The server is away for about five seconds, so this is plenty. */
const attempts = 30
const pauseMs = 1000
/** Set on unmount so that nothing goes on asking. */
let disposed = false

/** Lets Windows ask whether other devices may get in. The answer comes only after somebody has decided. */
async function allow(): Promise<void> {
  step.value = 'asking'
  refused.value = false
  if (await asksWindows()) {
    step.value = 'opening'
    if (await isReachable()) return
  }
  step.value = 'allow'
  refused.value = true
}

async function asksWindows(): Promise<boolean> {
  try {
    return (await fetch('/api/network-access', { method: 'POST' })).ok
  } catch {
    return false
  }
}

/**
 * Waits until the server answers from the network. The first pause is needed: the server says that it is open a moment before it changes
 * over, but once it has begun, it answers nobody until it listens in the network.
 * @returns True as well if this component is gone, where nobody wants to know.
 */
async function isReachable(): Promise<boolean> {
  for (let i = 0; i < attempts; i++) {
    await new Promise((resolve) => setTimeout(resolve, pauseMs))
    if (disposed) return true
    try {
      const response = await fetch('/api/timing/join-code')
      const answer = response.ok ? ((await response.json()) as ServerAddresses) : null
      if (answer && !answer.isBlocked) {
        emit('allowed', answer)
        return true
      }
    } catch {
      // Still changing over.
    }
  }
  return false
}

onUnmounted(() => (disposed = true))
</script>

<template>
  <p>{{ t('allow.blocked') }}</p>
  <p><button type="button" class="primary" :disabled="step !== 'allow'" @click="allow">{{ t(`allow.${step}`) }}</button></p>
  <p v-if="refused" role="alert">{{ t('allow.refused') }}</p>
</template>
