<script setup lang="ts">
/** The settings: areas on the left, the chosen page on the right. */
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import AppIcon from '../AppIcon.vue'

const { t } = useI18n()
const route = useRoute()

/** The areas. One with several pages shows them below its name while it is open; one with a single page is just a link. */
const areas: readonly { key: string; pages: readonly [{ key: string; path: string }, ...{ key: string; path: string }[]] }[] = [
  {
    key: 'club',
    pages: [{ key: 'club', path: '/settings/club' }],
  },
  {
    key: 'ageClasses',
    pages: [{ key: 'ageClasses', path: '/settings/age-classes' }],
  },
  {
    key: 'certificates',
    pages: [{ key: 'certificates', path: '/settings/certificates' }],
  },
  {
    key: 'users',
    pages: [
      { key: 'users', path: '/settings/users' },
      { key: 'rules', path: '/settings/users/rules' },
    ],
  },
  {
    key: 'runners',
    pages: [{ key: 'keeping', path: '/settings/runners' }],
  },
  {
    key: 'practice',
    pages: [{ key: 'practice', path: '/settings/practice' }],
  },
  {
    key: 'backup',
    pages: [
      { key: 'backups', path: '/settings/backup' },
      { key: 'retention', path: '/settings/backup/retention' },
      { key: 'recovery', path: '/settings/backup/recovery-key' },
    ],
  },
]

/** Only one area is open at a time, so the column stays short however many there will be. A page below another one belongs to the same area. */
const isOpen = (area: (typeof areas)[number]) => area.pages.some((page) => route.path === page.path || route.path.startsWith(`${page.path}/`))
</script>

<template>
  <div class="settings">
    <nav :aria-label="t('settings.navigation')">
      <template v-for="area in areas" :key="area.key">
        <RouterLink :to="area.pages[0].path" class="area" :class="{ open: isOpen(area) }" :aria-current="area.pages.length === 1 && isOpen(area) ? 'page' : undefined" :aria-expanded="area.pages.length > 1 ? isOpen(area) : undefined">
          {{ t(`settings.${area.key}`) }}<AppIcon v-if="area.pages.length > 1" name="open" :size="16" />
        </RouterLink>
        <div v-if="area.pages.length > 1 && isOpen(area)" class="pages">
          <RouterLink v-for="page in area.pages" :key="page.key" :to="page.path">{{ t(`pages.${page.key}.title`) }}</RouterLink>
        </div>
      </template>
    </nav>
    <div class="page"><RouterView /></div>
  </div>
</template>

<style scoped>
/* Fills the space of the page up to the edge, so that the line next to the areas reaches from top to bottom. */
.settings {
  display: grid;
  grid-template-columns: 220px minmax(0, 1fr);
  min-height: calc(100% + 2.5rem);
  margin: -1rem -2rem -1.5rem;
}
nav {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 10px;
  border-right: 1px solid var(--line);
}
nav a {
  display: flex;
  align-items: center;
  min-height: 44px;
  padding: 0 0.875rem;
  border-radius: 8px;
  color: var(--muted);
  font-weight: 500;
  text-decoration: none;
}
.area {
  justify-content: space-between;
}
.area.open {
  color: var(--text);
  font-weight: 650;
}
.area.open svg {
  transform: rotate(180deg);
}
.pages {
  display: flex;
  flex-direction: column;
  gap: 2px;
  margin-left: 0.875rem;
  font-size: 0.9375rem;
}
nav [aria-current='page'] {
  background: var(--selected);
  color: var(--text);
  font-weight: 650;
}
.page {
  padding: 1rem 2rem 1.5rem;
}
@media (max-width: 720px) {
  .settings {
    grid-template-columns: minmax(0, 1fr);
    align-content: start;
    margin: -1rem;
  }
  nav {
    border-right: 0;
    border-bottom: 1px solid var(--line);
  }
  .page {
    padding: 1rem;
  }
}
</style>
