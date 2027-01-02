import { describe, expect, it } from 'vitest'
import { classAt, fillNames, findProblems, lastAge, suggest, toEdited, toRow, type AgeClassRow, type NameKey } from './ageClasses'

/** Classes from their first age and their names for women, men, non-binary people and everybody. */
const classes = (...rows: [number, string?, string?, string?, string?][]) =>
  rows.map(([minAge, female = null, male = null, nonBinary = null, everybody = null]) => toEdited({ minAge, female, male, nonBinary, everybody } as AgeClassRow))
const dlv = () => classes([6, 'WU8', 'MU8', 'NBU8'], [8, 'WU14', 'MU14', 'NBU14'], [14, 'WU20', 'MU20', 'NBU20'], [20, 'WHK', 'MHK', 'NBHK'], [30, 'W30', 'M30', 'NB30'], [40, 'W40', 'M40', 'NB40'])
/** The names for women, men and non-binary people. */
const three = (names: Record<NameKey, string>) => [names.female, names.male, names.nonBinary]

// Proves that suggested names fit the others, and that nothing contradictory is stored.
describe('age classes', () => {
  it.each([
    ['within a class named after its start', 35, ['W35', 'M35', 'NB35'], ['W30', 'M30', 'NB30']],
    ['after the last one', 45, ['W45', 'M45', 'NB45'], ['W40', 'M40', 'NB40']],
    ['within a class with a name of its own', 25, ['W25', 'M25', 'NB25'], ['WHK', 'MHK', 'NBHK']],
    // The new one ends at 13 and is U14 therefore. Otherwise there would be two of them.
    ['within a class named after its end', 12, ['WU14', 'MU14', 'NBU14'], ['WU12', 'MU12', 'NBU12']],
    ['before the first one', 4, ['WU6', 'MU6', 'NBU6'], null],
  ])('suggests names %s', (_, age, names, before) => {
    const addition = suggest(dlv(), age)
    expect(three(addition.names)).toEqual(names)
    expect(addition.before && three(addition.before)).toEqual(before)
  })

  it('follows the style of the club', () => {
    const own = classes([10, 'U12 W', 'U12 M'], [12, 'U20 W', 'U20 M'], [20, 'Frauen', 'Männer'], [30, 'Damen 30', 'Herren 30'], [100, 'Damen 100', 'Herren 100'])
    expect(three(suggest(own, 35).names)).toEqual(['Damen 35', 'Herren 35', ''])
    expect(three(suggest(own, 16).names)).toEqual(['U20 W', 'U20 M', ''])
    expect(three(suggest(own, 16).before!)).toEqual(['U16 W', 'U16 M', ''])
    // Of the numbers in a name only the whole one counts.
    expect(three(suggest(classes([3, 'W3', 'M30'], [50, 'W50', 'M50']), 5).names)).toEqual(['W5', 'M5', ''])
  })

  it('does not find a number inside a longer one', () => {
    expect(suggest(classes([3, 'Gruppe 13, ab 3'], [50, 'Gruppe 9, ab 50']), 25).names.female).toBe('Gruppe 13, ab 25')
  })

  it('suggests something without any class', () => {
    expect(suggest([], 30)).toEqual({ names: { female: 'W30', male: 'M30', nonBinary: 'NB30', everybody: '30' }, before: null })
  })

  it('says where a class ends', () => {
    expect(lastAge(dlv(), 20)).toBe(29)
    expect(lastAge(dlv(), 40)).toBeNull()
  })

  it('finds what cannot be stored', () => {
    const wrong = classes([6, 'A'], [6, 'B'], [8], [10, 'C'], [12, 'D', 'c'], [14, 'E'], [16, 'F'])
    wrong[5]!.from = ' '
    wrong[6]!.from = '121'
    expect(wrong.map((one) => findProblems(wrong, true).get(one.id))).toEqual(['ageTwice', 'ageTwice', 'noName', 'nameTwice', 'nameTwice', 'age', 'age'])
    expect(findProblems(dlv(), true).size).toBe(0)
    // The names for everybody are missing, so the same classes are not ready for scoring together.
    expect(findProblems(dlv(), false).size).toBe(6)
  })

  it('offers names when genders are scored together or apart', () => {
    const together = fillNames(dlv(), false)
    expect(together.map((one) => one.everybody)).toEqual(['U8', 'U14', 'U20', '20–29', '30', '40'])
    expect(together.map((one) => one.female)).toEqual(dlv().map((one) => one.female))
    const apart = fillNames(classes([0, '', '', '', 'bis 64'], [65, '', '', '', '65']), true)
    expect(apart.map(three)).toEqual([['W bis 64', 'M bis 64', 'NB bis 64'], ['W65', 'M65', 'NB65']])
    // What somebody has typed before comes back.
    expect(fillNames(together, true)).toEqual(together)
  })

  it('sends only the names that count', () => {
    const [both] = classes([30, ' W30 ', 'M30', '', '30'])
    expect(toRow(both!, true)).toEqual({ minAge: 30, female: 'W30', male: 'M30', nonBinary: '', everybody: null })
    expect(toRow(both!, false)).toEqual({ minAge: 30, female: null, male: null, nonBinary: null, everybody: '30' })
  })

  it('finds the class of an age', () => {
    expect(classAt(dlv(), 39)?.female).toBe('W30')
    expect(classAt(dlv(), 5)).toBeNull()
  })
})
