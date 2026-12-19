<script setup lang="ts">
import { ref } from 'vue'
import { I18nT, useI18n } from 'vue-i18n'
import { faCircleCheck, faCircleInfo } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import RegisterUserForm from '@/components/auth/RegisterUserForm.vue'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import {
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import type { UserDto } from '@/types/auth'

/** Settings > Create user: creates an account for someone else through POST /api/auth/register. */
const { t } = useI18n()
const created = ref<UserDto | null>(null)
/** Changing the key re-creates the form, which empties every field for the next user. */
const formKey = ref(0)

function onRegistered(user: UserDto): void {
  created.value = user
  formKey.value += 1
}
</script>

<template>
  <Card class="gap-6 py-6 shadow-sm">
    <CardHeader class="px-6">
      <CardTitle class="text-xl font-semibold tracking-tight">{{
        t('settings.createUser.title')
      }}</CardTitle>
      <CardDescription>{{ t('settings.createUser.description') }}</CardDescription>
    </CardHeader>

    <CardContent class="flex flex-col gap-6 px-6">
      <Alert
        v-if="created"
        class="border-emerald-500/30 bg-emerald-500/5 text-emerald-700 dark:text-emerald-400"
        aria-live="polite"
      >
        <FontAwesomeIcon :icon="faCircleCheck" />
        <AlertTitle>{{ t('settings.createUser.createdTitle') }}</AlertTitle>
        <AlertDescription class="text-emerald-700/90 dark:text-emerald-400/90">
          <I18nT keypath="settings.createUser.createdMessage" tag="span">
            <template #name>
              <span class="font-medium">{{ created.fullName }}</span>
            </template>
            <template #email>
              <span dir="ltr">{{ created.email }}</span>
            </template>
          </I18nT>
        </AlertDescription>
      </Alert>

      <RegisterUserForm
        :key="formKey"
        audience="other"
        :submit-label="t('settings.createUser.submit')"
        :submitting-label="t('settings.createUser.submitting')"
        :autofocus="formKey === 0"
        @registered="onRegistered"
      />
    </CardContent>

    <CardFooter class="border-t px-6 pt-6">
      <p class="flex items-start gap-2 text-xs text-muted-foreground">
        <FontAwesomeIcon :icon="faCircleInfo" class="mt-0.5 size-3.5 shrink-0" />
        {{ t('settings.createUser.footer') }}
      </p>
    </CardFooter>
  </Card>
</template>
