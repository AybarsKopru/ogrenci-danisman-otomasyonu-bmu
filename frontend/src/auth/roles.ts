import type { UserInfo } from '../api/types.gen'
import { Roles } from '../lib/labels'

export const STAFF_ROLES = [Roles.Admin, Roles.SchoolOfficial] as const
export const STUDENT_VIEWER_ROLES = [Roles.Admin, Roles.SchoolOfficial, Roles.Advisor] as const

export function hasAnyRole(user: UserInfo | null | undefined, roles: readonly string[]) {
  return !!user && user.roles.some((role) => roles.includes(role))
}

/** Admin veya Okul Yetkilisi (öğrenci yönetimi yetkisi). */
export const isStaff = (user: UserInfo | null | undefined) => hasAnyRole(user, STAFF_ROLES)

/** Girişten sonra açılan sayfa. */
export function homePathFor(user: UserInfo): string {
  if (hasAnyRole(user, [Roles.Admin])) return '/panel'
  if (hasAnyRole(user, [Roles.SchoolOfficial, Roles.Advisor])) return '/ogrenciler'
  if (hasAnyRole(user, [Roles.Student])) return '/bilgilerim'
  return '/sifre-degistir'
}

/**
 * Girişten sonra dönülecek adres. Yalnızca uygulama içi yollar kabul edilir ("//kotu.site" gibi
 * başka siteye yönlendiren değerler reddedilir: açık yönlendirme saldırısına karşı).
 */
export function safeRedirectPath(value: string | null | undefined): string | null {
  if (!value || !value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) return null
  if (value.startsWith('/giris')) return null
  return value
}
