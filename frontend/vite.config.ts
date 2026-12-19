import { fileURLToPath, URL } from 'node:url'

import { defineConfig, loadEnv, type Plugin } from 'vite'
import vue from '@vitejs/plugin-vue'
import vueDevTools from 'vite-plugin-vue-devtools'
import tailwindcss from '@tailwindcss/vite'

/**
 * Adds a Content-Security-Policy <meta> to the production build only (the dev server needs inline
 * scripts for HMR). Headers such as frame-ancestors, HSTS and X-Content-Type-Options cannot be set
 * from a meta tag: configure them on the web server that serves the built files.
 */
function contentSecurityPolicy(apiBaseUrl: string): Plugin {
  const apiOrigin = apiBaseUrl ? new URL(apiBaseUrl).origin : ''
  const policy = [
    "default-src 'self'",
    "script-src 'self'",
    // Inline styles are used by Vue style bindings and Reka UI positioning.
    "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data:",
    "font-src 'self'",
    `connect-src 'self'${apiOrigin ? ` ${apiOrigin}` : ''}`,
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
  ].join('; ')

  return {
    name: 'content-security-policy',
    apply: 'build',
    transformIndexHtml: () => [
      {
        tag: 'meta',
        attrs: { 'http-equiv': 'Content-Security-Policy', content: policy },
        injectTo: 'head-prepend',
      },
    ],
  }
}

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')

  return {
    plugins: [
      vue(),
      vueDevTools(),
      tailwindcss(),
      contentSecurityPolicy(env.VITE_API_BASE_URL?.trim() ?? ''),
    ],
    define: {
      // vue-i18n build flags: Composition API only (smaller bundle), no devtools in production.
      __VUE_I18N_FULL_INSTALL__: true,
      __VUE_I18N_LEGACY_API__: false,
      __INTLIFY_PROD_DEVTOOLS__: false,
    },
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    build: {
      sourcemap: false,
    },
    server: {
      port: 5173,
      strictPort: true,
      // In development the browser talks only to Vite (same origin): /api/* is forwarded to the
      // .NET backend. This keeps the HttpOnly refresh token cookie (SameSite=Strict, Path=/api/auth)
      // first-party, so the browser stores it and sends it back on /api/auth/refresh.
      proxy: {
        '/api': {
          target: env.VITE_API_PROXY_TARGET || 'https://localhost:7296',
          changeOrigin: true,
          // The backend uses the ASP.NET Core development certificate (self-signed).
          secure: false,
        },
      },
    },
  }
})
