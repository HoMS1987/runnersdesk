import { describe, expect, it } from 'vitest'

// The source text of every spec file, loaded through Vite so the check needs no Node types.
const specSources = import.meta.glob<string>('./**/*.spec.ts', { query: '?raw', import: 'default', eager: true })

// Visual Studio's Vitest adapter only discovers tests directly inside a top-level describe. A nested describe is
// listed as a test of its own and its real tests never show up, so Test Explorer reports it as failed (ADR 0028).
describe('spec files', () => {
  it('use at most one level of describe, so Visual Studio finds every test', () => {
    const nested = Object.entries(specSources)
      .filter(([, source]) => /^[ \t]+describe(\.\w+)?\(/m.test(source))
      .map(([file]) => file)
    expect(nested).toEqual([])
  })
})
