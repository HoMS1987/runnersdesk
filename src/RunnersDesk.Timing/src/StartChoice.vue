<script setup lang="ts">
/**
 * Lets a helper with an Android phone choose between the browser and the app after scanning the QR code (ADR 0018).
 * It only lies above the page, which joins and works meanwhile, so choosing the browser is nothing more than closing it.
 */
import { nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { ANDROID_APP_URL } from './timing/androidApp'

defineProps<{
  /** Opens the app and hands the code over; null while that is not possible. */
  appLink: string | null
  /** The server has the app to install. */
  canInstall: boolean
  /** The button found no app on this phone. */
  appMissing: boolean
}>()

const emit = defineEmits<{
  /** The helper loads the app, so it will soon be there. */
  download: []
  /** The dialog has closed, by whatever way. */
  closed: []
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const heading = useTemplateRef('heading')
/** What the dialog shows; null while it is closed, so that the page has no hidden second button for the app. */
const step = ref<'choice' | 'install' | null>(null)

/**
 * Shows the choice or the steps, also if the dialog is open already.
 * @param next What to show.
 */
async function open(next: 'choice' | 'install'): Promise<void> {
  step.value = next
  if (!dialog.value?.open) dialog.value?.showModal()
  await nextTick()
  // The button that was pressed is gone, so the focus moves to the new content.
  heading.value?.focus()
}

/** Forgets the content and tells the page. */
function onClose(): void {
  step.value = null
  emit('closed')
}

/** Closes it; the page below is ready for the browser. */
function close(): void {
  dialog.value?.close()
}
defineExpose({ open, close })
</script>

<template>
  <dialog ref="dialog" class="choice" aria-labelledby="choice-title" @close="onClose">
    <template v-if="step">
      <h2 id="choice-title" ref="heading" tabindex="-1">{{ t(step === 'install' ? 'choice.installTitle' : 'choice.title') }}</h2>
      <p v-if="appMissing" role="status">{{ t('openApp.missing') }}</p>
      <ol v-if="step === 'install'">
        <li>
          <p>{{ t('choice.download') }}</p>
          <a class="button download" :href="ANDROID_APP_URL" download @click="emit('download')">{{ t('choice.downloadButton') }}</a>
        </li>
        <li><p>{{ t('choice.allow') }}</p></li>
        <!-- An app that has just been installed knows neither the server nor the code. -->
        <li>
          <p>{{ t(appLink ? 'choice.comeBack' : 'choice.scanAgain') }}</p>
          <a v-if="appLink" class="button open-app" :href="appLink">{{ t('openApp.button') }}</a>
        </li>
      </ol>
      <button type="button" class="in-browser" :class="{ primary: step === 'choice' }" @click="close">{{ t('choice.browser') }}</button>
      <template v-if="step === 'choice'">
        <p class="note">{{ t('choice.browserNote') }}</p>
        <template v-if="canInstall">
          <button type="button" class="install" @click="open('install')">{{ t('choice.install') }}</button>
          <p class="note">{{ t('choice.installNote') }}</p>
        </template>
        <template v-if="appLink && !appMissing">
          <a class="button open-app" :href="appLink">{{ t('openApp.button') }}</a>
          <p class="note">{{ t('choice.openNote') }}</p>
        </template>
      </template>
    </template>
  </dialog>
</template>

<style scoped>
dialog {
  box-sizing: border-box;
  width: min(480px, calc(100vw - 2rem));
  max-height: calc(100dvh - 2rem);
  /* From the top, so that the first button stays under the finger when further ones appear below it. */
  margin: 1rem auto auto;
  padding: 1.5rem;
  border: 1px solid var(--line);
  border-radius: 14px;
  background: var(--raised);
  color: var(--text);
  box-shadow: var(--shadow);
}
dialog::backdrop {
  background: rgb(8 10 16 / 50%);
}
h2 {
  margin: 0 0 1rem;
  font-size: 1.25rem;
}
h2:focus {
  outline: none;
}
p {
  margin: 0 0 0.75rem;
}
.note {
  margin: 0.375rem 0 1.25rem;
  color: var(--muted);
  font-size: 0.9375rem;
}
.note:last-child {
  margin-bottom: 0;
}
ol {
  margin: 0 0 1rem;
  padding-left: 1.25rem;
}
li {
  margin-bottom: 1rem;
}
/* Links and buttons look alike; which one it is only matters to the browser. */
button,
.button {
  display: block;
  box-sizing: border-box;
  width: 100%;
  min-height: 3rem;
  padding: 0.625rem 1rem;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--raised-button);
  color: inherit;
  font: inherit;
  font-weight: 600;
  text-align: center;
  text-decoration: none;
}
button.primary {
  border-color: var(--primary);
  background: var(--primary);
  color: var(--on-primary);
}
</style>
