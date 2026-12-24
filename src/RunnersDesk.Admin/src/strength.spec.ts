import { describe, expect, it, vi } from 'vitest'
import { rate } from './strength'

// The display has to be honest where people usually fool themselves: words with a digit, names, keyboard rows, dates.
describe('rate', () => {
  it.each([
    ['123456789', 0],
    ['Passwort1', 1],
    ['p4ssw0rt', 1],
    ['aaaaaaaaaaaa', 0],
    ['24.12.1987', 1],
    // Words zxcvbn does not know: two everyday words are 10^8 guesses, not random letters.
    ['laterne schrank', 3],
    ['laterne-schrank', 3],
    ['laterne schrank wolke', 4],
    // Real random letters are worth more than words of the same length.
    ['kX9#mP2$v', 3],
    ['kX9#mP2$vLq8', 4],
  ] as const)('rates „%s“ with %i', (password, expected) => {
    expect(rate(password, [])).toBe(expected)
  })

  // Git writes the list with other line ends there, unless told otherwise.
  it('knows the common passwords also in a Windows checkout', async () => {
    vi.resetModules()
    vi.doMock('./common-passwords.txt?raw', () => ({ default: 'passwort1\r\nhandball\r\n' }))
    const windows = await import('./strength')

    expect(windows.rate('Passwort1', [])).toBeLessThanOrEqual(1)
  })

  it('takes the names for easy to guess, also with capital letters', () => {
    expect(rate('Roadrunner-Süd', [])).toBeGreaterThan(1)
    expect(rate('Roadrunner-Süd', ['', 'roadrunner-süd'])).toBe(0)
  })
})
