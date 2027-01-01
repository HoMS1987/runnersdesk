import { config } from '@vue/test-utils'
import { vi } from 'vitest'
import { ref } from 'vue'
import { i18n } from '../i18n'
import { sessionKey, type Session } from '../session'

// Every mounted component gets the translations, as in main.ts. The tests check the German texts; jsdom reports English.
config.global.plugins = [i18n]
i18n.global.locale.value = 'de'

// A component mounted alone sees somebody who may do everything. The whole interface in App.spec.ts brings its own session.
const everything: Session = { session: ref(null), failed: ref(false), notice: ref(''), warning: ref(''), newPassword: ref(null), stopped: ref(false), stop: () => {}, reload: () => Promise.resolve(), can: () => true }
config.global.provide = { [sessionKey as symbol]: everything }

// jsdom does not know popovers yet; opening and closing is the browser's part.
HTMLElement.prototype.hidePopover = () => {}

// jsdom has no layout, so there is nothing to scroll.
Element.prototype.scrollIntoView = () => {}

// jsdom knows the element but not its methods. Closing tells the page, as in a browser.
HTMLDialogElement.prototype.showModal = function () {
  this.open = true
}
HTMLDialogElement.prototype.close = function () {
  this.open = false
  this.dispatchEvent(new Event('close'))
}

// jsdom has no media queries. The device is a light one here; theme.spec.ts brings its own.
vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }))
