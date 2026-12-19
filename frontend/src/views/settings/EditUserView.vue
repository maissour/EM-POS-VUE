<script setup lang="ts">
import { computed, onBeforeUnmount, reactive, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import {
  faArrowLeft,
  faCheck,
  faCircleCheck,
  faCircleInfo,
  faEnvelope,
  faIdCard,
  faPhone,
  faRotateRight,
  faSpinner,
  faTriangleExclamation,
  faUser,
  faUserSlash,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import FormAlerts from '@/components/auth/FormAlerts.vue'
import IconInput from '@/components/auth/IconInput.vue'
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Spinner } from '@/components/ui/spinner'
import { describeCommonError, isAbortError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import {
  validateEmail,
  validateFullName,
  validateNationalId,
  validatePhone,
} from '@/lib/validation'
import { usersService } from '@/services/users.service'
import { useAuthStore } from '@/stores/auth'
import { useUsersStore } from '@/stores/users'
import { ALL_ROLES, AUTH_LIMITS, ROLES } from '@/types/auth'
import type { UserListItemDto } from '@/types/user'

/**
 * Settings > Edit user (SuperAdmin), opened from the Edit button of a row in Users.
 * Changes the name, email, phone, national ID number and role (one role) through PUT /api/users/{id}.
 * The password is not changed here: its owner changes it, or uses "Forgot password?".
 */
const props = defineProps<{ id: number }>()

const { t } = useI18n()
const store = useUsersStore()
const auth = useAuthStore()

type FieldName = 'fullName' | 'email' | 'phoneNumber' | 'nationalIdentityNumber' | 'role'
type Focusable = { focus: () => void }

/** Order used to focus the first invalid field. */
const FIELDS: FieldName[] = ['fullName', 'email', 'phoneNumber', 'nationalIdentityNumber', 'role']

// ---------------------------------------------------------------- loading the user

const user = ref<UserListItemDto | null>(null)
/** loading: first load; ready: shown; notFound: 404; error: could not be loaded. */
const state = ref<'loading' | 'ready' | 'notFound' | 'error'>('loading')
const loadError = ref<ErrorMessage | null>(null)
let loadController: AbortController | null = null

/** The list's copy is shown at once (when there is one), then replaced by a fresh one from the API. */
async function load(): Promise<void> {
  loadController?.abort()
  loadController = new AbortController()
  const cached = store.find(props.id)
  if (cached) show(cached)
  else state.value = 'loading'
  try {
    show(await usersService.get(props.id, loadController.signal))
  } catch (error) {
    if (isAbortError(error)) return
    if (isApiError(error) && error.status === 404) {
      state.value = 'notFound'
    } else if (!cached) {
      loadError.value = describeCommonError(error, t('settings.editUser.loadFailedTitle')) ?? {
        title: t('settings.editUser.loadFailedTitle'),
        message: t('errors.generic'),
      }
      state.value = 'error'
    }
  }
}

function show(dto: UserListItemDto): void {
  user.value = dto
  fill(dto)
  state.value = 'ready'
}

// ---------------------------------------------------------------- the form

const form = reactive({
  fullName: '',
  email: '',
  phoneNumber: '',
  nationalIdentityNumber: '',
  role: ROLES.user as string,
})
const fieldErrors = reactive<Record<FieldName, string[]>>({
  fullName: [],
  email: [],
  phoneNumber: [],
  nationalIdentityNumber: [],
  role: [],
})
const formError = ref<ErrorMessage | null>(null)
const saved = ref(false)
const submitting = ref(false)
let saveController: AbortController | null = null

const inputs: Partial<Record<FieldName, Readonly<{ value: Focusable | null }>>> = {
  fullName: useTemplateRef<Focusable>('fullNameInput'),
  email: useTemplateRef<Focusable>('emailInput'),
  phoneNumber: useTemplateRef<Focusable>('phoneInput'),
  nationalIdentityNumber: useTemplateRef<Focusable>('ninInput'),
}

function fill(dto: UserListItemDto): void {
  form.fullName = dto.fullName
  form.email = dto.email
  form.phoneNumber = dto.phoneNumber ?? ''
  form.nationalIdentityNumber = dto.nationalIdentityNumber ?? ''
  form.role = dto.roles[0] ?? ROLES.user
  for (const field of FIELDS) fieldErrors[field] = []
}

const isSelf = computed(() => user.value?.id === auth.user?.id)

/** Nothing to save while the form still shows what is stored. */
const changed = computed(() => {
  const dto = user.value
  if (!dto) return false
  return (
    form.fullName.trim() !== dto.fullName ||
    form.email.trim().toLowerCase() !== dto.email ||
    (form.phoneNumber.trim() || null) !== dto.phoneNumber ||
    (form.nationalIdentityNumber.replace(/\D/g, '') || null) !== dto.nationalIdentityNumber ||
    form.role !== (dto.roles[0] ?? ROLES.user)
  )
})

function focusFirstError(): void {
  const first = FIELDS.find((field) => fieldErrors[field].length > 0)
  if (first) inputs[first]?.value?.focus()
}

function validate(): boolean {
  fieldErrors.fullName = validateFullName(form.fullName)
  fieldErrors.email = validateEmail(form.email)
  fieldErrors.phoneNumber = validatePhone(form.phoneNumber)
  fieldErrors.nationalIdentityNumber = validateNationalId(form.nationalIdentityNumber)
  fieldErrors.role = (ALL_ROLES as readonly string[]).includes(form.role)
    ? []
    : [t('settings.editUser.roleRequired')]
  focusFirstError()
  return FIELDS.every((field) => fieldErrors[field].length === 0)
}

async function onSubmit(): Promise<void> {
  if (submitting.value || !user.value) return
  formError.value = null
  saved.value = false
  if (!validate()) return

  submitting.value = true
  saveController = new AbortController()
  try {
    const result = await store.update(
      props.id,
      {
        fullName: form.fullName.trim(),
        email: form.email.trim(),
        phoneNumber: form.phoneNumber.trim() || null,
        nationalIdentityNumber: form.nationalIdentityNumber.replace(/\D/g, '') || null,
        role: form.role,
      },
      saveController.signal,
    )
    show(result)
    saved.value = true
  } catch (error) {
    if (!isAbortError(error)) handleError(error)
  } finally {
    submitting.value = false
    saveController = null
  }
}

function handleError(error: unknown): void {
  const common = describeCommonError(error, t('settings.editUser.failedTitle'))
  if (common || !isApiError(error)) {
    formError.value = common
    return
  }

  switch (error.status) {
    case 400:
      for (const field of FIELDS) fieldErrors[field] = error.fieldErrors(field)
      // Shown in the current language rather than the server's English text.
      if (fieldErrors.nationalIdentityNumber.length) {
        fieldErrors.nationalIdentityNumber = [
          t('validation.ninInvalid', { n: AUTH_LIMITS.ninDigits }),
        ]
      }
      if (fieldErrors.role.length) fieldErrors.role = [t('settings.editUser.roleRequired')]
      if (FIELDS.some((field) => fieldErrors[field].length > 0)) {
        focusFirstError()
      } else {
        formError.value = {
          title: t('settings.editUser.failedTitle'),
          message: t('settings.editUser.invalid'),
        }
      }
      break
    case 404:
      state.value = 'notFound'
      break
    case 409:
      if (error.fieldErrors('nationalIdentityNumber').length) {
        fieldErrors.nationalIdentityNumber = [t('validation.ninTaken')]
      } else if (error.fieldErrors('role').length) {
        fieldErrors.role = [t('settings.editUser.lastSuperAdmin')]
      } else {
        fieldErrors.email = [t('validation.emailTaken')]
      }
      focusFirstError()
      break
    default:
      formError.value = {
        title: t('settings.editUser.failedTitle'),
        message: t('errors.serverError'),
      }
  }
}

function clearFieldError(field: FieldName): void {
  saved.value = false
  if (fieldErrors[field].length) fieldErrors[field] = []
}

function describedBy(...ids: (string | false)[]): string | undefined {
  const value = ids.filter(Boolean).join(' ')
  return value || undefined
}

// Another user (the id changed in the address) starts afresh.
watch(
  () => props.id,
  () => {
    saveController?.abort()
    saved.value = false
    formError.value = null
    void load()
  },
  { immediate: true },
)

onBeforeUnmount(() => {
  loadController?.abort()
  saveController?.abort()
})
</script>

<template>
  <Card class="gap-6 py-6 shadow-sm">
    <CardHeader class="px-6">
      <CardTitle class="text-xl font-semibold tracking-tight">
        {{
          user
            ? t('settings.editUser.titleFor', { name: user.fullName })
            : t('settings.editUser.title')
        }}
      </CardTitle>
      <CardDescription>{{ t('settings.editUser.description') }}</CardDescription>
    </CardHeader>

    <CardContent class="px-6">
      <p
        v-if="state === 'loading'"
        role="status"
        class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
      >
        <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
        {{ t('settings.editUser.loading') }}
      </p>

      <div
        v-else-if="state === 'notFound' || state === 'error'"
        role="alert"
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
        :class="state === 'error' && 'border-destructive/40'"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl"
          :class="
            state === 'error'
              ? 'bg-destructive/10 text-destructive'
              : 'bg-muted text-muted-foreground'
          "
          aria-hidden="true"
        >
          <FontAwesomeIcon
            :icon="state === 'error' ? faTriangleExclamation : faUserSlash"
            class="size-5"
          />
        </span>
        <p class="font-medium">
          {{ state === 'error' ? loadError?.title : t('settings.editUser.notFoundTitle') }}
        </p>
        <p class="max-w-sm text-sm text-muted-foreground">
          {{ state === 'error' ? loadError?.message : t('settings.editUser.notFound') }}
        </p>
        <div class="mt-1 flex flex-wrap justify-center gap-2">
          <button
            v-if="state === 'error'"
            type="button"
            class="flex h-9 cursor-pointer items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="load"
          >
            <FontAwesomeIcon :icon="faRotateRight" class="size-3.5" />
            {{ t('settings.users.retry') }}
          </button>
          <RouterLink
            :to="{ name: 'settings-users' }"
            class="flex h-9 items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            <FontAwesomeIcon :icon="faArrowLeft" class="size-3.5 rtl:-scale-x-100" />
            {{ t('settings.editUser.backToUsers') }}
          </RouterLink>
        </div>
      </div>

      <form v-else novalidate class="flex flex-col gap-6" @submit.prevent="onSubmit">
        <Alert
          v-if="saved"
          class="border-emerald-500/30 bg-emerald-500/5 text-emerald-700 dark:text-emerald-400"
          aria-live="polite"
        >
          <FontAwesomeIcon :icon="faCircleCheck" />
          <AlertTitle>{{ t('settings.editUser.savedTitle') }}</AlertTitle>
          <AlertDescription class="text-emerald-700/90 dark:text-emerald-400/90">
            {{ t('settings.editUser.saved') }}
          </AlertDescription>
        </Alert>

        <FormAlerts :error="formError" :retry-in="0" />

        <p
          v-if="isSelf"
          class="flex items-start gap-2 rounded-lg border border-amber-500/30 bg-amber-500/5 px-3 py-2 text-sm text-amber-800 dark:text-amber-300"
        >
          <FontAwesomeIcon :icon="faCircleInfo" class="mt-0.5 size-3.5 shrink-0" />
          {{ t('settings.editUser.selfNote') }}
        </p>

        <!-- Two columns on large screens: name | email, phone | national ID, role. -->
        <FieldGroup class="gap-5 lg:grid lg:grid-cols-2 lg:items-start lg:gap-x-6">
          <Field :data-invalid="fieldErrors.fullName.length > 0">
            <FieldLabel for="edit-full-name">{{ t('registerForm.fullName') }}</FieldLabel>
            <IconInput
              id="edit-full-name"
              ref="fullNameInput"
              v-model="form.fullName"
              :icon="faUser"
              name="fullName"
              autocomplete="off"
              :maxlength="AUTH_LIMITS.fullNameMaxLength"
              :disabled="submitting"
              :aria-invalid="fieldErrors.fullName.length > 0"
              :aria-describedby="
                describedBy(fieldErrors.fullName.length > 0 && 'edit-full-name-error')
              "
              required
              @input="clearFieldError('fullName')"
            />
            <FieldError id="edit-full-name-error" :errors="fieldErrors.fullName" />
          </Field>

          <Field :data-invalid="fieldErrors.email.length > 0">
            <FieldLabel for="edit-email">{{ t('common.email') }}</FieldLabel>
            <IconInput
              id="edit-email"
              ref="emailInput"
              v-model="form.email"
              :icon="faEnvelope"
              type="email"
              name="email"
              inputmode="email"
              autocomplete="off"
              autocapitalize="none"
              spellcheck="false"
              dir="ltr"
              :maxlength="AUTH_LIMITS.emailMaxLength"
              :disabled="submitting"
              :aria-invalid="fieldErrors.email.length > 0"
              :aria-describedby="describedBy(fieldErrors.email.length > 0 && 'edit-email-error')"
              required
              @input="clearFieldError('email')"
            />
            <FieldError id="edit-email-error" :errors="fieldErrors.email" />
          </Field>

          <Field :data-invalid="fieldErrors.phoneNumber.length > 0">
            <FieldLabel for="edit-phone">
              {{ t('registerForm.phone') }}
              <span class="font-normal text-muted-foreground">{{ t('common.optional') }}</span>
            </FieldLabel>
            <IconInput
              id="edit-phone"
              ref="phoneInput"
              v-model="form.phoneNumber"
              :icon="faPhone"
              type="tel"
              name="phoneNumber"
              inputmode="tel"
              autocomplete="off"
              dir="ltr"
              placeholder="+213 555 12 34 56"
              :maxlength="AUTH_LIMITS.phoneMaxLength"
              :disabled="submitting"
              :aria-invalid="fieldErrors.phoneNumber.length > 0"
              :aria-describedby="
                describedBy(fieldErrors.phoneNumber.length > 0 && 'edit-phone-error')
              "
              @input="clearFieldError('phoneNumber')"
            />
            <FieldError id="edit-phone-error" :errors="fieldErrors.phoneNumber" />
          </Field>

          <Field :data-invalid="fieldErrors.nationalIdentityNumber.length > 0">
            <FieldLabel for="edit-nin">
              {{ t('registerForm.nin') }}
              <span class="font-normal text-muted-foreground">{{ t('common.optional') }}</span>
            </FieldLabel>
            <IconInput
              id="edit-nin"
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
                describedBy(
                  fieldErrors.nationalIdentityNumber.length > 0 && 'edit-nin-error',
                  'edit-nin-hint',
                )
              "
              @input="clearFieldError('nationalIdentityNumber')"
            />
            <p id="edit-nin-hint" class="text-xs text-muted-foreground">
              {{ t('registerForm.ninHint', { n: AUTH_LIMITS.ninDigits }) }}
            </p>
            <FieldError id="edit-nin-error" :errors="fieldErrors.nationalIdentityNumber" />
          </Field>

          <Field :data-invalid="fieldErrors.role.length > 0">
            <FieldLabel for="edit-role">{{ t('settings.users.columns.role') }}</FieldLabel>
            <Select
              v-model="form.role"
              :disabled="submitting"
              @update:model-value="clearFieldError('role')"
            >
              <SelectTrigger
                id="edit-role"
                class="h-10 w-full cursor-pointer"
                :aria-invalid="fieldErrors.role.length > 0"
                :aria-describedby="
                  describedBy(fieldErrors.role.length > 0 && 'edit-role-error', 'edit-role-hint')
                "
              >
                <SelectValue>{{ t(`roles.${form.role}`) }}</SelectValue>
              </SelectTrigger>
              <SelectContent>
                <SelectItem v-for="code in ALL_ROLES" :key="code" :value="code">
                  {{ t(`roles.${code}`) }}
                </SelectItem>
              </SelectContent>
            </Select>
            <p id="edit-role-hint" class="text-xs text-muted-foreground">
              {{ t(`settings.editUser.roleHints.${form.role}`) }}
            </p>
            <FieldError id="edit-role-error" :errors="fieldErrors.role" />
          </Field>
        </FieldGroup>

        <div class="flex flex-wrap items-center gap-3">
          <Button
            type="submit"
            size="lg"
            class="h-10 w-full sm:w-auto"
            :disabled="submitting || !changed"
            :aria-busy="submitting"
          >
            <Spinner v-if="submitting" />
            <FontAwesomeIcon v-else :icon="faCheck" />
            {{ submitting ? t('common.saving') : t('settings.editUser.submit') }}
          </Button>
          <RouterLink
            :to="{ name: 'settings-users' }"
            class="flex h-10 w-full items-center justify-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 sm:w-auto"
          >
            <FontAwesomeIcon :icon="faArrowLeft" class="size-3.5 rtl:-scale-x-100" />
            {{ t('settings.editUser.backToUsers') }}
          </RouterLink>
        </div>
      </form>
    </CardContent>

    <CardFooter class="border-t px-6 pt-6">
      <p class="flex items-start gap-2 text-xs text-muted-foreground">
        <FontAwesomeIcon :icon="faCircleInfo" class="mt-0.5 size-3.5 shrink-0" />
        {{ t('settings.editUser.footer') }}
      </p>
    </CardFooter>
  </Card>
</template>
