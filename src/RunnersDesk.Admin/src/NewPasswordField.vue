<script setup lang="ts">
/** The field for a new password, with its strength and a tip, wherever somebody chooses one. Belongs into a `stacked` form. */
import { computed, onMounted, ref, shallowRef, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { useSession, type CharacterKind } from './session'
import type { rate } from './strength'

/** The password as typed. */
const password = defineModel<string>({ required: true })
const props = defineProps<{
  /** Names of the person and the club, which others would try first. */
  names: string[]
  /** Text above the field, if it is not just "Passwort". */
  label?: string
  /** Puts the cursor into the field. */
  focus?: boolean
}>()

const { t } = useI18n()
const { session } = useSession()

/** Seeing it saves typing it twice. */
const visible = ref(true)

/** Rates the password; loaded after the page is there, because it brings a list. Without it the page works as well. */
const rating = shallowRef<typeof rate | null>(null)
const field = useTemplateRef('field')
onMounted(async () => {
  if (props.focus) field.value?.focus()
  try {
    rating.value = (await import('./strength')).rate
  } catch {
    // Only the display is missing; the server checks the password anyway.
  }
})

const minimum = computed(() => session.value?.minimumPasswordLength ?? 0)
/** Counted like the server: a character outside the basic plane counts once. */
const tooShort = computed(() => [...password.value.normalize('NFC')].length < minimum.value)
/** How to find each kind of character; the server counts the same way (PasswordRules.cs). A space is a special character. */
const patterns: Record<CharacterKind, RegExp> = { Capital: /\p{Lu}/u, Small: /\p{Ll}/u, Digit: /\p{Nd}/u, Special: /[^\p{L}\p{Nd}]/u }
/** What the club requires, and whether it is there already. */
const required = computed(() =>
  (session.value?.requiredCharacters ?? []).map((kind) => ({ kind, met: patterns[kind].test(password.value.normalize('NFC')) })),
)
/** 1 to 4 bars, 0 while nothing is typed; a password that is too short never gets more than one. */
const bars = computed(() => {
  if (!password.value || !rating.value) return 0
  return tooShort.value ? 1 : Math.max(1, rating.value(password.value, props.names))
})
const strengths = ['', 'weak', 'medium', 'good', 'veryGood'] as const
</script>

<template>
  <label for="new-password">{{ label ?? t('signIn.password') }}</label>
  <div class="field">
    <input
      id="new-password"
      ref="field"
      v-model="password"
      :type="visible ? 'text' : 'password'"
      name="new-password"
      autocomplete="new-password"
      autocapitalize="off"
      spellcheck="false"
      :aria-describedby="required.length ? 'password-hint password-required' : 'password-hint'"
      required
    />
    <button type="button" class="quiet" @click="visible = !visible">{{ t(visible ? 'password.hide' : 'password.show') }}</button>
  </div>
  <div class="meter" aria-hidden="true"><i v-for="bar in 4" :key="bar" :class="{ on: bar <= bars }" /></div>
  <p id="password-hint" class="hint">
    <strong v-if="bars">{{ t(tooShort ? 'password.tooShort' : `password.strength.${strengths[bars]}`) }}</strong> {{ t('password.tip', { minimum }) }}
  </p>
  <template v-if="required.length">
    <p id="password-required" class="hint">{{ t('password.required') }}</p>
    <ul class="hint">
      <li v-for="{ kind, met } in required" :key="kind" :class="{ met }">
        <AppIcon :name="met ? 'done' : 'missing'" :size="16" />{{ t(`password.kind.${kind}`) }} <span class="hidden">{{ t(met ? 'password.met' : 'password.unmet') }}</span>
      </li>
    </ul>
  </template>
</template>

<style scoped>
.field {
  display: flex;
  gap: 0.5rem;
}
.meter {
  display: flex;
  gap: 4px;
  margin-top: 0.5rem;
}
.meter i {
  flex: 1;
  height: 6px;
  border-radius: 3px;
  background: var(--line);
}
.meter .on {
  background: var(--primary);
}
ul {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem 1rem;
  padding: 0;
  list-style: none;
}
li {
  position: relative;
  display: flex;
  align-items: center;
  gap: 0.25rem;
}
.met {
  color: var(--text);
  font-weight: 600;
}
</style>
