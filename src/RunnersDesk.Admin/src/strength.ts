/** How hard a password is to guess. Loaded only where somebody chooses one, because of the list of common passwords. */
import { ZxcvbnFactory } from '@zxcvbn-ts/core'
// The 10,000 most used passwords, the most used first: https://github.com/danielmiessler/SecLists,
// file 100k-most-used-passwords-NCSC.txt (MIT). The server refuses more of them.
import commonPasswords from './common-passwords.txt?raw'

/** From 0, guessed at once, to 4, out of reach. The steps of zxcvbn: 10^3, 10^6, 10^8 and 10^10 guesses. */
export type Strength = 0 | 1 | 2 | 3 | 4

const zxcvbn = new ZxcvbnFactory({ dictionary: { passwords: commonPasswords.trimEnd().split(/\r?\n/) } })

/** Guesses for one everyday word as a power of ten: people choose from about 10,000. */
const wordExponent = 4

/**
 * Rates a password.
 * @param password The password as typed.
 * @param names Names of the user and the club, which others would try first.
 */
export function rate(password: string, names: string[]): Strength {
  const { guessesLog10 } = zxcvbn.check(password, names.filter(Boolean))
  const words = password.split(/[\s\-_.,]+/).filter(Boolean)
  // zxcvbn knows no German words and would take each for random letters.
  const onlyWords = words.length > 1 && words.every((word) => /^\p{L}+$/u.test(word))
  const exponent = onlyWords ? Math.min(guessesLog10, words.length * wordExponent) : guessesLog10
  return exponent < 3 ? 0 : exponent < 6 ? 1 : exponent < 8 ? 2 : exponent < 10 ? 3 : 4
}
