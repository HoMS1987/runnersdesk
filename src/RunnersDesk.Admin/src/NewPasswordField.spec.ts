import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { ref } from 'vue'
import NewPasswordField from './NewPasswordField.vue'
import { sessionKey } from './session'

/** Shows the field for a club with these rules. */
function open(modelValue: string, requiredCharacters: string[]) {
  const session = ref({ minimumPasswordLength: 8, requiredCharacters })
  return mount(NewPasswordField, { props: { modelValue, names: [] }, global: { provide: { [sessionKey as symbol]: { session } } } })
}

// Proves that the field shows what the club requires, and counts like the server (SignInRulesTests.cs).
describe('NewPasswordField', () => {
  it('says nothing about kinds of characters if the club requires none', () => {
    const field = open('läufer', [])

    expect(field.find('ul').exists()).toBe(false)
    expect(field.text()).not.toContain('außerdem')
    expect(field.get('input').attributes('aria-describedby')).toBe('password-hint')
  })

  it('shows for each required kind whether it is there', async () => {
    const field = open('läufer', ['Capital', 'Small', 'Special'])
    const list = () => field.findAll('li').map((item) => item.text())
    expect(list()).toEqual(['Großbuchstabe fehlt noch', 'Kleinbuchstabe vorhanden', 'Sonderzeichen oder Leerzeichen fehlt noch'])

    await field.setProps({ modelValue: 'Läufer mögen' })

    expect(list()).toEqual(['Großbuchstabe vorhanden', 'Kleinbuchstabe vorhanden', 'Sonderzeichen oder Leerzeichen vorhanden'])
  })

  it.each([
    ['Capital', 'läufer mögen tee', 'Läufer mögen tee'],
    ['Capital', 'ärger im regen 1', 'Ärger im regen 1'],
    // An umlaut typed as two characters, as some keyboards do.
    ['Special', 'la\u0308ufer', 'la\u0308ufer tee'],
    ['Small', 'LÄUFER MÖGEN TEE', 'LÄUFER MöGEN TEE'],
    ['Digit', 'läufer mögen tee', 'läufer mögen 3 tee'],
    ['Special', 'läufermögentee3', 'läufer mögentee3'],
    ['Special', 'läufermögentee中', 'läufermögentee😀'],
  ])('finds %s in the same passwords as the server', (kind, without, withIt) => {
    expect(open(without, [kind]).find('.met').exists()).toBe(false)
    expect(open(withIt, [kind]).find('.met').exists()).toBe(true)
  })
})
