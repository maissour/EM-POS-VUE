<script setup lang="ts">
import { faArrowLeft, faRightToBracket, faShieldHalved } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'

import StatusScreen from '@/components/layout/StatusScreen.vue'
import { Button } from '@/components/ui/button'
import { useGoBack } from '@/composables/useGoBack'

const { t } = useI18n()
const goBack = useGoBack(() => ({ name: 'login' }))
</script>

<template>
  <StatusScreen
    :icon="faShieldHalved"
    :code="t('unauthorized.code')"
    :title="t('unauthorized.title')"
    :description="t('unauthorized.description')"
  >
    <div
      class="mt-8 w-full max-w-md rounded-xl border bg-card/70 p-4 text-start text-sm text-muted-foreground backdrop-blur"
    >
      <p class="font-medium text-foreground">{{ t('unauthorized.whatToDo') }}</p>
      <ul class="mt-2 space-y-1.5">
        <li>{{ t('unauthorized.tipSignIn') }}</li>
        <li>{{ t('unauthorized.tipSession') }}</li>
      </ul>
    </div>

    <template #actions>
      <Button variant="outline" size="lg" class="h-10 px-4" @click="goBack">
        <FontAwesomeIcon :icon="faArrowLeft" class="rtl:-scale-x-100" />
        {{ t('common.goBack') }}
      </Button>
      <Button as-child size="lg" class="h-10 px-4">
        <RouterLink :to="{ name: 'login' }">
          <FontAwesomeIcon :icon="faRightToBracket" class="rtl:-scale-x-100" />
          {{ t('common.signIn') }}
        </RouterLink>
      </Button>
    </template>
  </StatusScreen>
</template>
