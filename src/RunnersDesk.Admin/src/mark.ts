/** The occasions on which the brand mark in the header runs in (docs/erscheinungsbild.md). */
import { readonly, ref } from 'vue'

const runs = ref(0)

/** Counts the occasions. The mark is drawn anew with every new number, which starts its animation again. */
export const markRuns = readonly(runs)

/** Lets the mark run in once. Only for something the user did: movement nobody asked for distracts from numbers and times. */
export function runMark(): void {
  runs.value++
}
