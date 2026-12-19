<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faCircleExclamation } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import type { ErrorMessage } from '@/lib/api/describeError'

/** Form-level error and the "too many attempts" countdown (HTTP 429 Retry-After). */
defineProps<{ error: ErrorMessage | null; retryIn: number }>()

const { t } = useI18n()
</script>

<template>
  <Alert v-if="error" variant="destructive" aria-live="assertive">
    <FontAwesomeIcon :icon="faCircleExclamation" />
    <AlertTitle>{{ error.title }}</AlertTitle>
    <AlertDescription>{{ error.message }}</AlertDescription>
  </Alert>

  <Alert v-if="retryIn > 0" variant="destructive" aria-live="polite">
    <FontAwesomeIcon :icon="faCircleExclamation" />
    <AlertTitle>{{ t('errors.tooManyAttemptsTitle') }}</AlertTitle>
    <AlertDescription>{{ t('errors.tooManyAttempts', retryIn) }}</AlertDescription>
  </Alert>
</template>
