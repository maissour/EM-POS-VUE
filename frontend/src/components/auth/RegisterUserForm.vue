<script setup lang="ts">
import { onBeforeUnmount, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faEnvelope,
  faIdCard,
  faPhone,
  faUser,
  faUserPlus,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import FormAlerts from '@/components/auth/FormAlerts.vue'
import IconInput from '@/components/auth/IconInput.vue'
import PasswordInput from '@/components/auth/PasswordInput.vue'
import PasswordRequirements from '@/components/auth/PasswordRequirements.vue'
import { Button } from '@/components/ui/button'
import { Field, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Spinner } from '@/components/ui/spinner'
import { useCountdown } from '@/composables/useCountdown'
import { describeCommonError, isAbortError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import {
  validateEmail,
  validateFullName,
  validateNationalId,
  validateNewPassword,
  validatePasswordConfirmation,
  validatePhone,
} from '@/lib/validation'
import { authService } from '@/services/auth.service'
import { AUTH_LIMITS, type UserDto } from '@/types/auth'

/**
 * Account form posting to POST /api/auth/register (signed-in users only: there is no public sign-up).
 * Used by Settings > Create user ("other": a signed-in user creates one for someone else, so the browser
 * must not autofill the signed-in user's own name, email or phone). "self" is for a form where people
 * create their own account.
 */
const props = withDefaults(
  defineProps<{
    audience?: 'self' | 'other'
    /** Defaults to registerForm.submit / registerForm.submitting. */
    submitLabel?: string
    submittingLabel?: string
    autofocus?: boolean
  }>(),
  {
    audience: 'other',
    submitLabel: undefined,
    submittingLabel: undefined,
    autofocus: true,
  },
)

const { t } = useI18n()

const emit = defineEmits<{ registered: [user: UserDto] }>()

type FieldName =
  'fullName' | 'email' | 'phoneNumber' | 'nationalIdentityNumber' | 'password' | 'confirmPassword'
type Focusable = { focus: () => void }

/** Order used to focus the first invalid field. */
const FIELDS: FieldName[] = [
  'fullName',
  'email',
  'phoneNumber',
  'nationalIdentityNumber',
  'password',
  'confirmPassword',
]

const forSelf = props.audience === 'self'
const autocomplete = {
  name: forSelf ? 'name' : 'off',
  email: forSelf ? 'email' : 'off',
  tel: forSelf ? 'tel' : 'off',
}

const lockout = useCountdown()

const form = reactive({
  fullName: '',
  email: '',
  phoneNumber: '',
  nationalIdentityNumber: '',
  password: '',
  confirmPassword: '',
})
const fieldErrors = reactive<Record<FieldName, string[]>>({
  fullName: [],
  email: [],
  phoneNumber: [],
  nationalIdentityNumber: [],
  password: [],
  confirmPassword: [],
})
const formError = ref<ErrorMessage | null>(null)
const submitting = ref(false)

const inputs: Record<FieldName, Readonly<{ value: Focusable | null }>> = {
  fullName: useTemplateRef<Focusable>('fullNameInput'),
  email: useTemplateRef<Focusable>('emailInput'),
  phoneNumber: useTemplateRef<Focusable>('phoneInput'),
  nationalIdentityNumber: useTemplateRef<Focusable>('ninInput'),
  password: useTemplateRef<Focusable>('passwordInput'),
  confirmPassword: useTemplateRef<Focusable>('confirmInput'),
}

let controller: AbortController | null = null

onMounted(() => {
  if (props.autofocus) inputs.fullName.value?.focus()
})
onBeforeUnmount(() => controller?.abort())

function focusFirstError(): void {
  const first = FIELDS.find((field) => fieldErrors[field].length > 0)
  if (first) inputs[first].value?.focus()
}

function validate(): boolean {
  fieldErrors.fullName = validateFullName(form.fullName)
  fieldErrors.email = validateEmail(form.email)
  fieldErrors.phoneNumber = validatePhone(form.phoneNumber)
  fieldErrors.nationalIdentityNumber = validateNationalId(form.nationalIdentityNumber)
  fieldErrors.password = validateNewPassword(form.password)
  fieldErrors.confirmPassword = validatePasswordConfirmation(form.password, form.confirmPassword)

  focusFirstError()
  return FIELDS.every((field) => fieldErrors[field].length === 0)
}

async function onSubmit(): Promise<void> {
  if (submitting.value || lockout.isActive.value) return

  formError.value = null
  if (!validate()) return

  submitting.value = true
  controller = new AbortController()

  try {
    const user = await authService.register(
      {
        fullName: form.fullName.trim(),
        email: form.email.trim(),
        password: form.password,
        phoneNumber: form.phoneNumber.trim() || null,
        nationalIdentityNumber: form.nationalIdentityNumber.replace(/\D/g, '') || null,
      },
      controller.signal,
    )
    form.password = ''
    form.confirmPassword = ''
    emit('registered', user)
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    controller = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('registerForm.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  switch (error.status) {
    case 400:
      for (const field of FIELDS) {
        fieldErrors[field] = field === 'confirmPassword' ? [] : error.fieldErrors(field)
      }
      // Shown in the current language rather than the server's English text.
      if (fieldErrors.nationalIdentityNumber.length) {
        fieldErrors.nationalIdentityNumber = [
          t('validation.ninInvalid', { n: AUTH_LIMITS.ninDigits }),
        ]
      }
      if (FIELDS.some((field) => fieldErrors[field].length > 0)) {
        focusFirstError()
      } else {
        formError.value = {
          title: t('registerForm.invalidTitle'),
          message: t('registerForm.invalid'),
        }
      }
      break
    case 409:
      // Email taken, or (errors.NationalIdentityNumber) the national ID number is taken.
      if (error.fieldErrors('nationalIdentityNumber').length) {
        fieldErrors.nationalIdentityNumber = [t('validation.ninTaken')]
        inputs.nationalIdentityNumber.value?.focus()
      } else {
        fieldErrors.email = [t('validation.emailTaken')]
        inputs.email.value?.focus()
      }
      break
    case 429:
      lockout.start(error.retryAfterSeconds ?? 60)
      break
    default:
      formError.value = {
        title: t('registerForm.failedTitle'),
        message: t('errors.serverError'),
      }
  }
}

function clearFieldError(field: FieldName): void {
  if (fieldErrors[field].length) fieldErrors[field] = []
}

function describedBy(...ids: (string | false)[]): string | undefined {
  const value = ids.filter(Boolean).join(' ')
  return value || undefined
}
</script>

<template>
  <form novalidate class="flex flex-col gap-6" @submit.prevent="onSubmit">
    <FormAlerts :error="formError" :retry-in="lockout.remaining.value" />

    <!-- Two columns on large screens: name | email, phone | national ID, password | confirmation. -->
    <FieldGroup class="gap-5 lg:grid lg:grid-cols-2 lg:items-start lg:gap-x-6">
      <Field :data-invalid="fieldErrors.fullName.length > 0">
        <FieldLabel for="full-name">{{ t('registerForm.fullName') }}</FieldLabel>
        <IconInput
          id="full-name"
          ref="fullNameInput"
          v-model="form.fullName"
          :icon="faUser"
          name="fullName"
          :autocomplete="autocomplete.name"
          :placeholder="t('registerForm.fullNamePlaceholder')"
          :maxlength="AUTH_LIMITS.fullNameMaxLength"
          :disabled="submitting"
          :aria-invalid="fieldErrors.fullName.length > 0"
          :aria-describedby="describedBy(fieldErrors.fullName.length > 0 && 'full-name-error')"
          required
          @input="clearFieldError('fullName')"
        />
        <FieldError id="full-name-error" :errors="fieldErrors.fullName" />
      </Field>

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
          :autocomplete="autocomplete.email"
          autocapitalize="none"
          spellcheck="false"
          placeholder="name@example.com"
          :maxlength="AUTH_LIMITS.emailMaxLength"
          :disabled="submitting"
          :aria-invalid="fieldErrors.email.length > 0"
          :aria-describedby="describedBy(fieldErrors.email.length > 0 && 'email-error')"
          required
          @input="clearFieldError('email')"
        />
        <FieldError id="email-error" :errors="fieldErrors.email" />
      </Field>

      <Field :data-invalid="fieldErrors.phoneNumber.length > 0">
        <FieldLabel for="phone">
          {{ t('registerForm.phone') }}
          <span class="font-normal text-muted-foreground">{{ t('common.optional') }}</span>
        </FieldLabel>
        <IconInput
          id="phone"
          ref="phoneInput"
          v-model="form.phoneNumber"
          :icon="faPhone"
          type="tel"
          name="phoneNumber"
          inputmode="tel"
          :autocomplete="autocomplete.tel"
          placeholder="+213 555 12 34 56"
          :maxlength="AUTH_LIMITS.phoneMaxLength"
          :disabled="submitting"
          :aria-invalid="fieldErrors.phoneNumber.length > 0"
          :aria-describedby="describedBy(fieldErrors.phoneNumber.length > 0 && 'phone-error')"
          @input="clearFieldError('phoneNumber')"
        />
        <FieldError id="phone-error" :errors="fieldErrors.phoneNumber" />
      </Field>

      <Field :data-invalid="fieldErrors.nationalIdentityNumber.length > 0">
        <FieldLabel for="nin">
          {{ t('registerForm.nin') }}
          <span class="font-normal text-muted-foreground">{{ t('common.optional') }}</span>
        </FieldLabel>
        <IconInput
          id="nin"
          ref="ninInput"
          v-model="form.nationalIdentityNumber"
          :icon="faIdCard"
          name="nationalIdentityNumber"
          inputmode="numeric"
          autocomplete="off"
          dir="ltr"
          :placeholder="t('registerForm.ninPlaceholder')"
          :maxlength="AUTH_LIMITS.ninMaxLength"
          :disabled="submitting"
          :aria-invalid="fieldErrors.nationalIdentityNumber.length > 0"
          :aria-describedby="
            describedBy(fieldErrors.nationalIdentityNumber.length > 0 && 'nin-error', 'nin-hint')
          "
          @input="clearFieldError('nationalIdentityNumber')"
        />
        <p id="nin-hint" class="text-xs text-muted-foreground">
          {{ t('registerForm.ninHint', { n: AUTH_LIMITS.ninDigits }) }}
        </p>
        <FieldError id="nin-error" :errors="fieldErrors.nationalIdentityNumber" />
      </Field>

      <Field :data-invalid="fieldErrors.password.length > 0">
        <FieldLabel for="password">{{ t('common.password') }}</FieldLabel>
        <PasswordInput
          id="password"
          ref="passwordInput"
          v-model="form.password"
          autocomplete="new-password"
          :placeholder="
            forSelf
              ? t('registerForm.passwordPlaceholderSelf')
              : t('registerForm.passwordPlaceholderOther')
          "
          :disabled="submitting"
          :invalid="fieldErrors.password.length > 0"
          :describedby="
            describedBy(
              fieldErrors.password.length > 0 && 'password-error',
              'password-requirements',
            )
          "
          @input="clearFieldError('password')"
        />
        <FieldError id="password-error" :errors="fieldErrors.password" />
        <PasswordRequirements id="password-requirements" :password="form.password" />
      </Field>

      <Field :data-invalid="fieldErrors.confirmPassword.length > 0">
        <FieldLabel for="confirm-password">{{ t('registerForm.confirmPassword') }}</FieldLabel>
        <PasswordInput
          id="confirm-password"
          ref="confirmInput"
          v-model="form.confirmPassword"
          name="confirmPassword"
          autocomplete="new-password"
          :placeholder="t('registerForm.confirmPlaceholder')"
          :disabled="submitting"
          :invalid="fieldErrors.confirmPassword.length > 0"
          :describedby="
            describedBy(fieldErrors.confirmPassword.length > 0 && 'confirm-password-error')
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
      <FontAwesomeIcon v-else :icon="faUserPlus" />
      {{
        submitting
          ? (submittingLabel ?? t('registerForm.submitting'))
          : (submitLabel ?? t('registerForm.submit'))
      }}
    </Button>

    <slot name="after" />
  </form>
</template>
