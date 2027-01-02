/** Ages in words, for the pages about age classes. */
import { useI18n } from 'vue-i18n'

/** Offers the texts in the language of the page. */
export function useAgeText() {
  const { t } = useI18n()
  /**
   * From which age to which a class applies.
   * @param from The first age.
   * @param last The last age; null for everybody who is older.
   */
  function span(from: number, last: number | null): string {
    if (last === null) return t('ageClasses.spans.from', { from })
    return last === from ? t('ageClasses.spans.only', { from }) : t('ageClasses.spans.between', { from, last })
  }
  return { span }
}
