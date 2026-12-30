<script setup lang="ts">
/** The devices that may send times: what they are called, when they were last heard of, renaming and disconnecting. */
import { computed, nextTick, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { mergeByNumber, useDeviceLabel, type DeviceView } from './devices'
import { useSession } from './session'

/** Component props. */
const props = defineProps<{
  /** All known devices, a new array with every answer of the server. */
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
const label = useDeviceLabel()
const { can } = useSession()

/** Longest name the server takes. */
const nameMaxLength = 40
/** How often the time since the last contact is brought up to date. */
const ageIntervalMs = 10_000

const connected = computed(() => mergeByNumber(props.devices).filter((device) => device.connected))

/** Clock of this page when the list arrived, and now; the difference ages the last contact of a device that went silent. */
const loadedAt = ref(0)
const pageNow = ref(0)
watch(() => props.devices, () => (loadedAt.value = pageNow.value = Date.now()), { immediate: true })
let ageTimer: ReturnType<typeof setInterval> | undefined
onMounted(() => (ageTimer = setInterval(() => (pageNow.value = Date.now()), ageIntervalMs)))
onUnmounted(() => clearInterval(ageTimer))

/** What went wrong with the last action. */
const problem = ref<'' | 'disconnectFailed' | 'renameFailed' | 'nameTaken'>('')
/** Number of the device whose name is being changed. */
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

const list = useTemplateRef('list')
const heading = useTemplateRef('heading')

/** Closes the field and gives the focus back to the button that opened it; otherwise it would be lost with the field. */
async function stopRenaming(): Promise<void> {
  const number = editing.value
  editing.value = null
  await nextTick()
  list.value?.querySelector<HTMLElement>(`[data-rename="${number}"]`)?.focus()
}

/** How long ago the device was last heard of. A connected device reports every 10 s, so minutes mean it is out of reach. */
function lastContact(device: DeviceView): string {
  const minutes = Math.floor((props.now - device.lastContactAt + (pageNow.value - loadedAt.value)) / 60_000)
  if (minutes < 1) return t('devices.justNow')
  return minutes < 60 ? t('devices.minutesAgo', { count: minutes }) : t('devices.hoursAgo', { count: Math.floor(minutes / 60) })
}

/** Ends the access of a device after asking, because a wrong click would stop its times until it scans again. */
async function disconnect(device: DeviceView): Promise<void> {
  if (!window.confirm(t('devices.confirm', { device: label(device) }))) return
  problem.value = ''
  try {
    const response = await fetch(`/api/timing/devices/${device.deviceId}`, { method: 'DELETE' })
    // 404: somebody else was faster, and the device is disconnected as wanted.
    if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`)
    // The row and its buttons are about to go.
    heading.value?.focus()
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
  // Compared with what is shown, also for disconnected devices, because their times are still in the list.
  if (name && props.devices.some((device) => device.number !== number && same(label(device)))) {
    problem.value = 'nameTaken'
    return
  }
  problem.value = ''
  try {
    const response = await fetch(`/api/timing/devices/${number}/name`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name: same(t('devices.numbered', { number })) ? '' : name }),
    })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    await stopRenaming()
    emit('changed')
  } catch {
    problem.value = 'renameFailed'
  }
}
</script>

<template>
  <section>
    <h2 ref="heading" tabindex="-1">{{ t('devices.heading') }}</h2>
    <p v-if="problem" role="alert">{{ t(`devices.${problem}`) }}</p>
    <ul v-if="connected.length" ref="list" class="devices">
      <li v-for="device in connected" :key="device.number ?? device.deviceId">
        <form v-if="can('ManageDevices') && device.number !== null && editing === device.number" @submit.prevent="rename(device.number)" @keydown.esc="stopRenaming">
          <input
            v-model="nameInput"
            v-select
            type="text"
            autocomplete="off"
            :maxlength="nameMaxLength"
            :aria-label="t('devices.nameLabel')"
            :placeholder="t('devices.nameExample')"
          />
          <button type="submit">{{ t('devices.save') }}</button>
          <button type="button" class="cancel" @click="stopRenaming">{{ t('devices.cancel') }}</button>
          <small>{{ t('devices.nameHint') }}</small>
        </form>
        <template v-else>
          <strong>{{ label(device) }}</strong>
          {{ t('devices.details', { kind: t(`devices.kinds.${device.kind}`), taps: t('live.taps', device.tapCount), contact: lastContact(device) }) }}
          <button v-if="can('ManageDevices') && device.number !== null" type="button" class="rename" :data-rename="device.number" :aria-label="t('devices.renameOne', { device: label(device) })" @click="startRenaming(device)">{{ t('devices.rename') }}</button>
          <button v-if="can('ManageDevices')" type="button" class="disconnect" :aria-label="t('devices.disconnectOne', { device: label(device) })" @click="disconnect(device)">{{ t('devices.disconnect') }}</button>
        </template>
      </li>
    </ul>
    <p v-else>{{ t('devices.none') }}</p>
  </section>
</template>

<style scoped>
h2 {
  margin-top: 0;
}
/* It gets the focus only from the script. */
h2:focus {
  outline: none;
}
ul {
  margin: 0;
  padding: 0;
  list-style: none;
}
li {
  display: flow-root;
  padding: 0.5rem 0;
  border-bottom: 1px solid var(--line);
}
button {
  margin-left: 0.5rem;
}
small {
  display: block;
  color: var(--muted);
}
</style>
