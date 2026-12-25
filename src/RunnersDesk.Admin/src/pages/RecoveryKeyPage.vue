<script setup lang="ts">
/** The second step of setting up the club, also after the key was used: printing the key for the emergency. */
import { useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import EntryCard from '../EntryCard.vue'
import RecoveryKeyForm from '../RecoveryKeyForm.vue'
import { useSession } from '../session'

const { t } = useI18n()
const { session } = useSession()
const form = useTemplateRef('form')

/** Somebody else may have confirmed another key; then this page goes away by itself. */
function onOutdated(): void {
  if (session.value?.needsRecoveryKey) void form.value?.load()
}
</script>

<template>
  <EntryCard :step="t('setup.step', { step: 2 })">
    <h1>{{ t('pages.recovery.title') }}</h1>
    <p class="muted lead">{{ t('recovery.lead') }}</p>
    <RecoveryKeyForm ref="form" @outdated="onOutdated" />
  </EntryCard>
</template>
