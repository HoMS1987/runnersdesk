import { createRouter, createWebHistory, type Router, type RouterHistory } from 'vue-router'
import AgeClassesPage from './pages/AgeClassesPage.vue'
import AgeClassPage from './pages/AgeClassPage.vue'
import BackupsPage from './pages/BackupsPage.vue'
import CertificateDesignPage from './pages/CertificateDesignPage.vue'
import CertificatesPage from './pages/CertificatesPage.vue'
import ClosingPage from './pages/ClosingPage.vue'
import ClubPage from './pages/ClubPage.vue'
import ClubsPage from './pages/ClubsPage.vue'
import EventOverviewPage from './pages/EventOverviewPage.vue'
import EventsPage from './pages/EventsPage.vue'
import ForgotPage from './pages/ForgotPage.vue'
import InvitePage from './pages/InvitePage.vue'
import KeepingPage from './pages/KeepingPage.vue'
import NewRecoveryKeyPage from './pages/NewRecoveryKeyPage.vue'
import NewRegistrationPage from './pages/NewRegistrationPage.vue'
import OpenCasesPage from './pages/OpenCasesPage.vue'
import OverviewPage from './pages/OverviewPage.vue'
import PracticePage from './pages/PracticePage.vue'
import PreparePage from './pages/PreparePage.vue'
import RegistrationFilePage from './pages/RegistrationFilePage.vue'
import RegistrationsPage from './pages/RegistrationsPage.vue'
import RetentionPage from './pages/RetentionPage.vue'
import RulesPage from './pages/RulesPage.vue'
import RunnerPage from './pages/RunnerPage.vue'
import RunnersPage from './pages/RunnersPage.vue'
import ResultsPage from './pages/ResultsPage.vue'
import SettingsPage from './pages/SettingsPage.vue'
import StartNumbersPage from './pages/StartNumbersPage.vue'
import TidyPage from './pages/TidyPage.vue'
import TimeFilePage from './pages/TimeFilePage.vue'
import TimingPage from './pages/TimingPage.vue'
import UsersPage from './pages/UsersPage.vue'
import type { Right } from './session'

declare module 'vue-router' {
  interface RouteMeta {
    /** Key of the page below `pages` in the translations: its title and its help text. */
    page: 'overview' | 'events' | 'eventOverview' | 'prepare' | 'registrations' | 'newRegistration' | 'registrationFile' | 'startNumbers' | 'timeFile' | 'openCases' | 'results' | 'closing' | 'runners' | 'runner' | 'clubs' | 'tidy' | 'timing' | 'backups' | 'retention' | 'recovery' | 'users' | 'rules' | 'keeping' | 'practice' | 'club' | 'certificates' | 'certificateDesign' | 'ageClasses' | 'ageClass' | 'invite' | 'forgot'
    /** What the person must be allowed to see the page; without it everybody may who sees the interface. */
    right?: Right
    /** The page needs no sign-in and appears without the frame. */
    entry?: true
  }
}

/**
 * The pages of the interface. The server answers every address without a file ending with this app, so a reload and a
 * bookmark work on every page. Addresses are English and never start with `/t/`, `/api/` or `/hubs/`, which are taken.
 * @param history Where the address is kept. Tests pass one in memory.
 */
export function createAppRouter(history: RouterHistory = createWebHistory()): Router {
  return createRouter({
    history,
    routes: [
      { path: '/', component: OverviewPage, meta: { page: 'overview' } },
      { path: '/events', component: EventsPage, meta: { page: 'events', right: 'SeeEvents' } },
      { path: '/events/:event', component: EventOverviewPage, meta: { page: 'eventOverview', right: 'SeeEvents' } },
      { path: '/events/:event/prepare', component: PreparePage, meta: { page: 'prepare', right: 'SeeEvents' } },
      { path: '/events/:event/registrations', component: RegistrationsPage, meta: { page: 'registrations', right: 'SeeRegistrations' } },
      { path: '/events/:event/registrations/new', component: NewRegistrationPage, meta: { page: 'newRegistration', right: 'ManageRegistrations' } },
      { path: '/events/:event/registrations/file', component: RegistrationFilePage, meta: { page: 'registrationFile', right: 'ManageRegistrations' } },
      { path: '/events/:event/registrations/numbers', component: StartNumbersPage, meta: { page: 'startNumbers', right: 'ManageRegistrations' } },
      { path: '/events/:event/times/file', component: TimeFilePage, meta: { page: 'timeFile', right: 'ManageTimes' } },
      { path: '/events/:event/times/open', component: OpenCasesPage, meta: { page: 'openCases', right: 'ManageTimes' } },
      { path: '/events/:event/results', component: ResultsPage, meta: { page: 'results', right: 'SeeRegistrations' } },
      { path: '/events/:event/closing', component: ClosingPage, meta: { page: 'closing', right: 'ManageTimes' } },
      { path: '/runners', component: RunnersPage, meta: { page: 'runners', right: 'ManageRunners' } },
      { path: '/runners/tidy', component: TidyPage, meta: { page: 'tidy', right: 'DeleteRunners' } },
      { path: '/runners/clubs', component: ClubsPage, meta: { page: 'clubs', right: 'ManageTeams' } },
      { path: '/runners/:runner', component: RunnerPage, meta: { page: 'runner', right: 'ManageRunners' } },
      { path: '/timing', component: TimingPage, meta: { page: 'timing' } },
      {
        path: '/settings',
        component: SettingsPage,
        // What is needed most often.
        redirect: '/settings/backup',
        children: [
          { path: 'backup', component: BackupsPage, meta: { page: 'backups', right: 'ManageBackups' } },
          { path: 'backup/retention', component: RetentionPage, meta: { page: 'retention', right: 'ManageBackups' } },
          { path: 'backup/recovery-key', component: NewRecoveryKeyPage, meta: { page: 'recovery', right: 'ManageBackups' } },
          { path: 'club', component: ClubPage, meta: { page: 'club', right: 'ManageClub' } },
          { path: 'age-classes', component: AgeClassesPage, meta: { page: 'ageClasses', right: 'ManageAgeClasses' } },
          { path: 'age-classes/:set', component: AgeClassPage, meta: { page: 'ageClass', right: 'ManageAgeClasses' } },
          { path: 'certificates', component: CertificatesPage, meta: { page: 'certificates', right: 'ManageCertificates' } },
          { path: 'certificates/:design', component: CertificateDesignPage, meta: { page: 'certificateDesign', right: 'ManageCertificates' } },
          { path: 'runners', component: KeepingPage, meta: { page: 'keeping', right: 'DeleteRunners' } },
          { path: 'practice', component: PracticePage, meta: { page: 'practice', right: 'ManageEvents' } },
          { path: 'users', component: UsersPage, meta: { page: 'users', right: 'ManageUsers' } },
          { path: 'users/rules', component: RulesPage, meta: { page: 'rules', right: 'ManageUsers' } },
        ],
      },
      { path: '/invite', component: InvitePage, meta: { page: 'invite', entry: true } },
      { path: '/forgot', component: ForgotPage, meta: { page: 'forgot', entry: true } },
      // An old bookmark or a typing error leads to the overview instead of an empty page.
      { path: '/:rest(.*)*', redirect: '/' },
    ],
  })
}
