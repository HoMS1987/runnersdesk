<script setup lang="ts">
/** A small result list with invented people, to show what logo and colour look like on paper. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { darkInk, isReadableOnPaper, textOn } from './colors'

const props = defineProps<{
  /** Name of the club. */
  club: string
  /** Main colour such as `#1E6B3A`. */
  color: string
  /** Address of the logo; null without one. */
  logo: string | null
}>()

const { t, d } = useI18n()
/** A colour that is too light for text stays in the head of the table only. */
const ink = computed(() => (isReadableOnPaper(props.color) ? props.color : darkInk))
const rows = computed(() => [
  { place: 1, name: 'Jonas Beispiel', club: props.club, time: '38:02' },
  { place: 2, name: 'Anna Muster', club: props.club, time: '45:12' },
  { place: 3, name: 'Ben Probe', club: 'Lauftreff Beispielsee', time: '46:30' },
])
</script>

<template>
  <section :aria-label="t('club.preview')">
    <p class="muted">{{ t('club.previewTitle') }}</p>
    <div class="paper">
      <div class="head">
        <img v-if="logo" :src="logo" alt="" />
        <div class="title">
          <strong :style="{ color: ink }">{{ t('club.example.event') }}</strong>
          <span>{{ t('results.kinds.Overall') }}</span>
        </div>
        <div class="race">
          <strong>{{ t('club.example.race') }}</strong>
          <span>{{ d(new Date(2027, 9, 9), 'date') }}</span>
        </div>
      </div>
      <table>
        <thead>
          <tr :style="{ background: color, color: textOn(color) }">
            <th class="number">{{ t('results.column.Place') }}</th>
            <th>{{ t('results.column.Name') }}</th>
            <th>{{ t('results.column.Club') }}</th>
            <th class="number">{{ t('results.column.Time') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in rows" :key="row.place">
            <td class="number">{{ row.place }}.</td>
            <td>{{ row.name }}</td>
            <td>{{ row.club }}</td>
            <td class="number"><strong>{{ row.time }}</strong></td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="muted">{{ t('club.previewHint') }}</p>
  </section>
</template>

<style scoped>
section > p {
  margin: 0 0 0.5rem;
}
/* Paper is white in the dark design as well, so the colours are fixed here. */
.paper {
  margin-bottom: 0.5rem;
  padding: 1rem;
  border: 1px solid #d5d9e4;
  border-radius: 8px;
  background: #fff;
  color: #12151c;
}
.head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
  margin-bottom: 0.875rem;
}
img {
  max-width: 7.5rem;
  height: 3rem;
  object-fit: contain;
}
.title,
.race {
  display: grid;
  font-size: 0.875rem;
}
.title {
  flex: 1;
}
.title strong {
  font-size: 1.3125rem;
  line-height: 1.2;
}
.race {
  text-align: right;
}
table {
  width: 100%;
  font-size: 0.875rem;
}
th,
td {
  height: 2rem;
  padding: 0.25rem 0.5rem;
  border-color: #d5d9e4;
  hyphens: auto;
  overflow-wrap: anywhere;
}
/* Takes the colour of its row. */
thead th {
  position: static;
  background: none;
  box-shadow: none;
  color: inherit;
}
.number {
  text-align: right;
  overflow-wrap: normal;
}
</style>
