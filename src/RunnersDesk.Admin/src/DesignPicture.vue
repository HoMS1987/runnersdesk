<script setup lang="ts">
/** A small picture of a design for the list. It only decorates; the words next to it say the same. */
import { ref } from 'vue'
import { useBackground } from './background'
import CertificateSheet from './CertificateSheet.vue'
import { designsAddress, type CertificateDesign, type SampleValues } from './certificates'
import { logoAddress } from './logo'
import { useSession } from './session'

const { id } = defineProps<{
  /** The design. */
  id: string
  /** What the placeholders stand for. */
  values: SampleValues
}>()
const { session } = useSession()
const design = ref<CertificateDesign | null>(null)
// Twice as many pixels as it is wide, for sharp screens.
const { picture } = useBackground(() => design.value, 160)

// Without it only the picture is missing.
void fetch(`${designsAddress}/${id}`)
  .then(async (response) => {
    if (response.ok) design.value = (await response.json()) as CertificateDesign
  })
  .catch(() => undefined)
</script>

<template>
  <span class="small">
    <CertificateSheet v-if="design" :template="design.template" :values="values" :background="picture" :logo="session?.logo ? logoAddress(session.logo) : null" />
  </span>
</template>

<style scoped>
.small {
  flex: none;
  align-self: center;
  width: 5rem;
  border: 1px solid var(--line);
}
</style>
