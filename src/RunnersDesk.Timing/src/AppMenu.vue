<script setup lang="ts">
/**
 * The menu "☰" for what is needed rarely, as in the admin interface (docs/oberflaeche.md, "Aufbau"). It lies above the page, so it
 * never moves the button for the times. A dialog and no popover, because older iPhones know only the dialog.
 */
import { useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { closeOnBackdrop } from './dialogs'

const emit = defineEmits<{
  /** Somebody wants to see the log. */
  log: []
  /** Somebody wants to know about the program. */
  about: []
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')

/** Closes the menu first: that gives the focus back to its button, where the next dialog returns it to in the end. */
function openLog(): void {
  dialog.value?.close()
  emit('log')
}

/** Like {@link openLog}. */
function openAbout(): void {
  dialog.value?.close()
  emit('about')
}
</script>

<template>
  <button type="button" class="open-menu" :aria-label="t('menu.title')" aria-haspopup="dialog" @click="dialog?.showModal()"><AppIcon name="menu" /></button>
  <dialog ref="dialog" class="menu" closedby="any" :aria-label="t('menu.title')" @click="closeOnBackdrop">
    <button type="button" class="open-log" aria-haspopup="dialog" @click="openLog"><AppIcon name="document" :size="20" />{{ t('log.open') }}</button>
    <button type="button" class="open-about" aria-haspopup="dialog" @click="openAbout"><AppIcon name="info" :size="20" />{{ t('about.title') }}</button>
    <!-- A finger closes the menu next to it; a screen reader needs something to press. -->
    <button type="button" class="close-menu" @click="dialog?.close()"><AppIcon name="close" :size="20" />{{ t('menu.close') }}</button>
  </dialog>
</template>

<style scoped>
.open-menu {
  display: grid;
  flex: none;
  place-items: center;
  width: 44px;
  height: 44px;
  padding: 0;
  border: 0;
  border-radius: 8px;
  background: var(--surface);
  color: var(--text);
}
/* At the top right, where its button is. */
.menu {
  box-sizing: border-box;
  width: min(20rem, calc(100vw - 2rem));
  margin: 1rem 1rem auto auto;
  padding: 0.5rem;
  border: 1px solid var(--line);
  border-radius: 12px;
  background: var(--raised);
  color: var(--text);
  box-shadow: var(--shadow);
}
.menu button {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  width: 100%;
  min-height: 48px;
  padding: 0 0.75rem;
  border: 0;
  border-radius: 8px;
  background: none;
  color: var(--text);
  font: inherit;
  text-align: left;
}
</style>
