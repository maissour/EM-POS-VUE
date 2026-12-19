<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { faCircle, faCircleCheck } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { PASSWORD_RULES } from '@/lib/validation'
import { AUTH_LIMITS } from '@/types/auth'

/** Live checklist of the backend password policy. */
const props = defineProps<{ password: string; id?: string }>()
const { t } = useI18n()

const rules = computed(() =>
  PASSWORD_RULES.map((rule) => ({
    id: rule.id,
    label: t(`passwordRules.${rule.id}`, { min: AUTH_LIMITS.passwordMinLength }),
    met: rule.test(props.password),
  })),
)
</script>

<template>
  <ul :id="props.id" class="grid grid-cols-1 gap-x-4 gap-y-1.5 text-xs sm:grid-cols-2">
    <li
      v-for="rule in rules"
      :key="rule.id"
      class="flex items-center gap-2 transition-colors"
      :class="rule.met ? 'text-emerald-600 dark:text-emerald-400' : 'text-muted-foreground'"
    >
      <FontAwesomeIcon
        :icon="rule.met ? faCircleCheck : faCircle"
        :class="rule.met ? 'size-3.5' : 'size-1.5 mx-1'"
      />
      <span>{{ rule.label }}</span>
      <span class="sr-only">{{
        rule.met ? t('common.requirementMet') : t('common.requirementNotMet')
      }}</span>
    </li>
  </ul>
</template>
