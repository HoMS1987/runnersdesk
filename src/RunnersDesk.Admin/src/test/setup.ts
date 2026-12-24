import { config } from '@vue/test-utils'
import { vi } from 'vitest'
import { i18n } from '../i18n'

// Every mounted component gets the translations, as in main.ts. The tests check the German texts; jsdom reports English.
config.global.plugins = [i18n]
i18n.global.locale.value = 'de'

// jsdom has no media queries. The device is a light one here; theme.spec.ts brings its own.
vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }))
