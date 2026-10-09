import { Outlet, ScrollRestoration } from 'react-router'

/** Tüm sayfaların kökü: sayfa değişince kaydırma konumu başa (geri gelince eski yerine) döner. */
export function Root() {
  return (
    <>
      <ScrollRestoration />
      <Outlet />
    </>
  )
}
