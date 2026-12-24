<script setup lang="ts">
/** The phones that may send times: what they are called, when they were last heard of, renaming and disconnecting. */
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { usePhoneLabel, type DeviceView } from './phones'

/** Component props. */
const props = defineProps<{
  /** All known phones, a new array with every answer of the server. */
  devices: DeviceView[]
  /** Server clock at that answer; the clock of this computer can differ from it. */
  now: number
}>()

/** Component events. */
const emit = defineEmits<{
  /** Something was changed on the server, so the list should be loaded again. */
  changed: []
}>()

const { t } = useI18n()
const label = usePhoneLabel()

/** Longest name the server takes. */
const nameMaxLength = 40
/** How often the time since the last contact is brought up to date. */
const ageIntervalMs = 10_000

const connected = computed(() => props.devices.filter((device) => device.connected))

/** Clock of this page when the list arrived, and now; the difference ages the last contact of a phone that went silent. */
const loadedAt = ref(0)
const pageNow = ref(0)
watch(() => props.devices, () => (loadedAt.value = pageNow.value = Date.now()), { immediate: true })
let ageTimer: ReturnType<typeof setInterval> | undefined
onMounted(() => (ageTimer = setInterval(() => (pageNow.value = Date.now()), ageIntervalMs)))
onUnmounted(() => clearInterval(ageTimer))

/** What went wrong with the last action. */
const problem = ref<'' | 'disconnectFailed' | 'renameFailed' | 'nameTaken'>('')
/** Number of the phone whose name is being changed. */
const editing = ref<number | null>(null)
/** Text in the field for the name. */
const nameInput = ref('')
/** Puts the cursor into the field and marks the old name, so that typing replaces it. */
const vSelect = {
  mounted(input: HTMLInputElement) {
    input.focus()
    input.select()
  },
}

/** How long ago the phone was last heard of. A connected phone reports every 10 s, so minutes mean it is out of reach. */
function lastContact(device: DeviceView): string {
  const minutes = Math.floor((props.now - device.lastContactAt + (pageNow.value - loadedAt.value)) / 60_000)
  if (minutes < 1) return t('phones.justNow')
  return minutes < 60 ? t('phones.minutesAgo', { count: minutes }) : t('phones.hoursAgo', { count: Math.floor(minutes / 60) })
}

/** Ends the access of a phone after asking, because a wrong click would stop its times until it scans again. */
async function disconnect(device: DeviceView): Promise<void> {
  if (!window.confirm(t('phones.confirm', { device: label(device) }))) return
  problem.value = ''
  try {
    const response = await fetch(`/api/timing/phones/${device.deviceId}`, { method: 'DELETE' })
    // 404: somebody else was faster, and the phone is disconnected as wanted.
    if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`)
    emit('changed')
  } catch {
    problem.value = 'disconnectFailed'
  }
}

/** Opens the field for the name. */
function startRenaming(device: DeviceView): void {
  problem.value = ''
  nameInput.value = label(device)
  editing.value = device.number
}

/** Saves the name; an empty one, or the one the number gives anyway, brings the number back. */
async function rename(number: number): Promise<void> {
  const name = nameInput.value.trim()
  const same = (other: string) => other.toLowerCase() === name.toLowerCase()
  // Compared with what is shown, also for disconnected phones, because their times are still in the list.
  if (name && props.devices.some((device) => device.number !== number && same(label(device)))) {
    problem.value = 'nameTaken'
    return
  }
  problem.value = ''
  try {
    const response = await fetch(`/api/timing/phones/${number}/name`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name: same(t('phones.numbered', { number })) ? '' : name }),
    })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    editing.value = null
    emit('changed')
  } catch {
    problem.value = 'renameFailed'
  }
}
</script>

<template>
  <section>
    <h2>{{ t('phones.heading') }}</h2>
    <p v-if="problem" role="alert">{{ t(`phones.${problem}`) }}</p>
    <ul v-if="connected.length" class="phones">
      <li v-for="device in connected" :key="device.deviceId">
        <form v-if="device.number !== null && editing === device.number" @submit.prevent="rename(device.number)" @keydown.esc="editing = null">
          <input
            v-model="nameInput"
            v-select
            type="text"
            autocomplete="off"
            :maxlength="nameMaxLength"
            :aria-label="t('phones.nameLabel')"
            :placeholder="t('phones.nameExample')"
          />
          <button type="submit">{{ t('phones.save') }}</button>
          <button type="button" class="cancel" @click="editing = null">{{ t('phones.cancel') }}</button>
          <small>{{ t('phones.nameHint') }}</small>
        </form>
        <template v-else>
          <strong>{{ label(device) }}</strong>
          {{ t('phones.details', { kind: t(`phones.kinds.${device.kind}`), taps: t('live.taps', device.tapCount), contact: lastContact(device) }) }}
          <button v-if="device.number !== null" type="button" class="rename" @click="startRenaming(device)">{{ t('phones.rename') }}</button>
          <button type="button" class="disconnect" @click="disconnect(device)">{{ t('phones.disconnect') }}</button>
        </template>
      </li>
    </ul>
    <p v-else>{{ t('phones.none') }}</p>
  </section>
</template>

<style scoped>
section {
  padding: 1rem;
}
li {
  margin-bottom: 0.5rem;
}
button {
  margin-left: 0.5rem;
}
small {
  display: block;
}
</style>
