<script setup lang="ts" generic="Row extends { id: string }">
/**
 * A table that turns into one block for each row in a narrow window, so that nobody has to scroll sideways (WCAG 1.4.10).
 * The content of a cell comes from the slot with the key of its column.
 */
defineProps<{
  /** What the table lists, for screen readers. */
  label: string
  /** The columns from left to right. Numbers belong on the right. */
  columns: readonly { key: string; label: string; right?: boolean }[]
  /** The rows from top to bottom. */
  rows: readonly Row[]
}>()
defineSlots<Record<string, (props: { row: Row }) => unknown>>()
</script>

<template>
  <!-- With the look of blocks some browsers forget that this is a table, so every part says it. -->
  <table role="table" :aria-label="label">
    <thead role="rowgroup">
      <tr role="row">
        <th v-for="column in columns" :key="column.key" role="columnheader" scope="col" :class="{ right: column.right }">{{ column.label }}</th>
      </tr>
    </thead>
    <tbody role="rowgroup">
      <tr v-for="row in rows" :key="row.id" role="row">
        <td v-for="column in columns" :key="column.key" role="cell" :data-label="column.label" :class="{ right: column.right }"><span><slot :name="column.key" :row="row" /></span></td>
      </tr>
    </tbody>
  </table>
</template>

<style scoped>
table {
  width: 100%;
}
.right {
  padding-right: 1.25rem;
  text-align: right;
}
@media (max-width: 720px) {
  thead {
    /* Only for screen readers; the size matters, because even an invisible wide row makes the page scroll sideways. */
    position: absolute;
    display: block;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
  }
  table,
  tbody,
  tr {
    display: block;
  }
  tr {
    padding: 0.625rem 0;
    border-bottom: 1px solid var(--line);
  }
  td,
  td.right {
    display: flex;
    gap: 0.125rem 0.625rem;
    align-items: baseline;
    height: auto;
    padding: 0.125rem 0;
    border: 0;
    text-align: left;
  }
  td::before {
    flex: 0 0 6.5rem;
    color: var(--muted);
    content: attr(data-label);
  }
  td > span {
    min-width: 0;
    overflow-wrap: anywhere;
  }
}
</style>
