<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import {
  faCircleCheck,
  faEnvelope,
  faRightToBracket,
  faShieldHalved,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import AuthLink from '@/components/auth/AuthLink.vue'
import FormAlerts from '@/components/auth/FormAlerts.vue'
import IconInput from '@/components/auth/IconInput.vue'
import PasswordInput from '@/components/auth/PasswordInput.vue'
import AuthLayout from '@/components/layout/AuthLayout.vue'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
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
import { describeCommonError, isAbortError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { validateEmail, validatePasswordPresent } from '@/lib/validation'
import { useCountdown } from '@/composables/useCountdown'
import { useAuthStore } from '@/stores/auth'
import { AUTH_LIMITS } from '@/types/auth'

/** Messages shown after being redirected here by the reset-password page (?notice=). */
const NOTICES = {
  'password-reset': { title: 'login.passwordResetTitle', message: 'login.passwordReset' },
} as const
type NoticeKey = keyof typeof NOTICES

const { t } = useI18n()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const lockout = useCountdown()

const form = reactive({ email: '', password: '', rememberMe: false })
const fieldErrors = reactive<{ email: string[]; password: string[] }>({ email: [], password: [] })
const formError = ref<ErrorMessage | null>(null)
const notice = ref<NoticeKey | null>(null)
const submitting = ref(false)

const emailInput = useTemplateRef<{ focus: () => void }>('emailInput')
const passwordInput = useTemplateRef<{ focus: () => void }>('passwordInput')

let controller: AbortController | null = null

onMounted(() => {
  const key = typeof route.query.notice === 'string' ? route.query.notice : ''
  notice.value = Object.hasOwn(NOTICES, key) ? (key as NoticeKey) : null

  // Email handed over in history state (never in the URL) by the register / reset pages.
  const email: unknown = window.history.state?.email
  if (typeof email === 'string' && email.length <= AUTH_LIMITS.emailMaxLength) {
    form.email = email
  }

  if (route.query.notice !== undefined) {
    // Remove the query so a reload or a shared URL does not show the message again.
    void router.replace({ query: {} })
  }

  if (form.email) {
    passwordInput.value?.focus()
  } else {
    emailInput.value?.focus()
  }
})

onBeforeUnmount(() => controller?.abort())

function validate(): boolean {
  fieldErrors.email = validateEmail(form.email)
  fieldErrors.password = validatePasswordPresent(form.password)

  if (fieldErrors.email.length) {
    emailInput.value?.focus()
  } else if (fieldErrors.password.length) {
    passwordInput.value?.focus()
  }

  return fieldErrors.email.length === 0 && fieldErrors.password.length === 0
}

async function onSubmit(): Promise<void> {
  if (submitting.value || lockout.isActive.value) return

  formError.value = null
  notice.value = null
  if (!validate()) return

  submitting.value = true
  controller = new AbortController()

  try {
    await auth.login(
      { email: form.email, password: form.password, rememberMe: form.rememberMe },
      controller.signal,
    )
    form.password = ''
    await router.replace({ name: 'home' })
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    controller = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('login.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  switch (error.status) {
    case 400:
      fieldErrors.email = error.fieldErrors('email')
      fieldErrors.password = error.fieldErrors('password')
      if (!fieldErrors.email.length && !fieldErrors.password.length) {
        formError.value = {
          title: t('login.invalidRequestTitle'),
          message: t('login.invalidRequest'),
        }
      }
      break
    case 401:
      // Same message for unknown email and wrong password (the backend does not reveal which).
      form.password = ''
      // After the re-render that re-enables the inputs (a disabled input cannot take focus).
      void nextTick(() => passwordInput.value?.focus())
      formError.value = {
        title: t('login.invalidCredentialsTitle'),
        message: t('login.invalidCredentials'),
      }
      break
    case 429:
      lockout.start(error.retryAfterSeconds ?? 60)
      break
    default:
      formError.value = {
        title: t('login.failedTitle'),
        message: t('errors.serverError'),
      }
  }
}

function clearFieldError(field: 'email' | 'password'): void {
  if (fieldErrors[field].length) fieldErrors[field] = []
}

function onRememberMeChange(value: boolean | 'indeterminate'): void {
  form.rememberMe = value === true
}
</script>

<template>
  <AuthLayout>
    <Card class="gap-6 py-6 shadow-sm">
      <CardHeader class="px-6">
        <CardTitle class="text-2xl font-semibold tracking-tight">{{ t('login.title') }}</CardTitle>
        <CardDescription>{{ t('login.description') }}</CardDescription>
      </CardHeader>

      <CardContent class="px-6">
        <form novalidate class="flex flex-col gap-6" @submit.prevent="onSubmit">
          <Alert
            v-if="notice"
            class="border-emerald-500/30 bg-emerald-500/5 text-emerald-700 dark:text-emerald-400"
            aria-live="polite"
          >
            <FontAwesomeIcon :icon="faCircleCheck" />
            <AlertTitle>{{ t(NOTICES[notice].title) }}</AlertTitle>
            <AlertDescription class="text-emerald-700/90 dark:text-emerald-400/90">
              {{ t(NOTICES[notice].message) }}
            </AlertDescription>
          </Alert>

          <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

          <FieldGroup class="gap-5">
            <Field :data-invalid="fieldErrors.email.length > 0">
              <FieldLabel for="email">{{ t('common.email') }}</FieldLabel>
              <IconInput
                id="email"
                ref="emailInput"
                v-model="form.email"
                :icon="faEnvelope"
                type="email"
                name="email"
                inputmode="email"
                autocomplete="username"
                autocapitalize="none"
                spellcheck="false"
                placeholder="name@example.com"
                :maxlength="AUTH_LIMITS.emailMaxLength"
                :disabled="submitting"
                :aria-invalid="fieldErrors.email.length > 0"
                :aria-describedby="fieldErrors.email.length ? 'email-error' : undefined"
                required
                @input="clearFieldError('email')"
              />
              <FieldError id="email-error" :errors="fieldErrors.email" />
            </Field>

            <Field :data-invalid="fieldErrors.password.length > 0">
              <div class="flex items-center justify-between gap-2">
                <FieldLabel for="password">{{ t('common.password') }}</FieldLabel>
                <AuthLink :to="{ name: 'forgot-password' }" muted class="text-sm">
                  {{ t('login.forgotPassword') }}
                </AuthLink>
              </div>
              <PasswordInput
                id="password"
                ref="passwordInput"
                v-model="form.password"
                autocomplete="current-password"
                :placeholder="t('login.passwordPlaceholder')"
                :disabled="submitting"
                :invalid="fieldErrors.password.length > 0"
                :describedby="fieldErrors.password.length ? 'password-error' : undefined"
                @input="clearFieldError('password')"
              />
              <FieldError id="password-error" :errors="fieldErrors.password" />
            </Field>

            <!-- relative: keeps the checkbox's hidden form input inside the field (in RTL it would
                 otherwise stick out of the page edge and add a horizontal scrollbar). -->
            <Field orientation="horizontal" class="relative">
              <Checkbox
                id="remember-me"
                name="rememberMe"
                :model-value="form.rememberMe"
                :disabled="submitting"
                @update:model-value="onRememberMeChange"
              />
              <FieldLabel for="remember-me" class="font-normal">{{
                t('login.rememberMe')
              }}</FieldLabel>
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
            <FontAwesomeIcon v-else :icon="faRightToBracket" class="rtl:-scale-x-100" />
            {{ submitting ? t('login.submitting') : t('login.submit') }}
          </Button>
        </form>
      </CardContent>

      <CardFooter class="justify-center border-t px-6 pt-6">
        <p class="flex items-center gap-2 text-xs text-muted-foreground">
          <FontAwesomeIcon :icon="faShieldHalved" class="size-3.5" />
          {{ t('login.footer') }}
        </p>
      </CardFooter>
    </Card>
  </AuthLayout>
</template>
