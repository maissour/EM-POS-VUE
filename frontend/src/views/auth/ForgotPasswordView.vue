<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { I18nT, useI18n } from 'vue-i18n'
import {
  faArrowLeft,
  faEnvelope,
  faEnvelopeCircleCheck,
  faKey,
  faPaperPlane,
  faRotateRight,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import AuthLink from '@/components/auth/AuthLink.vue'
import FormAlerts from '@/components/auth/FormAlerts.vue'
import IconInput from '@/components/auth/IconInput.vue'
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
import { validateEmail } from '@/lib/validation'
import { authService } from '@/services/auth.service'
import { AUTH_LIMITS } from '@/types/auth'

/** The backend sends at most one email per account per minute. */
const RESEND_COOLDOWN_SECONDS = 60

const { t } = useI18n()
const lockout = useCountdown()
const resendCooldown = useCountdown()

const email = ref('')
const sentTo = ref<string | null>(null)
const emailErrors = ref<string[]>([])
const formError = ref<ErrorMessage | null>(null)
const submitting = ref(false)

const emailInput = useTemplateRef<{ focus: () => void; select: () => void }>('emailInput')

let controller: AbortController | null = null

onMounted(() => emailInput.value?.focus())
onBeforeUnmount(() => controller?.abort())

async function send(): Promise<void> {
  if (submitting.value || lockout.isActive.value) return

  formError.value = null
  emailErrors.value = validateEmail(email.value)
  if (emailErrors.value.length) {
    emailInput.value?.focus()
    return
  }

  submitting.value = true
  controller = new AbortController()

  try {
    const address = email.value.trim()
    await authService.forgotPassword({ email: address }, controller.signal)
    sentTo.value = address
    resendCooldown.start(RESEND_COOLDOWN_SECONDS)
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    controller = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('forgotPassword.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  if (error.status === 429) {
    lockout.start(error.retryAfterSeconds ?? 60)
  } else if (error.status === 404) {
    // No account uses this email: back to the form, with the email selected for correction.
    sentTo.value = null
    formError.value = {
      title: t('forgotPassword.notFoundTitle'),
      message: t('forgotPassword.notFound'),
    }
    emailErrors.value = [t('validation.emailNotRegistered')]
    void nextTick(() => emailInput.value?.select())
  } else if (error.status === 400 && error.fieldErrors('email').length) {
    sentTo.value = null
    emailErrors.value = error.fieldErrors('email')
  } else {
    formError.value = {
      title: t('forgotPassword.failedTitle'),
      message: t('errors.serverError'),
    }
  }
}

function onEmailInput(): void {
  emailErrors.value = []
  // The "Email not found" message is about the previous address: hide it once the user edits it.
  if (formError.value?.title === t('forgotPassword.notFoundTitle')) formError.value = null
}

async function useAnotherEmail(): Promise<void> {
  sentTo.value = null
  formError.value = null
  await nextTick()
  emailInput.value?.focus()
}
</script>

<template>
  <AuthLayout>
    <Card class="gap-6 py-6 shadow-sm">
      <!-- Step 1: ask for the email -->
      <template v-if="!sentTo">
        <CardHeader class="px-6">
          <div
            class="mb-2 flex size-11 items-center justify-center rounded-xl bg-muted text-foreground ring-1 ring-border"
          >
            <FontAwesomeIcon :icon="faKey" class="size-5" />
          </div>
          <CardTitle class="text-2xl font-semibold tracking-tight">{{
            t('forgotPassword.title')
          }}</CardTitle>
          <CardDescription>{{ t('forgotPassword.description') }}</CardDescription>
        </CardHeader>

        <CardContent class="px-6">
          <form novalidate class="flex flex-col gap-6" @submit.prevent="send">
            <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

            <FieldGroup>
              <Field :data-invalid="emailErrors.length > 0">
                <FieldLabel for="email">{{ t('common.email') }}</FieldLabel>
                <IconInput
                  id="email"
                  ref="emailInput"
                  v-model="email"
                  :icon="faEnvelope"
                  type="email"
                  name="email"
                  inputmode="email"
                  autocomplete="email"
                  autocapitalize="none"
                  spellcheck="false"
                  placeholder="name@example.com"
                  :maxlength="AUTH_LIMITS.emailMaxLength"
                  :disabled="submitting"
                  :aria-invalid="emailErrors.length > 0"
                  :aria-describedby="emailErrors.length ? 'email-error' : undefined"
                  required
                  @input="onEmailInput"
                />
                <FieldError id="email-error" :errors="emailErrors" />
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
              <FontAwesomeIcon v-else :icon="faPaperPlane" />
              {{ submitting ? t('forgotPassword.submitting') : t('forgotPassword.submit') }}
            </Button>
          </form>
        </CardContent>
      </template>

      <!-- Step 2: confirmation (the backend found the account and sent the link) -->
      <template v-else>
        <CardHeader class="px-6">
          <div
            class="mb-2 flex size-11 items-center justify-center rounded-xl bg-emerald-500/10 text-emerald-600 ring-1 ring-emerald-500/20 dark:text-emerald-400"
          >
            <FontAwesomeIcon :icon="faEnvelopeCircleCheck" class="size-5" />
          </div>
          <CardTitle class="text-2xl font-semibold tracking-tight">{{
            t('forgotPassword.sentTitle')
          }}</CardTitle>
          <CardDescription>
            <I18nT keypath="forgotPassword.sentDescription" tag="span">
              <template #email>
                <span class="font-medium break-all text-foreground" dir="ltr">{{ sentTo }}</span>
              </template>
            </I18nT>
          </CardDescription>
        </CardHeader>

        <CardContent class="flex flex-col gap-4 px-6" aria-live="polite">
          <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

          <ul
            class="space-y-1.5 rounded-lg border bg-muted/40 px-4 py-3 text-sm text-muted-foreground"
          >
            <li>{{ t('forgotPassword.tipExpiry') }}</li>
            <li>{{ t('forgotPassword.tipLatest') }}</li>
            <li>{{ t('forgotPassword.tipSpam') }}</li>
          </ul>

          <div class="flex flex-col gap-2 sm:flex-row">
            <Button
              variant="outline"
              size="lg"
              class="h-10 flex-1"
              :disabled="submitting || resendCooldown.isActive.value || lockout.isActive.value"
              :aria-busy="submitting"
              @click="send"
            >
              <Spinner v-if="submitting" />
              <FontAwesomeIcon v-else :icon="faRotateRight" />
              {{
                resendCooldown.isActive.value
                  ? t('forgotPassword.resendIn', { n: resendCooldown.remaining.value })
                  : t('forgotPassword.resend')
              }}
            </Button>
            <Button variant="ghost" size="lg" class="h-10 flex-1" @click="useAnotherEmail">
              {{ t('forgotPassword.useAnother') }}
            </Button>
          </div>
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
