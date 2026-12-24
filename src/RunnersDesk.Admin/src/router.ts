import { createRouter, createWebHistory, type Router, type RouterHistory } from 'vue-router'
import { i18n } from './i18n'
import BackupsPage from './pages/BackupsPage.vue'
import OverviewPage from './pages/OverviewPage.vue'
import RetentionPage from './pages/RetentionPage.vue'
import SettingsPage from './pages/SettingsPage.vue'
import TimingPage from './pages/TimingPage.vue'

declare module 'vue-router' {
  interface RouteMeta {
    /** Key of the page below `pages` in the translations: its title and its help text. */
    page: 'overview' | 'timing' | 'backups' | 'retention'
  }
}

/**
 * The pages of the interface. The server answers every address without a file ending with this app, so a reload and a
 * bookmark work on every page. Addresses are English and never start with `/t/`, `/api/` or `/hubs/`, which are taken.
 * @param history Where the address is kept. Tests pass one in memory.
 */
export function createAppRouter(history: RouterHistory = createWebHistory()): Router {
  const router = createRouter({
    history,
    routes: [
      { path: '/', component: OverviewPage, meta: { page: 'overview' } },
      { path: '/timing', component: TimingPage, meta: { page: 'timing' } },
      {
        path: '/settings',
        component: SettingsPage,
        redirect: '/settings/backup',
        children: [
          { path: 'backup', component: BackupsPage, meta: { page: 'backups' } },
          { path: 'backup/retention', component: RetentionPage, meta: { page: 'retention' } },
        ],
      },
      // An old bookmark or a typing error leads to the overview instead of an empty page.
      { path: '/:rest(.*)*', redirect: '/' },
    ],
  })
  router.afterEach((to) => {
    const { t } = i18n.global
    // Every page has its own title, so that tabs, history and screen readers tell them apart.
    document.title = t('pageTitle', { page: t(`pages.${to.meta.page}.title`) })
  })
  return router
}
