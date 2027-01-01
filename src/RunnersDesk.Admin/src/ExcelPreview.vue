<script setup lang="ts">
/** Shows with invented people what an Excel file will look like. On a narrow screen it scrolls sideways. */
defineProps<{
  /** What stands above it. */
  caption: string
  /** The columns from left to right, each with its values from top to bottom. */
  columns: readonly { heading: string; values: readonly (string | number)[] }[]
}>()
</script>

<template>
  <!-- With the focus, the arrow keys scroll. -->
  <div class="sheet" tabindex="0" role="region" :aria-label="caption">
    <table>
      <caption>{{ caption }}</caption>
      <thead>
        <tr>
          <th v-for="column in columns" :key="column.heading" scope="col">{{ column.heading }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(_, row) in columns[0]?.values" :key="row">
          <!-- Excel shows numbers on the right. -->
          <td v-for="column in columns" :key="column.heading" :class="{ right: typeof column.values[row] === 'number' }">
            {{ column.values[row] }}
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
/* Without a width of its own it cannot make the dialog wider than the screen. */
.sheet {
  width: 0;
  min-width: 100%;
  margin: 0.9rem 0 0.75rem;
  overflow-x: auto;
}
table {
  border-collapse: collapse;
  font-size: 0.8125rem;
}
caption {
  margin-bottom: 0.3rem;
  text-align: left;
  color: var(--muted);
}
:is(th, td) {
  height: auto;
  padding: 0.25rem 0.5rem;
  border: 1px solid var(--line);
  text-align: left;
  white-space: nowrap;
}
th {
  background: var(--selected);
}
.right {
  text-align: right;
}
</style>
