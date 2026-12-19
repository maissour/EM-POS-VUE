<script setup lang="ts">
import { computed } from 'vue'
import {
  faArrowLeft,
  faCompass,
  faHouse,
  faRightToBracket,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { RouterLink, useRoute } from 'vue-router'
import { useI18n } from 'vue-i18n'

import StatusScreen from '@/components/layout/StatusScreen.vue'
import { Button } from '@/components/ui/button'
import { useGoBack } from '@/composables/useGoBack'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const route = useRoute()
const auth = useAuthStore()

const home = computed(() =>
  auth.isAuthenticated
    ? { to: { name: 'home' }, label: t('common.backToHome'), icon: faHouse, flip: false }
    : {
        to: { name: 'login' },
        label: t('common.backToSignIn'),
        icon: faRightToBracket,
        flip: true,
      },
)

const goBack = useGoBack(() => home.value.to)

// Rendered as text (escaped by Vue), never as HTML; truncated so a crafted URL cannot flood the page.
const requestedPath = computed(() => {
  const path = route.path
  return path.length > 80 ? `${path.slice(0, 77)}...` : path
})
</script>

<template>
  <StatusScreen
    :icon="faCompass"
    :code="t('notFound.code')"
    :title="t('notFound.title')"
    :description="t('notFound.description')"
  >
    <template #hero>
      <div class="relative mb-6 select-none" aria-hidden="true">
        <p
          class="bg-linear-to-b from-foreground to-foreground/10 bg-clip-text text-[7rem] leading-none font-bold tracking-tighter text-transparent sm:text-[9rem]"
        >
          404
        </p>
        <div
          class="absolute top-1/2 left-1/2 flex size-14 -translate-x-1/2 -translate-y-1/2 items-center justify-center rounded-2xl bg-card text-foreground shadow-sm ring-1 ring-foreground/10"
        >
          <FontAwesomeIcon :icon="faCompass" class="size-6" />
        </div>
      </div>
    </template>

    <p
      class="mt-6 max-w-full truncate rounded-lg border bg-muted/60 px-3 py-1.5 font-mono text-xs text-muted-foreground"
      :title="route.path"
      dir="ltr"
    >
      {{ requestedPath }}
    </p>

    <template #actions>
      <Button variant="outline" size="lg" class="h-10 px-4" @click="goBack">
        <FontAwesomeIcon :icon="faArrowLeft" class="rtl:-scale-x-100" />
        {{ t('common.goBack') }}
      </Button>
      <Button as-child size="lg" class="h-10 px-4">
        <RouterLink :to="home.to">
          <FontAwesomeIcon :icon="home.icon" :class="{ 'rtl:-scale-x-100': home.flip }" />
          {{ home.label }}
        </RouterLink>
      </Button>
    </template>
  </StatusScreen>
</template>
