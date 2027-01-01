<script setup lang="ts">
/** Replacing the key for the emergency, for example because somebody who knows it has left the club. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import RecoveryKeyForm from '../RecoveryKeyForm.vue'
import StatusMessage from '../StatusMessage.vue'

const { t } = useI18n()
/** Only after a click: a key on the screen is not for everybody who walks by. */
const isOpen = ref(false)
const message = ref('')
const form = useTemplateRef('form')

function start(): void {
  message.value = ''
  isOpen.value = true
}

function onConfirmed(): void {
  isOpen.value = false
  message.value = t('recovery.replaced')
}
</script>

<template>
  <h1>{{ t('pages.recovery.title') }}</h1>
  <p class="muted lead">{{ t('recovery.lead') }}</p>
  <template v-if="!isOpen">
    <p>{{ t('recovery.when') }}</p>
    <button type="button" class="primary" @click="start">{{ t('recovery.create') }}</button>
  </template>
  <div v-else class="narrow">
    <p>{{ t('recovery.untilConfirmed') }}</p>
    <RecoveryKeyForm ref="form" replacing @confirmed="onConfirmed" @outdated="form?.load()" />
  </div>
  <!-- It asks for something: the earlier sheets have to go. -->
  <StatusMessage v-model="message" stays />
</template>

<style scoped>
/* As wide as the card of the first start, so that the lines of the key do not break differently. */
.narrow {
  max-width: 30rem;
}
</style>
