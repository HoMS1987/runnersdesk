// Provides an in-memory IndexedDB for the jsdom test environment (jsdom has none).
// Each test must open a uniquely named database; there is deliberately no global reset.
import 'fake-indexeddb/auto'
import { config } from '@vue/test-utils'
import { i18n } from '../i18n'

// Every mounted component gets the translations, as in main.ts. The tests check the German texts; jsdom reports English.
config.global.plugins = [i18n]
i18n.global.locale.value = 'de'
