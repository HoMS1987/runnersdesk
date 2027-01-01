<script setup lang="ts">
/**
 * A certificate as it will be printed. All lengths inside are millimetres, so it can have any size on the page. With `editable`, its parts can be
 * chosen, dragged and moved with the keyboard; what comes of it is up to the page around it.
 */
import { computed, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { familyOf, widthOf } from './certificateFonts'
import { fill, lineHeight, millimetersPerPoint, type CertificateField, type CertificateTemplate, type SampleValues } from './certificates'

/** A field by its position in the template, or the logo. */
export type Part = number | 'logo'

const props = defineProps<{
  template: CertificateTemplate
  /** What the placeholders stand for. */
  values: SampleValues
  /** Address of the background; null for white paper. */
  background: string | null
  /** Address of the logo; null if the club has none. */
  logo: string | null
  editable?: boolean
  /** The chosen part. */
  selected?: Part | null
  /** Shows a line in the middle of the page. */
  guide?: boolean
}>()
const emit = defineEmits<{
  select: [part: Part]
  /** Somebody drags a part to this place, in millimetres. */
  drag: [part: Part, left: number, top: number]
  /** The part was let go. */
  drop: []
  /** Somebody pressed a key on a part. */
  press: [part: Part, event: KeyboardEvent]
}>()
const { t } = useI18n()
const sheet = useTemplateRef<SVGSVGElement>('sheet')

/** Between the line for a signature and the text below it (CertificatePdf.cs). */
const lineGap = 1.5
/** From the middle of a line down to the foot of its letters, compared with their height: three eighths of what the fonts reach above it. */
const middleToFoot = (1.069 * 3) / 8

/** A field with everything the drawing needs. */
function shape(field: CertificateField) {
  const text = fill(field.text, props.values)
  const full = field.size * millimetersPerPoint
  const wide = text ? widthOf(text, field.font, field.bold) * full : 0
  // A long text gets smaller letters, as in the PDF.
  const size = wide > field.width ? (full * field.width) / wide : full
  const top = field.top + (field.lineAbove ? lineGap : 0)
  return {
    text,
    size,
    top,
    height: full * lineHeight,
    x: field.left + { Left: 0, Center: field.width / 2, Right: field.width }[field.alignment],
    foot: top + (full * lineHeight) / 2 + size * middleToFoot,
    anchor: { Left: 'start', Center: 'middle', Right: 'end' }[field.alignment],
  }
}
const parts = computed(() => props.template.fields.map((field) => ({ field, ...shape(field) })))

/** The running drag: where it started in the window and on the page. */
let drag: { part: Part; x: number; y: number; left: number; top: number } | null = null

/** Takes hold of a part. */
function grab(event: PointerEvent, part: Part, at: { left: number; top: number }): void {
  if (!props.editable || event.button !== 0) return
  drag = { part, x: event.clientX, y: event.clientY, left: at.left, top: at.top }
  // Goes on when the pointer leaves the part or the page.
  sheet.value!.setPointerCapture(event.pointerId)
  emit('select', part)
}

/** Moves the part along with the pointer. */
function move(event: PointerEvent): void {
  if (!drag) return
  const millimetersPerPixel = props.template.pageWidth / sheet.value!.getBoundingClientRect().width
  emit('drag', drag.part, drag.left + (event.clientX - drag.x) * millimetersPerPixel, drag.top + (event.clientY - drag.y) * millimetersPerPixel)
}

/** Lets go. */
function release(): void {
  if (!drag) return
  drag = null
  emit('drop')
}

/** What makes a part a button for keyboard and screen reader. */
const buttonOf = (part: Part, name: string) =>
  props.editable
    ? {
        role: 'button',
        tabindex: 0,
        'aria-label': name,
        'aria-pressed': props.selected === part,
        onFocus: () => emit('select', part),
        onKeydown: (event: KeyboardEvent) => emit('press', part, event),
      }
    : {}
</script>

<template>
  <svg
    ref="sheet"
    :viewBox="`0 0 ${template.pageWidth} ${template.pageHeight}`"
    :class="{ editable }"
    :role="editable ? 'group' : undefined"
    :aria-label="editable ? t('certificates.sheet') : undefined"
    :aria-hidden="editable ? undefined : true"
    @pointermove="move"
    @pointerup="release"
    @pointercancel="release"
  >
    <rect class="paper" :width="template.pageWidth" :height="template.pageHeight" />
    <image v-if="background" :href="background" :width="template.pageWidth" :height="template.pageHeight" preserveAspectRatio="none" />
    <g
      v-if="template.logo && (logo || editable)"
      v-bind="buttonOf('logo', t('certificates.additions.logo'))"
      class="part"
      :class="{ selected: selected === 'logo' }"
      @pointerdown="grab($event, 'logo', template.logo)"
    >
      <rect v-if="editable" class="rim" :x="template.logo.left" :y="template.logo.top" :width="template.logo.width" :height="template.logo.height" />
      <image v-if="logo" :href="logo" :x="template.logo.left" :y="template.logo.top" :width="template.logo.width" :height="template.logo.height" />
      <text
        v-else
        class="missing"
        :x="template.logo.left + template.logo.width / 2"
        :y="template.logo.top + template.logo.height / 2"
        text-anchor="middle"
        dominant-baseline="middle"
      >
        {{ t('certificates.additions.logo') }}
      </text>
    </g>
    <g
      v-for="({ field, ...one }, i) in parts"
      :key="i"
      v-bind="buttonOf(i, one.text || t('certificates.emptyField'))"
      class="part"
      :class="{ selected: selected === i }"
      @pointerdown="grab($event, i, field)"
    >
      <rect v-if="editable" class="rim" :x="field.left" :y="one.top" :width="field.width" :height="one.height" />
      <line
        v-if="field.lineAbove && one.text !== null"
        :x1="field.left"
        :x2="field.left + field.width"
        :y1="field.top"
        :y2="field.top"
        :stroke="field.color"
        stroke-width="0.25"
      />
      <text
        :x="one.x"
        :y="one.foot"
        :fill="field.color"
        :text-anchor="one.anchor"
        :style="{ fontFamily: `'${familyOf(field.font)}', ${field.font === 'Serif' ? 'serif' : 'sans-serif'}`, fontSize: `${one.size}px`, fontWeight: field.bold ? 700 : 400 }"
      >
        {{ one.text }}
      </text>
    </g>
    <line v-if="guide" class="guide" :x1="template.pageWidth / 2" :x2="template.pageWidth / 2" y1="0" :y2="template.pageHeight" />
  </svg>
</template>

<style scoped>
svg {
  display: block;
  width: 100%;
}
.paper {
  fill: #fff;
}
text {
  font-kerning: none;
  font-variant-ligatures: none;
  white-space: pre;
}
.editable .part {
  outline: none;
  cursor: move;
  /* A finger on a field moves it instead of scrolling the page. */
  touch-action: none;
  user-select: none;
}
/* On paper, which is white in the dark design as well, so the colours are fixed. */
.rim {
  fill: transparent;
  stroke: #565d70;
  stroke-dasharray: 3 3;
  stroke-opacity: 0.55;
  vector-effect: non-scaling-stroke;
}
.selected .rim,
.part:focus-visible .rim {
  stroke: #e8442a;
  stroke-dasharray: none;
  stroke-opacity: 1;
  stroke-width: 2;
}
.part:focus-visible .rim {
  stroke-width: 4;
}
.missing {
  fill: #565d70;
  font-size: 6px;
}
.guide {
  stroke: #e8442a;
  vector-effect: non-scaling-stroke;
}
</style>
