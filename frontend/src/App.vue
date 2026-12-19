<script setup lang="ts">
import { computed } from 'vue'
import { RouterView, useRoute } from 'vue-router'

import AppLayout from '@/components/layout/AppLayout.vue'
import { useAuthStore } from '@/stores/auth'

const route = useRoute()
const auth = useAuthStore()

/** Signed-in users get the sidebar; the sign-in pages and anonymous visitors see the page alone. */
const withSidebar = computed(
  () => auth.isAuthenticated && !route.matched.some((record) => record.meta.guestOnly),
)
</script>

<template>
  <AppLayout v-if="withSidebar">
    <RouterView />
  </AppLayout>
  <RouterView v-else />
</template>
