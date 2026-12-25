<script setup lang="ts">
/** Lets the operator choose the network for a QR code, if the computer is in several. */
import { useI18n } from 'vue-i18n'
import type { LocalAddress } from './serverAddress'

/** The chosen address. */
const selected = defineModel<string | null>({ required: true })
defineProps<{
  /** All addresses of the computer. */
  addresses: LocalAddress[]
}>()
const { t } = useI18n()
</script>

<template>
  <p v-if="addresses.length > 1">
    <label>
      {{ t('join.network') }}
      <select v-model="selected">
        <option v-for="a in addresses" :key="a.address" :value="a.address">
          {{ t('join.networkOption', { network: a.network, address: a.address }) }}
        </option>
      </select>
    </label>
  </p>
</template>
