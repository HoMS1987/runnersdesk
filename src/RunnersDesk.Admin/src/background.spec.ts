import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref, type Ref } from 'vue'
import { prepareBackground, storeBackground, useBackground } from './background'

/** What the browser does with pictures and PDFs. There is no canvas in these tests; the real one is in the browser tests. */
const { drawFile, drawPdf } = vi.hoisted(() => ({ drawFile: vi.fn(), drawPdf: vi.fn() }))
vi.mock('./logo', () => ({ drawFile }))
vi.mock('./pdfPicture', () => ({ drawPdf }))

const pdf = new File(['%PDF-1.7'], 'urkunde.pdf')
const jpeg = new Blob(['jpeg'])
/** A canvas that turns into this file. */
const canvas = (made: Blob | null) => ({ canvas: { toBlob: (done: (made: Blob | null) => void) => done(made) } })
type Shown = { id: string; background: 'None' | 'Pdf' | 'Picture'; backgroundId: string | null }

/** Shows the background of a design that can change. */
function show(design: Ref<Shown | null>) {
  let found!: ReturnType<typeof useBackground>
  const page = mount(defineComponent({ setup: () => ((found = useBackground(() => design.value, 300)), () => h('div')) }))
  return { page, ...found }
}

// Proves that only files the server can use are sent, and that the page shows the background that is stored now.
describe('background', () => {
  beforeEach(() => {
    drawFile.mockReset().mockResolvedValue(canvas(jpeg))
    drawPdf.mockReset().mockImplementation(async (address: string) => new Blob([address]))
    let made = 0
    URL.createObjectURL = vi.fn(() => `blob:${++made}`)
    URL.revokeObjectURL = vi.fn()
  })

  it('sends a PDF as it is, whatever it is called, and makes a JPEG on white paper of everything else', async () => {
    const renamed = new File(['%PDF-1.7'], 'urkunde.png', { type: 'image/png' })
    expect(await prepareBackground(renamed)).toBe(renamed)
    const picture = new File(['x'], 'urkunde.png')
    expect(await prepareBackground(picture)).toBe(jpeg)
    expect(drawFile).toHaveBeenCalledExactlyOnceWith(picture, 3508, '#ffffff')
  })

  it('says why a file cannot be used without sending it', async () => {
    const send = vi.fn()
    vi.stubGlobal('fetch', send)
    drawFile.mockRejectedValueOnce(new Error('no picture'))
    expect(await storeBackground('d1', new File(['x'], 'urkunde.docx'))).toBe('unreadable')
    drawFile.mockResolvedValueOnce(canvas(null))
    expect(await storeBackground('d1', new File(['x'], 'riesig.png'))).toBe('unreadable')
    expect(await storeBackground('d1', new File(['%PDF', new Uint8Array(10 * 1024 * 1024)], 'riesig.pdf'))).toBe('tooLarge')
    expect(send).not.toHaveBeenCalled()
  })

  it('passes on what the server says about a file', async () => {
    const answers: [() => Promise<Response>, string | null][] = [
      [async () => new Response(null, { status: 204 }), null],
      [async () => new Response('{"reason":"Protected"}', { status: 422 }), 'protected'],
      [async () => new Response('{"reason":"Size"}', { status: 422 }), 'size'],
      [async () => new Response('{"reason":"Unreadable"}', { status: 422 }), 'unreadable'],
      [async () => new Response(null, { status: 500 }), 'failed'],
      [async () => Promise.reject(new TypeError('offline')), 'failed'],
    ]
    for (const [answer, expected] of answers) {
      const send = vi.fn(answer)
      vi.stubGlobal('fetch', send)
      expect(await storeBackground('d1', pdf)).toBe(expected)
      expect(send).toHaveBeenCalledWith('/api/certificate-designs/d1/background', { method: 'PUT', body: pdf })
    }
  })

  it('shows a picture directly, draws a PDF and keeps nothing it no longer needs', async () => {
    const design = ref<Shown | null>(null)
    const { page, picture, failed } = show(design)
    expect(picture.value).toBeNull()
    design.value = { id: 'd1', background: 'Picture', backgroundId: 'b1' }
    await flushPromises()
    expect(picture.value).toBe('/api/certificate-designs/d1/background?b1')
    design.value = { id: 'd1', background: 'Pdf', backgroundId: 'b2' }
    await vi.waitFor(() => expect(picture.value).toBe('blob:1'))
    expect(drawPdf).toHaveBeenCalledWith('/api/certificate-designs/d1/background?b2', 300)
    design.value = { id: 'd1', background: 'None', backgroundId: null }
    await flushPromises()
    expect(picture.value).toBeNull()
    expect(URL.revokeObjectURL).toHaveBeenCalledExactlyOnceWith('blob:1')

    drawPdf.mockRejectedValueOnce(new Error('broken'))
    design.value = { id: 'd1', background: 'Pdf', backgroundId: 'b3' }
    await vi.waitFor(() => expect(failed.value).toBe(true))
    design.value = { id: 'd1', background: 'Pdf', backgroundId: 'b4' }
    await vi.waitFor(() => expect(picture.value).toBe('blob:2'))
    expect(failed.value).toBe(false)
    page.unmount()
    expect(URL.revokeObjectURL).toHaveBeenLastCalledWith('blob:2')
  })

  it('does not show a slow background that was replaced meanwhile', async () => {
    let finish = () => {}
    drawPdf.mockImplementationOnce(() => new Promise((done) => (finish = () => done(new Blob()))))
    const design = ref<Shown | null>({ id: 'd1', background: 'Pdf', backgroundId: 'b1' })
    const { picture } = show(design)
    await vi.waitFor(() => expect(drawPdf).toHaveBeenCalled())
    design.value = { id: 'd1', background: 'Picture', backgroundId: 'b2' }
    await flushPromises()
    finish()
    await flushPromises()
    expect(picture.value).toBe('/api/certificate-designs/d1/background?b2')
    expect(URL.revokeObjectURL).toHaveBeenCalledExactlyOnceWith('blob:1')
  })
})
