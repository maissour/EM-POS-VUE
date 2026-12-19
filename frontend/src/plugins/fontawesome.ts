import { config } from '@fortawesome/fontawesome-svg-core'

/**
 * Font Awesome 6 (free) setup.
 *
 * The stylesheet is imported in style.css, so Font Awesome must not inject its own <style> tag at
 * runtime (that would require 'unsafe-inline' styles in a Content-Security-Policy).
 *
 * Icons are imported per component (tree-shaken), e.g.:
 *   import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
 *   import { faLock } from '@fortawesome/free-solid-svg-icons'
 *   <FontAwesomeIcon :icon="faLock" />
 */
config.autoAddCss = false
