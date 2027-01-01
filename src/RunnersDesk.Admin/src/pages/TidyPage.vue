<script setup lang="ts">
/** Whoever has not taken part for some years: the club goes through the list and deletes their data (A-87, ADR 0019). */
import { computed, onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import DataTable from '../DataTable.vue'
import { byOrder, loadKeeping, type RunnerSummary } from '../runners'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t, n, locale } = useI18n()

/** Those the club is asked about, by name; null until the server has answered. */
const due = ref<RunnerSummary[] | null>(null)
/** After how many years without a race the club is asked. */
const years = ref(0)
const loadFailed = ref(false)
/** Set on unmount so a late answer changes nothing. */
let disposed = false
onUnmounted(() => (disposed = true))

/** Loads the list. */
async function load(): Promise<void> {
  loadFailed.value = false
  try {
    const [response, keeping] = await Promise.all([fetch('/api/runners'), loadKeeping()])
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const everybody = (await response.json()) as RunnerSummary[]
    if (disposed) return
    years.value = keeping.years
    due.value = everybody.filter((runner) => runner.due).sort(byOrder('name', locale.value))
  } catch {
    if (!disposed) loadFailed.value = true
  }
}
onMounted(load)

/** The ids of those the club keeps. Nobody at first: most of them will not come back. */
const kept = ref(new Set<string>())
const toDelete = computed(() => (due.value ?? []).filter((runner) => !kept.value.has(runner.id)))
/** Keeps somebody or takes that back. */
function toggle(id: string): void {
  if (!kept.value.delete(id)) kept.value.add(id)
}

const dialog = useTemplateRef('dialog')
const busy = ref(false)
const failed = ref(false)
const message = ref('')

/** Asks before anything is deleted. If everybody is kept, there is nothing to ask. */
async function confirm(): Promise<void> {
  failed.value = false
  message.value = ''
  if (toDelete.value.length) dialog.value?.showModal()
  else await tidy()
}

/** Deletes the data of the chosen people and remembers that the club keeps the others. */
async function tidy(): Promise<void> {
  if (busy.value) return
  busy.value = true
  failed.value = false
  const body = {
    delete: toDelete.value.map((runner) => runner.id),
    keep: [...kept.value],
  }
  try {
    const response = await send('POST', '/api/runners/tidy', body)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const { deleted } = (await response.json()) as { deleted: number }
    const done = deleted ? t('runners.tidy.done', { count: n(deleted) }, deleted) : ''
    const others = body.keep.length ? t('runners.tidy.others') : ''
    message.value = [done, others].filter(Boolean).join(' ')
    dialog.value?.close()
    await load()
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.tidy.title') }}</h1>
      <p v-if="due?.length" class="muted lead">{{ t('runners.tidy.lead', { since: t('runners.tidy.since', years) }) }}</p>
    </div>
    <div class="buttons">
      <RouterLink to="/runners" class="button">{{ t('runners.toList') }}</RouterLink>
      <button v-if="due?.length" type="button" class="primary" :aria-haspopup="toDelete.length ? 'dialog' : undefined" :disabled="busy" @click="confirm">
        {{ toDelete.length ? t('runners.tidy.delete', { count: n(toDelete.length) }, toDelete.length) : t('runners.tidy.keepAll') }}
      </button>
    </div>
  </div>
  <template v-if="loadFailed">
    <p role="alert">{{ t('runners.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('events.retry') }}</button>
  </template>
  <p v-else-if="due && !due.length">{{ t('runners.tidy.nobody') }}</p>
  <template v-else-if="due">
    <!-- With the dialog open the message stands there. -->
    <p v-if="failed && !toDelete.length" role="alert">{{ t('runners.tidy.failed') }}</p>
    <p>{{ t('runners.tidy.hint') }}</p>
    <DataTable
      :label="t('pages.tidy.title')"
      :rows="due"
      :columns="[
        { key: 'delete', label: t('runners.delete.open') },
        { key: 'name', label: t('prepare.name') },
        { key: 'year', label: t('registrations.columns.year'), right: true },
        { key: 'club', label: t('registrations.columns.club') },
        { key: 'last', label: t('runners.last') },
      ]"
    >
      <template #delete="{ row }">
        <label class="choice">
          <input type="checkbox" :checked="!kept.has(row.id)" @change="toggle(row.id)" />
          <span class="hidden">{{ t('runners.delete.title', { name: `${row.firstName} ${row.lastName}` }) }}</span>
        </label>
      </template>
      <template #name="{ row }">
        <RouterLink :to="`/runners/${row.id}`" class="open">{{ row.lastName }}, {{ row.firstName }}</RouterLink>
      </template>
      <template #year="{ row }">{{ row.birthYear }}</template>
      <template #club="{ row }">{{ row.club ?? row.town }}</template>
      <template #last="{ row }">{{ row.lastEvent }}</template>
    </DataTable>
    <dialog ref="dialog" aria-labelledby="tidy-title">
      <h2 id="tidy-title">{{ t('runners.tidy.title', { count: n(toDelete.length) }, toDelete.length) }}</h2>
      <p v-if="failed" role="alert">{{ t('runners.tidy.failed') }}</p>
      <p>{{ t('runners.tidy.effect') }}</p>
      <p class="note">{{ t('runners.tidy.final') }}</p>
      <div class="form-actions">
        <button type="button" class="primary" :disabled="busy" @click="tidy">{{ t('runners.delete.confirm') }}</button>
        <!-- Has the focus first, so that Enter by habit changes nothing. -->
        <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </dialog>
  </template>
  <StatusMessage v-model="message" />
</template>

<style scoped>
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
/* As large as a button, because a tick is easily missed on a tablet. */
.choice {
  position: relative;
  display: inline-flex;
  align-items: center;
  min-width: 44px;
  min-height: 44px;
}
.choice input {
  width: 1.375rem;
  min-height: 1.375rem;
  margin: 0;
}
.open {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  font-weight: 650;
  overflow-wrap: anywhere;
}
</style>
