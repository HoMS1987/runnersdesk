<script setup lang="ts">
/** What the tasks allow, for the help of the page "Benutzer" (design "Anmeldung", "Aufgaben"). */
import { useI18n } from 'vue-i18n'

const { t } = useI18n()
/** The tasks, and first what works without any. */
const tasks = ['none', 'Registration', 'Results', 'Administration'] as const
</script>

<template>
  <dl>
    <template v-for="task in tasks" :key="task">
      <dt>{{ t(task === 'none' ? 'users.withoutUser' : `tasks.${task}`) }}</dt>
      <dd>{{ t(`taskHelp.${task}.may`) }} <span class="muted">{{ t(`taskHelp.${task}.sees`) }}</span></dd>
    </template>
  </dl>
</template>

<style scoped>
dl {
  margin: 0 0 1rem;
}
dt {
  font-weight: 650;
}
dd {
  margin: 0 0 0.625rem;
}
</style>
