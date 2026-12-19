import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'

import type { MessageSchema } from '@/plugins/i18n'
import { useAuthStore } from '@/stores/auth'
import { MANAGER_ROLES, SUPER_ADMIN_ROLES } from '@/types/auth'

import { authGuard, chunkLoadErrorHandler, titleGuard } from './guards'

/** Key of the browser tab title in the language files (titles.<key>). */
export type TitleKey = keyof MessageSchema['titles']

declare module 'vue-router' {
  interface RouteMeta {
    /** Only logged-in users; others are sent to the unauthorized page. */
    requiresAuth?: boolean
    /** Only anonymous users (e.g. the login page); logged-in users are sent home. */
    guestOnly?: boolean
    /** Only users with at least one of these roles; other signed-in users see the forbidden page. */
    roles?: readonly string[]
    /** Browser tab title: a key of titles.* in plugins/languages/*.json. */
    title?: TitleKey
  }
}

export const routes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'login',
    component: () => import('@/views/auth/LoginView.vue'),
    meta: { guestOnly: true, title: 'login' },
  },
  // No public sign-up: accounts are created by a signed-in user (Settings > Create user).
  { path: '/register', redirect: { name: 'login' } },
  {
    path: '/forgot-password',
    name: 'forgot-password',
    component: () => import('@/views/auth/ForgotPasswordView.vue'),
    meta: { guestOnly: true, title: 'forgotPassword' },
  },
  {
    // Opened from the emailed link (?token=...). Not guest-only: a signed-in user may follow the link too.
    path: '/reset-password',
    name: 'reset-password',
    component: () => import('@/views/auth/ResetPasswordView.vue'),
    meta: { title: 'resetPassword' },
  },
  {
    path: '/home',
    name: 'home',
    component: () => import('@/views/home/HomeView.vue'),
    meta: { requiresAuth: true, title: 'home' },
  },
  {
    path: '/service',
    name: 'service',
    component: () => import('@/views/services/ServiceView.vue'),
    meta: { requiresAuth: true, title: 'service' },
  },
  {
    path: '/sales',
    name: 'sales',
    component: () => import('@/views/sales/SalesView.vue'),
    meta: { requiresAuth: true, title: 'sales' },
  },
  {
    path: '/purchases',
    name: 'purchases',
    component: () => import('@/views/purchases/PurchasesView.vue'),
    meta: { requiresAuth: true, title: 'purchases' },
  },
  {
    path: '/purchases/new',
    name: 'purchase-new',
    component: () => import('@/views/purchases/PurchaseNewView.vue'),
    meta: { requiresAuth: true, title: 'newPurchase' },
  },
  {
    path: '/products',
    name: 'products',
    component: () => import('@/views/product/ProductView.vue'),
    meta: { requiresAuth: true, title: 'products' },
  },
  {
    path: '/clients',
    name: 'clients',
    component: () => import('@/views/client/ClientView.vue'),
    meta: { requiresAuth: true, title: 'clients' },
  },
  {
    path: '/suppliers',
    name: 'suppliers',
    component: () => import('@/views/supplier/SupplierView.vue'),
    meta: { requiresAuth: true, title: 'suppliers' },
  },
  {
    // Signed-in users only. Children inherit the parent's meta (requiresAuth).
    // Users and Edit user: SuperAdmin. Create user: Admin and SuperAdmin. Change password: everyone.
    path: '/settings',
    component: () => import('@/components/layout/SettingsLayout.vue'),
    meta: { requiresAuth: true },
    children: [
      {
        // /settings opens the first section the user may see. The auth guard has already run (it is a
        // global guard), so the user and their roles are known here.
        path: '',
        name: 'settings',
        component: () => import('@/views/settings/UsersView.vue'),
        beforeEnter: () => {
          const auth = useAuthStore()
          const name = auth.hasAnyRole(SUPER_ADMIN_ROLES)
            ? 'settings-users'
            : auth.hasAnyRole(MANAGER_ROLES)
              ? 'settings-create-user'
              : 'settings-reset-password'
          return { name, replace: true }
        },
      },
      {
        path: 'users',
        name: 'settings-users',
        component: () => import('@/views/settings/UsersView.vue'),
        meta: { title: 'users', roles: SUPER_ADMIN_ROLES },
      },
      {
        // Opened from the Edit button of a row in Users.
        path: 'users/:id(\\d+)/edit',
        name: 'settings-edit-user',
        component: () => import('@/views/settings/EditUserView.vue'),
        props: (route) => ({ id: Number(route.params.id) }),
        meta: { title: 'editUser', roles: SUPER_ADMIN_ROLES },
      },
      {
        path: 'create-user',
        name: 'settings-create-user',
        component: () => import('@/views/settings/CreateUserView.vue'),
        meta: { title: 'createUser', roles: MANAGER_ROLES },
      },
      {
        path: 'reset-password',
        name: 'settings-reset-password',
        component: () => import('@/views/settings/ResetPasswordView.vue'),
        meta: { title: 'changePassword' },
      },
    ],
  },
  {
    path: '/unauthorized',
    name: 'unauthorized',
    component: () => import('@/views/auth/UnauthorizedView.vue'),
    meta: { title: 'unauthorized' },
  },
  {
    // Signed in, but the role does not allow the page (see meta.roles).
    path: '/forbidden',
    name: 'forbidden',
    component: () => import('@/views/auth/ForbiddenView.vue'),
    meta: { title: 'forbidden' },
  },
  {
    // Any unknown URL. Keeps the requested URL in the address bar and renders the 404 page.
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/auth/NotFoundView.vue'),
    meta: { title: 'notFound' },
  },
]

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
  scrollBehavior(to, _from, savedPosition) {
    if (savedPosition) return savedPosition
    if (to.hash) return { el: to.hash, behavior: 'smooth' }
    return { top: 0 }
  },
})

router.beforeEach(authGuard)
router.afterEach(titleGuard)
router.onError(chunkLoadErrorHandler)

export default router
