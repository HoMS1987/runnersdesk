<script setup lang="ts">
/** Asks who gets a certificate and what it names (A-64, A-65). In a race without scoring everybody gets one for having taken part. */
import { computed, reactive, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import PdfDialog from './PdfDialog.vue'
import { certificatePlaces, recipients } from './results'
import { useSession } from './session'

const props = defineProps<{
  /** Address of the race. */
  base: string
  /** Name of the race. */
  race: string
  /** Nobody gets a place in this race. */
  withoutScoring: boolean
  /** Something to know before; empty for nothing. */
  hint: string
}>()

const { t, locale } = useI18n()
const { event } = useEvent()
const { session } = useSession()
const dialog = useTemplateRef('dialog')
const title = computed(() => t('results.certificatesOf', { race: props.race }))
const choice = reactive({
  recipients: 'Everybody' as (typeof recipients)[number],
  /** Empty for a certificate without place and time. */
  place: 'AgeClass' as (typeof certificatePlaces)[number] | '',
  signatures: false,
  /** Off for paper that already has one. */
  logo: true,
})

const address = computed(() => {
  const query = new URLSearchParams({
    recipients: choice.recipients,
    signatures: String(choice.signatures),
    language: locale.value,
  })
  if (session.value?.logo) query.set('logo', String(choice.logo))
  if (choice.place) query.set('place', choice.place)
  return `${props.base}/certificates.pdf?${query}`
})
defineExpose({ open: () => dialog.value?.open() })
</script>

<template>
  <PdfDialog ref="dialog" :title="title" :file="`${event?.name}, ${title}`" :address="address" :hint="hint">
    <p v-if="withoutScoring">{{ t('results.forEverybody') }}</p>
    <template v-else>
      <label for="certificate-for">{{ t('results.recipient') }}</label>
      <select id="certificate-for" v-model="choice.recipients">
        <option v-for="who in recipients" :key="who" :value="who">{{ t(`results.recipients.${who}`) }}</option>
      </select>
      <label for="certificate-place">{{ t('results.placeOn') }}</label>
      <select id="certificate-place" v-model="choice.place">
        <option v-for="place in certificatePlaces" :key="place" :value="place">{{ t(`results.places.${place}`) }}</option>
        <option value="">{{ t('results.places.None') }}</option>
      </select>
    </template>
    <label class="check"><input v-model="choice.signatures" type="checkbox" />{{ t('results.signatures') }}</label>
    <label v-if="session?.logo" class="check"><input v-model="choice.logo" type="checkbox" />{{ t('results.withLogo') }}</label>
  </PdfDialog>
</template>

<style scoped>
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
</style>
