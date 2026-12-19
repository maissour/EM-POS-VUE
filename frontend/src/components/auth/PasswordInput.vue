<script setup lang="ts">
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { faEye, faEyeSlash, faLock } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AUTH_LIMITS } from '@/types/auth'

/** Password field with a lock icon and a show/hide button. */
const model = defineModel<string>({ required: true })

const props = defineProps<{
  id: string
  name?: string
  /** current-password for sign-in, new-password for registration and reset (lets managers suggest one). */
  autocomplete: 'current-password' | 'new-password'
  placeholder?: string
  disabled?: boolean
  invalid?: boolean
  describedby?: string
}>()

const emit = defineEmits<{ input: [] }>()
const { t } = useI18n()

const visible = ref(false)
const input = useTemplateRef<{ $el: HTMLInputElement }>('input')

defineExpose({ focus: () => input.value?.$el.focus() })
</script>

<template>
  <div class="relative">
    <FontAwesomeIcon
      :icon="faLock"
      class="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
    />
    <Input
      :id="props.id"
      ref="input"
      v-model="model"
      :type="visible ? 'text' : 'password'"
      :name="props.name ?? props.id"
      :autocomplete="props.autocomplete"
      autocapitalize="none"
      spellcheck="false"
      :placeholder="props.placeholder"
      :maxlength="AUTH_LIMITS.passwordMaxLength"
      :disabled="props.disabled"
      :aria-invalid="props.invalid"
      :aria-describedby="props.describedby"
      class="h-10 ps-9 pe-10"
      required
      @input="emit('input')"
    />
    <Button
      type="button"
      variant="ghost"
      size="icon-sm"
      class="absolute end-1.5 top-1/2 -translate-y-1/2 text-muted-foreground"
      :aria-label="visible ? t('common.hidePassword') : t('common.showPassword')"
      :aria-pressed="visible"
      :aria-controls="props.id"
      @click="visible = !visible"
    >
      <FontAwesomeIcon :icon="visible ? faEyeSlash : faEye" />
    </Button>
  </div>
</template>
