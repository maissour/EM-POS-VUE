<script setup lang="ts">
import { faArrowLeft, faHouse, faUserLock } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'

import StatusScreen from '@/components/layout/StatusScreen.vue'
import { Button } from '@/components/ui/button'
import { useGoBack } from '@/composables/useGoBack'

/** Shown to a signed-in user who opens a page their role does not allow (route meta.roles). */
const { t } = useI18n()
const goBack = useGoBack(() => ({ name: 'home' }))
</script>

<template>
  <StatusScreen
    :icon="faUserLock"
    :code="t('forbidden.code')"
    :title="t('forbidden.title')"
    :description="t('forbidden.description')"
  >
    <template #actions>
      <Button variant="outline" size="lg" class="h-10 px-4" @click="goBack">
        <FontAwesomeIcon :icon="faArrowLeft" class="rtl:-scale-x-100" />
        {{ t('common.goBack') }}
      </Button>
      <Button as-child size="lg" class="h-10 px-4">
        <RouterLink :to="{ name: 'home' }">
          <FontAwesomeIcon :icon="faHouse" />
          {{ t('common.backToHome') }}
        </RouterLink>
      </Button>
    </template>
  </StatusScreen>
</template>
