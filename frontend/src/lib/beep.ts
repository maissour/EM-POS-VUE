/**
 * Short till sounds (Web Audio, no file to load): a high beep when an item is added, a low one when a
 * barcode is unknown. Silently does nothing where audio is unavailable or not yet allowed.
 */
let context: AudioContext | null = null

export function beep(kind: 'ok' | 'error' = 'ok'): void {
  try {
    context ??= new AudioContext()
    const oscillator = context.createOscillator()
    const gain = context.createGain()
    oscillator.type = 'square'
    oscillator.frequency.value = kind === 'ok' ? 1760 : 220
    gain.gain.value = 0.04
    oscillator.connect(gain).connect(context.destination)
    const duration = kind === 'ok' ? 0.07 : 0.25
    oscillator.start()
    oscillator.stop(context.currentTime + duration)
  } catch {
    // No audio: the on-screen message is enough.
  }
}
