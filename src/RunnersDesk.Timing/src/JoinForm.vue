<script setup lang="ts">
/** Form for joining by hand: the code, and in the Android app also the address of the server. */
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { normalizeServerAddress } from './timing/serverAddress'

const props = defineProps<{
  /** Address to start with, without the scheme; undefined in the browser, whose page comes from the server. */
  address?: string
  /** True after the server refused the last code. */
  wrongCode: boolean
  /** Text above the fields. */
  explanation: string
  /** Puts the cursor into the first field, for a form the helper asked for. */
  focus?: boolean
}>()

const emit = defineEmits<{
  /** Address (null in the browser) and code; in the app the code may be empty if only the address changes. */
  join: [server: string | null, code: string]
}>()

const { t } = useI18n()

/** Shown in the empty address field and in the error message. */
const exampleAddress = '192.168.1.20:5080'
const addressInput = ref(props.address ?? '')
const codeInput = ref('')
/** True after the helper entered something that is not an address. */
const addressError = ref(false)
const addressField = ref<HTMLInputElement>()

onMounted(() => {
  if (props.focus) addressField.value?.focus()
})

/** Checks the address and passes on what was typed. */
function submit(): void {
  const code = codeInput.value.trim()
  if (props.address === undefined) {
    if (code) emit('join', null, code)
    return
  }
  const server = normalizeServerAddress(addressInput.value)
  addressError.value = server === null
  if (server !== null) emit('join', server, code)
}
</script>

<template>
  <form class="join" @submit.prevent="submit">
    <p v-if="wrongCode" role="alert">{{ t('join.wrongCode') }}</p>
    <p>{{ explanation }}</p>
    <template v-if="address !== undefined">
      <label for="server-address">{{ t('server.label') }}</label>
      <input
        id="server-address"
        ref="addressField"
        v-model="addressInput"
        type="text"
        inputmode="url"
        autocomplete="off"
        autocapitalize="off"
        spellcheck="false"
        :placeholder="exampleAddress"
      />
      <p v-if="addressError" role="alert">{{ t('server.invalid', { example: exampleAddress }) }}</p>
    </template>
    <label for="join-code">{{ t('join.label') }}</label>
    <input
      id="join-code"
      v-model="codeInput"
      type="text"
      autocomplete="off"
      autocapitalize="characters"
      spellcheck="false"
    />
    <button type="submit">{{ t('join.submit') }}</button>
  </form>
</template>

<style scoped>
.join {
  padding: 0.75rem 1rem;
  border: 1px solid currentColor;
  border-radius: 0.5rem;
}

.join p {
  margin: 0 0 0.5rem;
}

.join input {
  box-sizing: border-box;
  display: block;
  width: 100%;
  min-height: 2.75rem;
  margin: 0.25rem 0 0.5rem;
  font-size: 1.25rem;
}

.join button {
  min-height: 2.75rem;
  padding: 0 1rem;
}
</style>
