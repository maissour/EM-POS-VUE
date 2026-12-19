<script setup lang="ts">
/**
 * Decorative "digital" background made only with CSS (no image): it stays sharp at any screen size.
 * Layers: deep-blue glow, dot matrix, radar rings with a rotating sweep, a moving perspective grid,
 * and pulsing nodes. Animations stop when the user prefers reduced motion.
 */

/** Small deterministic PRNG so the layout is the same on every load. */
function createRandom(seed: number): () => number {
  let state = seed
  return () => {
    state = (state * 1664525 + 1013904223) % 4294967296
    return state / 4294967296
  }
}

const random = createRandom(7)

const nodes = Array.from({ length: 12 }, (_, index) => ({
  id: index,
  style: {
    '--x': `${(8 + random() * 84).toFixed(1)}%`,
    '--y': `${(8 + random() * 70).toFixed(1)}%`,
    '--d': `${(-random() * 4).toFixed(2)}s`,
  },
}))
</script>

<template>
  <div class="digital" aria-hidden="true">
    <div class="glow" />
    <div class="dots" />

    <div class="radar">
      <span v-for="ring in 4" :key="ring" class="ring" :style="{ '--i': ring }" />
      <span class="sweep" />
      <span class="core" />
    </div>

    <div class="floor">
      <div class="plane" />
    </div>

    <span v-for="node in nodes" :key="node.id" class="node" :style="node.style" />

    <div class="scanline" />
    <div class="vignette" />
  </div>
</template>

<style scoped>
.digital {
  --cyan: 125 211 252;
  --sky: 56 189 248;
  --blue: 37 99 235;

  position: absolute;
  inset: 0;
  overflow: hidden;
  isolation: isolate;
  background: radial-gradient(ellipse 90% 70% at 50% 42%, #0a2357 0%, #050c24 50%, #02040c 100%);
}

.digital > * {
  position: absolute;
  pointer-events: none;
}

/* Central light source. */
.glow {
  top: 42%;
  left: 50%;
  width: 70%;
  aspect-ratio: 1;
  translate: -50% -50%;
  background: radial-gradient(
    circle,
    rgb(var(--sky) / 0.38) 0%,
    rgb(var(--blue) / 0.14) 38%,
    transparent 68%
  );
  filter: blur(12px);
  animation: breathe 9s ease-in-out infinite;
}

/* Dot matrix, fading towards the edges. */
.dots {
  inset: 0;
  background-image: radial-gradient(rgb(var(--cyan) / 0.32) 1px, transparent 1.6px);
  background-size: 24px 24px;
  mask-image: radial-gradient(ellipse 75% 65% at 50% 42%, #000 15%, transparent 75%);
}

/* Concentric rings and a rotating sweep around the light source. */
.radar {
  top: 42%;
  left: 50%;
  width: min(78%, 640px);
  aspect-ratio: 1;
  translate: -50% -50%;
}

.ring {
  position: absolute;
  inset: calc((4 - var(--i)) * 12.5%);
  border: 1px solid rgb(var(--sky) / 0.35);
  border-radius: 50%;
  opacity: calc(1.1 - var(--i) * 0.2);
}

.ring:nth-child(2) {
  border-style: dashed;
  animation: spin 60s linear infinite;
}

.ring:nth-child(4) {
  border-color: rgb(var(--cyan) / 0.6);
  animation: ripple 6s ease-out infinite;
}

.sweep {
  position: absolute;
  inset: 0;
  border-radius: 50%;
  /* Bright leading edge fading out behind it, like a radar beam. */
  background: conic-gradient(transparent 0deg 260deg, rgb(var(--sky) / 0.3) 360deg);
  mask-image: radial-gradient(circle, #000 30%, transparent 70%);
  animation: spin 7s linear infinite;
}

.core {
  position: absolute;
  top: 50%;
  left: 50%;
  width: 10px;
  aspect-ratio: 1;
  translate: -50% -50%;
  border-radius: 50%;
  background: rgb(var(--cyan));
  box-shadow:
    0 0 12px 3px rgb(var(--sky) / 0.9),
    0 0 48px 12px rgb(var(--blue) / 0.6);
}

/* Perspective grid floor moving towards the viewer. */
.floor {
  inset: 55% -40% 0;
  perspective: 420px;
  mask-image: linear-gradient(to top, #000 15%, transparent 95%);
}

.plane {
  position: absolute;
  inset: -48px 0 0;
  background-image:
    linear-gradient(rgb(var(--sky) / 0.4) 1px, transparent 1px),
    linear-gradient(90deg, rgb(var(--sky) / 0.4) 1px, transparent 1px);
  background-size: 48px 48px;
  transform-origin: 50% 100%;
  transform: rotateX(62deg);
  animation: advance 2.4s linear infinite;
}

/* Pulsing nodes on the dot matrix. */
.node {
  top: var(--y);
  left: var(--x);
  width: 5px;
  height: 5px;
  translate: -50% -50%;
  border-radius: 50%;
  background: rgb(var(--cyan));
  box-shadow: 0 0 10px 2px rgb(var(--sky) / 0.7);
  animation: blink 4s ease-in-out var(--d) infinite;
}

.node::after {
  content: '';
  position: absolute;
  inset: -2px;
  border: 1px solid rgb(var(--cyan) / 0.7);
  border-radius: 50%;
  animation: ping 4s ease-out var(--d) infinite;
}

/* Slow horizontal scan line. */
.scanline {
  left: 0;
  right: 0;
  top: 0;
  height: 120px;
  background: linear-gradient(to bottom, transparent, rgb(var(--sky) / 0.07), transparent);
  animation: scan 11s linear infinite;
}

.vignette {
  inset: 0;
  background: radial-gradient(ellipse 85% 80% at 50% 45%, transparent 55%, rgb(2 4 12 / 0.85));
}

@keyframes breathe {
  50% {
    opacity: 0.7;
    scale: 1.08;
  }
}

@keyframes spin {
  to {
    rotate: 360deg;
  }
}

@keyframes ripple {
  from {
    scale: 0.55;
    opacity: 1;
  }
  to {
    scale: 1.15;
    opacity: 0;
  }
}

@keyframes advance {
  to {
    translate: 0 48px;
  }
}

@keyframes blink {
  0%,
  100% {
    opacity: 0.25;
  }
  50% {
    opacity: 1;
  }
}

@keyframes ping {
  0% {
    scale: 1;
    opacity: 0.8;
  }
  60%,
  100% {
    scale: 4;
    opacity: 0;
  }
}

@keyframes scan {
  from {
    translate: 0 -120px;
  }
  to {
    translate: 0 100vh;
  }
}

@media (prefers-reduced-motion: reduce) {
  .digital *,
  .digital *::after {
    animation: none !important;
  }

  .scanline {
    display: none;
  }
}
</style>
