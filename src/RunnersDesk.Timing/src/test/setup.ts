// Provides an in-memory IndexedDB for the jsdom test environment (jsdom has none).
// Each test must open a uniquely named database; there is deliberately no global reset.
import 'fake-indexeddb/auto'
