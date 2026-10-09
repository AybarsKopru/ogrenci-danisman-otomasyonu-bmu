import ErrorOutline from '@mui/icons-material/ErrorOutlineOutlined'
import { Button } from '@mui/material'
import { isRouteErrorResponse, useRouteError } from 'react-router'
import { EmptyState, NotFoundPage } from '../components/StatePages'

/** Sayfa çizilirken beklenmeyen bir hata olursa (ör. yeni sürüm yayınlandığı için eski dosya bulunamadı) gösterilir. */
export function RouteErrorPage() {
  const error = useRouteError()

  if (isRouteErrorResponse(error) && error.status === 404) return <NotFoundPage />

  const chunkError = error instanceof Error && /dynamically imported module|Importing a module script failed|Failed to fetch/i.test(error.message)

  return (
    <EmptyState
      icon={<ErrorOutline />}
      title={chunkError ? 'Uygulama güncellendi' : 'Beklenmeyen bir hata oluştu'}
      description={
        chunkError
          ? 'Uygulamanın yeni bir sürümü yayınlandı. Devam etmek için sayfayı yenileyin.'
          : 'Sayfayı yenileyip tekrar deneyin. Sorun devam ederse sistem yöneticisine bildirin.'
      }
      action={
        <Button variant="contained" onClick={() => window.location.reload()}>
          Sayfayı yenile
        </Button>
      }
    />
  )
}
