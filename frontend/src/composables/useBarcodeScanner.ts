import { onBeforeUnmount, onMounted } from 'vue'

/**
 * Catches barcodes typed by a USB/Bluetooth scanner anywhere on the page.
 *
 * A scanner behaves like a keyboard that types very fast and ends with Enter. Keys typed less than
 * `maxGapMs` apart are collected; Enter after at least `minLength` of them is a scan. Typing in a field
 * (input, textarea, select, contenteditable) is left alone: the field handles its own Enter.
 */
export function useBarcodeScanner(
  onScan: (code: string) => void,
  { minLength = 6, maxGapMs = 50 }: { minLength?: number; maxGapMs?: number } = {},
) {
  let buffer = ''
  let lastKeyAt = 0

  function isEditable(target: EventTarget | null): boolean {
    if (!(target instanceof HTMLElement)) return false
    return (
      target.isContentEditable ||
      target instanceof HTMLInputElement ||
      target instanceof HTMLTextAreaElement ||
      target instanceof HTMLSelectElement
    )
  }

  function onKeydown(event: KeyboardEvent): void {
    if (isEditable(event.target) || event.ctrlKey || event.altKey || event.metaKey) return

    const now = performance.now()
    if (now - lastKeyAt > maxGapMs) buffer = ''
    lastKeyAt = now

    if (event.key === 'Enter') {
      if (buffer.length >= minLength) {
        event.preventDefault()
        onScan(buffer)
      }
      buffer = ''
      return
    }

    if (event.key.length === 1) buffer += event.key
  }

  onMounted(() => window.addEventListener('keydown', onKeydown, true))
  onBeforeUnmount(() => window.removeEventListener('keydown', onKeydown, true))
}
