import { computed, onBeforeUnmount, ref } from 'vue'

/** A seconds countdown (e.g. the Retry-After of a 429), stopped automatically when the component unmounts. */
export function useCountdown() {
  const remaining = ref(0)
  let timer: ReturnType<typeof setInterval> | null = null

  function stop(): void {
    if (timer) clearInterval(timer)
    timer = null
    if (remaining.value < 0) remaining.value = 0
  }

  function start(seconds: number): void {
    stop()
    remaining.value = Math.max(1, Math.ceil(seconds))
    timer = setInterval(() => {
      remaining.value -= 1
      if (remaining.value <= 0) stop()
    }, 1000)
  }

  onBeforeUnmount(stop)

  return { remaining, isActive: computed(() => remaining.value > 0), start, stop }
}
