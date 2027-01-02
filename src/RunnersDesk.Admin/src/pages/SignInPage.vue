<script setup lang="ts">
/** The only page for a browser nobody has signed in on. */
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import EntryCard from '../EntryCard.vue'
import { useSession } from '../session'
import SignInForm from '../SignInForm.vue'

const { t } = useI18n()
const { session } = useSession()
/** The password is too short for this server and has to be replaced first. */
const isReplacing = ref(false)
</script>

<template>
  <EntryCard>
    <h1>{{ t(isReplacing ? 'signIn.replacing.title' : 'pages.signIn.title') }}</h1>
    <p class="muted lead">{{ session?.club }}</p>
    <SignInForm v-model:replacing="isReplacing" />
    <p class="hint later">{{ t('signIn.phones') }}</p>
  </EntryCard>
</template>

<style scoped>
.later {
  margin-top: 1.5rem;
}
</style>
