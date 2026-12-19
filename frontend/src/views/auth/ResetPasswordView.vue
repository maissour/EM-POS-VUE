<script setup lang="ts">
import { onBeforeUnmount, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import {
  faArrowLeft,
  faCheck,
  faLinkSlash,
  faLockOpen,
  faPaperPlane,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import AuthLink from '@/components/auth/AuthLink.vue'
import FormAlerts from '@/components/auth/FormAlerts.vue'
import PasswordInput from '@/components/auth/PasswordInput.vue'
import PasswordRequirements from '@/components/auth/PasswordRequirements.vue'
import AuthLayout from '@/components/layout/AuthLayout.vue'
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
import { validateNewPassword, validatePasswordConfirmation } from '@/lib/validation'
import { authService } from '@/services/auth.service'
import { useAuthStore } from '@/stores/auth'
import { AUTH_LIMITS } from '@/types/auth'

/** Backend tokens are base64url; anything else cannot be valid, so it is rejected without a request. */
const TOKEN_PATTERN = new RegExp(`^[A-Za-z0-9_-]{20,${AUTH_LIMITS.resetTokenMaxLength}}$`)

const { t } = useI18n()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const lockout = useCountdown()

const token = ref<string | null>(readToken())
const form = reactive({ password: '', confirmPassword: '' })
const fieldErrors = reactive<{ password: string[]; confirmPassword: string[] }>({
  password: [],
  confirmPassword: [],
})
const formError = ref<ErrorMessage | null>(null)
const submitting = ref(false)

const passwordInput = useTemplateRef<{ focus: () => void }>('passwordInput')
const confirmInput = useTemplateRef<{ focus: () => void }>('confirmInput')

let controller: AbortController | null = null

/** From the emailed link (?token=...), or from history state after the URL was cleaned (page reload). */
function readToken(): string | null {
  const fromQuery = route.query.token
  const fromState: unknown = window.history.state?.resetToken
  const value = typeof fromQuery === 'string' ? fromQuery : fromState
  return typeof value === 'string' && TOKEN_PATTERN.test(value) ? value : null
}

onMounted(() => {
  if (route.query.token !== undefined) {
    // Take the token out of the address bar and browser history (screenshots, shared URLs, history sync).
    // It stays in this tab's history state so a reload keeps working.
    void router.replace({ query: {}, state: { resetToken: token.value } })
  }
  passwordInput.value?.focus()
})

onBeforeUnmount(() => controller?.abort())

function validate(): boolean {
  fieldErrors.password = validateNewPassword(form.password)
  fieldErrors.confirmPassword = validatePasswordConfirmation(form.password, form.confirmPassword)

  if (fieldErrors.password.length) {
    passwordInput.value?.focus()
  } else if (fieldErrors.confirmPassword.length) {
    confirmInput.value?.focus()
  }

  return fieldErrors.password.length === 0 && fieldErrors.confirmPassword.length === 0
}

async function onSubmit(): Promise<void> {
  if (!token.value || submitting.value || lockout.isActive.value) return

  formError.value = null
  if (!validate()) return

  submitting.value = true
  controller = new AbortController()

  try {
    await authService.resetPassword(
      { token: token.value, newPassword: form.password },
      controller.signal,
    )
    form.password = ''
    form.confirmPassword = ''
    token.value = null

    // Every session was revoked by the backend, including this browser's if it was signed in.
    if (auth.isAuthenticated) await auth.logout()

    await router.replace({ name: 'login', query: { notice: 'password-reset' } })
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    controller = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('resetPassword.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  if (error.status === 429) {
    lockout.start(error.retryAfterSeconds ?? 60)
    return
  }

  if (error.status === 400) {
    fieldErrors.password = error.fieldErrors('newPassword')
    if (fieldErrors.password.length) {
      passwordInput.value?.focus()
    } else {
      // Invalid, expired or already used link.
      token.value = null
    }
    return
  }

  formError.value = {
    title: t('resetPassword.failedTitle'),
    message: t('errors.serverError'),
  }
}

function clearFieldError(field: 'password' | 'confirmPassword'): void {
  if (fieldErrors[field].length) fieldErrors[field] = []
}
</script>

<template>
  <AuthLayout>
    <Card class="gap-6 py-6 shadow-sm">
      <!-- Valid-looking link: choose the new password -->
      <template v-if="token">
        <CardHeader class="px-6">
          <div
            class="mb-2 flex size-11 items-center justify-center rounded-xl bg-muted text-foreground ring-1 ring-border"
          >
            <FontAwesomeIcon :icon="faLockOpen" class="size-5" />
          </div>
          <CardTitle class="text-2xl font-semibold tracking-tight">{{
            t('resetPassword.title')
          }}</CardTitle>
          <CardDescription>{{ t('resetPassword.description') }}</CardDescription>
        </CardHeader>

        <CardContent class="px-6">
          <form novalidate class="flex flex-col gap-6" @submit.prevent="onSubmit">
            <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

            <FieldGroup class="gap-5">
              <Field :data-invalid="fieldErrors.password.length > 0">
                <FieldLabel for="password">{{ t('common.newPassword') }}</FieldLabel>
                <PasswordInput
                  id="password"
                  ref="passwordInput"
                  v-model="form.password"
                  name="newPassword"
                  autocomplete="new-password"
                  :placeholder="t('common.newPasswordPlaceholder')"
                  :disabled="submitting"
                  :invalid="fieldErrors.password.length > 0"
                  :describedby="
                    fieldErrors.password.length
                      ? 'password-error password-requirements'
                      : 'password-requirements'
                  "
                  @input="clearFieldError('password')"
                />
                <FieldError id="password-error" :errors="fieldErrors.password" />
                <PasswordRequirements id="password-requirements" :password="form.password" />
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
              class="h-10 w-full"
              :disabled="submitting || lockout.isActive.value"
              :aria-busy="submitting"
            >
              <Spinner v-if="submitting" />
              <FontAwesomeIcon v-else :icon="faCheck" />
              {{ submitting ? t('common.saving') : t('resetPassword.submit') }}
            </Button>
          </form>
        </CardContent>
      </template>

      <!-- Missing, malformed, expired or already used link -->
      <template v-else>
        <CardHeader class="px-6">
          <div
            class="mb-2 flex size-11 items-center justify-center rounded-xl bg-destructive/10 text-destructive ring-1 ring-destructive/20"
          >
            <FontAwesomeIcon :icon="faLinkSlash" class="size-5" />
          </div>
          <CardTitle class="text-2xl font-semibold tracking-tight">{{
            t('resetPassword.invalidTitle')
          }}</CardTitle>
          <CardDescription>{{ t('resetPassword.invalidDescription') }}</CardDescription>
        </CardHeader>

        <CardContent class="px-6" aria-live="polite">
          <Button as-child size="lg" class="h-10 w-full">
            <RouterLink :to="{ name: 'forgot-password' }">
              <FontAwesomeIcon :icon="faPaperPlane" />
              {{ t('resetPassword.requestNew') }}
            </RouterLink>
          </Button>
        </CardContent>
      </template>

      <CardFooter class="justify-center border-t px-6 pt-6">
        <AuthLink :to="{ name: 'login' }" muted class="flex items-center gap-2 text-sm">
          <FontAwesomeIcon :icon="faArrowLeft" class="size-3.5 rtl:-scale-x-100" />
          {{ t('common.backToSignIn') }}
        </AuthLink>
      </CardFooter>
    </Card>
  </AuthLayout>
</template>
