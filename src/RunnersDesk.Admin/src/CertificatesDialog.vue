<script setup lang="ts">
/** Asks who gets a certificate, with which design and what it names (A-64, A-65). In a race without scoring everybody gets one for having taken part. */
import { computed, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { designsAddress, type DesignSummary } from './certificates'
import { useEvent } from './events'
import FileDialog from './FileDialog.vue'
import { certificatePlaces, recipients } from './results'
import { send, useSession } from './session'

const props = defineProps<{
  /** Address of the race. */
  base: string
  /** Name of the race. */
  race: string
  /** Nobody gets a place in this race. */
  withoutScoring: boolean
  /** The design of its last certificates; null for the one of RunnersDesk. */
  design: string | null
  /** Something to know before; empty for nothing. */
  hint: string
}>()

const { t, locale } = useI18n()
const { event, reload } = useEvent()
const { session } = useSession()
const dialog = useTemplateRef('dialog')
const title = computed(() => t('results.certificatesOf', { race: props.race }))
/** The designs of the club. Without one, nobody has to choose. */
const designs = ref<DesignSummary[]>([])
/** They could not be loaded, so only the certificate of RunnersDesk is left. */
const failed = ref(false)
const choice = reactive({
  /** Id of a design of the club; empty for the one of RunnersDesk. */
  design: '',
  recipients: 'Everybody' as (typeof recipients)[number],
  /** Empty for a certificate without place and time. */
  place: 'AgeClass' as (typeof certificatePlaces)[number] | '',
  signatures: false,
  /** Off for paper that already has one. */
  logo: true,
})

/** The chosen design of the club; undefined for the one of RunnersDesk. */
const own = computed(() => designs.value.find((one) => one.id === choice.design))
/** Somebody has to choose which place the certificate names. */
const asksForPlace = computed(() => !props.withoutScoring && (!own.value || own.value.namesPlace))

const address = computed(() => {
  const query = new URLSearchParams({
    recipients: choice.recipients,
    signatures: String(choice.signatures),
    language: locale.value,
  })
  if (own.value) query.set('design', own.value.id)
  else if (session.value?.logo) query.set('logo', String(choice.logo))
  // Without a place the server leaves out the time as well, but a design without a place can still name the time.
  const place = own.value && !asksForPlace.value ? 'Overall' : choice.place
  if (place) query.set('place', place)
  return `${props.base}/certificates.pdf?${query}`
})

/** Opens the dialog with the design this race had last. */
async function open(): Promise<void> {
  failed.value = false
  try {
    const response = await fetch(designsAddress)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    designs.value = (await response.json()) as DesignSummary[]
  } catch {
    designs.value = []
    failed.value = true
  }
  // Somebody may have deleted it meanwhile.
  choice.design = designs.value.some((one) => one.id === props.design) ? props.design! : ''
  dialog.value?.open()
}
defineExpose({ open })

/** Remembers the design for the next certificates of this race. */
async function remember(): Promise<void> {
  const chosen = own.value?.id ?? null
  if (failed.value || chosen === props.design) return
  // The certificates are there. If this fails, somebody only has to choose again next time.
  const response = await send('PUT', `${props.base}/certificate-design`, { id: chosen }).catch(() => null)
  if (response?.ok) await reload()
}
</script>

<template>
  <FileDialog ref="dialog" :title="title" :file="`${event?.name}, ${title}`" :address="address" :hint="hint" @created="remember">
    <p v-if="failed" role="alert">{{ t('results.designsFailed') }}</p>
    <template v-if="designs.length">
      <label for="certificate-design">{{ t('results.design') }}</label>
      <select id="certificate-design" v-model="choice.design" aria-describedby="certificate-design-hint">
        <option v-for="one in designs" :key="one.id" :value="one.id">{{ one.name }}</option>
        <option value="">{{ t('certificates.builtIn') }}</option>
      </select>
      <p id="certificate-design-hint" class="hint">{{ t('results.designRemembered') }}</p>
    </template>
    <p v-if="withoutScoring">{{ t(own ? 'results.ownForEverybody' : 'results.forEverybody') }}</p>
    <template v-else>
      <label for="certificate-for">{{ t('results.recipient') }}</label>
      <select id="certificate-for" v-model="choice.recipients">
        <option v-for="who in recipients" :key="who" :value="who">{{ t(`results.recipients.${who}`) }}</option>
      </select>
      <template v-if="asksForPlace">
        <label for="certificate-place">{{ t('results.placeOn') }}</label>
        <select id="certificate-place" v-model="choice.place">
          <option v-for="place in certificatePlaces" :key="place" :value="place">{{ t(`results.places.${place}`) }}</option>
          <option value="">{{ t('results.places.None') }}</option>
        </select>
      </template>
      <p v-else>{{ t('results.noPlace') }}</p>
    </template>
    <!-- A design of the club has its own lines and its own place for the logo. -->
    <template v-if="!own">
      <label class="check"><input v-model="choice.signatures" type="checkbox" />{{ t('results.signatures') }}</label>
      <label v-if="session?.logo" class="check"><input v-model="choice.logo" type="checkbox" />{{ t('results.withLogo') }}</label>
    </template>
  </FileDialog>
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
