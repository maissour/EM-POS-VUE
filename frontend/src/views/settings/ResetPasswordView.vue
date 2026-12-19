<script setup lang="ts">
import { onBeforeUnmount, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { faCheck, faCircleCheck, faCircleInfo } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import FormAlerts from '@/components/auth/FormAlerts.vue'
import PasswordInput from '@/components/auth/PasswordInput.vue'
import PasswordRequirements from '@/components/auth/PasswordRequirements.vue'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import {
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import { Field, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Spinner } from '@/components/ui/spinner'
import { useCountdown } from '@/composables/useCountdown'
import { describeCommonError, isAbortError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import {
  validateNewPassword,
  validatePasswordConfirmation,
  validatePasswordPresent,
} from '@/lib/validation'
import { useAuthStore } from '@/stores/auth'

/**
 * Settings > Reset password: the signed-in user sets a new password through
 * POST /api/auth/change-password. The backend asks for the current password (so someone using an
 * unlocked computer cannot take over the account), signs out every other device and keeps this one.
 */
type FieldName = 'currentPassword' | 'newPassword' | 'confirmPassword'
type Focusable = { focus: () => void }

const FIELDS: FieldName[] = ['currentPassword', 'newPassword', 'confirmPassword']

const { t } = useI18n()
const auth = useAuthStore()
const lockout = useCountdown()

const form = reactive({ currentPassword: '', newPassword: '', confirmPassword: '' })
const fieldErrors = reactive<Record<FieldName, string[]>>({
  currentPassword: [],
  newPassword: [],
  confirmPassword: [],
})
const formError = ref<ErrorMessage | null>(null)
const success = ref(false)
const submitting = ref(false)

const inputs: Record<FieldName, Readonly<{ value: Focusable | null }>> = {
  currentPassword: useTemplateRef<Focusable>('currentInput'),
  newPassword: useTemplateRef<Focusable>('newInput'),
  confirmPassword: useTemplateRef<Focusable>('confirmInput'),
}

let controller: AbortController | null = null

onBeforeUnmount(() => controller?.abort())

function focusFirstError(): void {
  const first = FIELDS.find((field) => fieldErrors[field].length > 0)
  if (first) inputs[first].value?.focus()
}

function validate(): boolean {
  fieldErrors.currentPassword = validatePasswordPresent(form.currentPassword)
  fieldErrors.newPassword = validateNewPassword(form.newPassword)
  if (!fieldErrors.newPassword.length && form.newPassword === form.currentPassword) {
    fieldErrors.newPassword = [t('validation.passwordMustDiffer')]
  }
  fieldErrors.confirmPassword = validatePasswordConfirmation(form.newPassword, form.confirmPassword)

  focusFirstError()
  return FIELDS.every((field) => fieldErrors[field].length === 0)
}

async function onSubmit(): Promise<void> {
  if (submitting.value || lockout.isActive.value) return

  formError.value = null
  success.value = false
  if (!validate()) return

  submitting.value = true
  controller = new AbortController()

  try {
    await auth.changePassword(
      { currentPassword: form.currentPassword, newPassword: form.newPassword },
      controller.signal,
    )
    form.currentPassword = ''
    form.newPassword = ''
    form.confirmPassword = ''
    success.value = true
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    controller = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('settings.resetPassword.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  if (error.status === 429) {
    lockout.start(error.retryAfterSeconds ?? 60)
    return
  }

  if (error.status === 400) {
    fieldErrors.currentPassword = error.fieldErrors('currentPassword')
    fieldErrors.newPassword = error.fieldErrors('newPassword')

    // Business-rule failures come back as a plain (English) detail message, not per-field errors:
    // recognise them and show the message in the current language.
    const detail = error.problem?.detail ?? ''
    if (/current password/i.test(detail)) {
      fieldErrors.currentPassword = [t('validation.currentPasswordIncorrect')]
      form.currentPassword = ''
    } else if (/different/i.test(detail)) {
      fieldErrors.newPassword = [t('validation.passwordMustDiffer')]
    }

    if (FIELDS.some((field) => fieldErrors[field].length > 0)) {
      // After the re-render that re-enables the inputs (a disabled input cannot take focus).
      setTimeout(focusFirstError)
    } else {
      formError.value = {
        title: t('settings.resetPassword.failedTitle'),
        message: t('settings.resetPassword.invalid'),
      }
    }
    return
  }

  // 401 is handled globally: the session ended, so the app returns to the sign-in page.
  formError.value = {
    title: t('settings.resetPassword.failedTitle'),
    message: t('errors.serverError'),
  }
}

function clearFieldError(field: FieldName): void {
  if (fieldErrors[field].length) fieldErrors[field] = []
}
</script>

<template>
  <Card class="gap-6 py-6 shadow-sm">
    <CardHeader class="px-6">
      <CardTitle class="text-xl font-semibold tracking-tight">{{
        t('settings.resetPassword.title')
      }}</CardTitle>
      <CardDescription>{{ t('settings.resetPassword.description') }}</CardDescription>
    </CardHeader>

    <CardContent class="px-6">
      <form novalidate class="flex flex-col gap-6" @submit.prevent="onSubmit">
        <Alert
          v-if="success"
          class="border-emerald-500/30 bg-emerald-500/5 text-emerald-700 dark:text-emerald-400"
          aria-live="polite"
        >
          <FontAwesomeIcon :icon="faCircleCheck" />
          <AlertTitle>{{ t('settings.resetPassword.successTitle') }}</AlertTitle>
          <AlertDescription class="text-emerald-700/90 dark:text-emerald-400/90">
            {{ t('settings.resetPassword.success') }}
          </AlertDescription>
        </Alert>

        <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

        <!-- Lets password managers know which account this form belongs to. -->
        <input
          type="text"
          name="username"
          autocomplete="username"
          :value="auth.user?.email ?? ''"
          class="hidden"
          tabindex="-1"
          aria-hidden="true"
          readonly
        />

        <!-- Two columns on large screens: current password, then new and confirmation side by side. -->
        <FieldGroup class="gap-5 lg:grid lg:grid-cols-2 lg:items-start lg:gap-x-6">
          <Field :data-invalid="fieldErrors.currentPassword.length > 0">
            <FieldLabel for="current-password">{{
              t('settings.resetPassword.currentPassword')
            }}</FieldLabel>
            <PasswordInput
              id="current-password"
              ref="currentInput"
              v-model="form.currentPassword"
              name="currentPassword"
              autocomplete="current-password"
              :placeholder="t('settings.resetPassword.currentPlaceholder')"
              :disabled="submitting"
              :invalid="fieldErrors.currentPassword.length > 0"
              :describedby="
                fieldErrors.currentPassword.length ? 'current-password-error' : undefined
              "
              @input="clearFieldError('currentPassword')"
            />
            <FieldError id="current-password-error" :errors="fieldErrors.currentPassword" />
          </Field>

          <Field :data-invalid="fieldErrors.newPassword.length > 0" class="lg:col-start-1">
            <FieldLabel for="new-password">{{ t('common.newPassword') }}</FieldLabel>
            <PasswordInput
              id="new-password"
              ref="newInput"
              v-model="form.newPassword"
              name="newPassword"
              autocomplete="new-password"
              :placeholder="t('common.newPasswordPlaceholder')"
              :disabled="submitting"
              :invalid="fieldErrors.newPassword.length > 0"
              :describedby="
                fieldErrors.newPassword.length
                  ? 'new-password-error new-password-requirements'
                  : 'new-password-requirements'
              "
              @input="clearFieldError('newPassword')"
            />
            <FieldError id="new-password-error" :errors="fieldErrors.newPassword" />
            <PasswordRequirements id="new-password-requirements" :password="form.newPassword" />
          </Field>

          <Field :data-invalid="fieldErrors.confirmPassword.length > 0">
            <FieldLabel for="confirm-password">{{ t('common.confirmNewPassword') }}</FieldLabel>
            <PasswordInput
              id="confirm-password"
              ref="confirmInput"
              v-model="form.confirmPassword"
              name="confirmPassword"
              autocomplete="new-password"
              :placeholder="t('common.repeatNewPasswordPlaceholder')"
              :disabled="submitting"
              :invalid="fieldErrors.confirmPassword.length > 0"
              :describedby="
                fieldErrors.confirmPassword.length ? 'confirm-password-error' : undefined
              "
              @input="clearFieldError('confirmPassword')"
            />
            <FieldError id="confirm-password-error" :errors="fieldErrors.confirmPassword" />
          </Field>
        </FieldGroup>

        <Button
          type="submit"
          size="lg"
          class="h-10 w-full sm:w-auto sm:self-start"
          :disabled="submitting || lockout.isActive.value"
          :aria-busy="submitting"
        >
          <Spinner v-if="submitting" />
          <FontAwesomeIcon v-else :icon="faCheck" />
          {{ submitting ? t('common.saving') : t('settings.resetPassword.submit') }}
        </Button>
      </form>
    </CardContent>

    <CardFooter class="border-t px-6 pt-6">
      <p class="flex items-start gap-2 text-xs text-muted-foreground">
        <FontAwesomeIcon :icon="faCircleInfo" class="mt-0.5 size-3.5 shrink-0" />
        {{ t('settings.resetPassword.footer') }}
      </p>
    </CardFooter>
  </Card>
</template>
