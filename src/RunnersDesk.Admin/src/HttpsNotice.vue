<script setup lang="ts">
/** Says why this server takes no password here and what helps (ADR 0049). */
import { useI18n } from 'vue-i18n'

const { t } = useI18n()

/** The browser does use HTTPS, so only the settings of the server can help. */
const isHidden = window.location.protocol === 'https:'
/** The same page over HTTPS, with everything behind the `#`. With a port in the address there is hardly HTTPS on the same one. */
const secure = !isHidden && !window.location.port ? window.location.href.replace(/^http:/, 'https:') : null
</script>

<template>
  <div class="stacked">
    <p>{{ t('https.lead') }}</p>
    <p v-if="isHidden">{{ t('https.hidden') }}</p>
    <template v-else>
      <p v-if="secure"><a :href="secure" class="button primary">{{ t('https.open') }}</a></p>
      <p :class="{ muted: secure }">{{ t(secure ? 'https.otherwise' : 'https.address') }}</p>
    </template>
  </div>
</template>
