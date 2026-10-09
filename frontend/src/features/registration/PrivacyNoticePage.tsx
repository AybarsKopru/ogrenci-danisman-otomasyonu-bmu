import { Button, Typography } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { publicApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageLoader } from '../../components/PageLoader'
import { SimpleMarkdown } from '../../components/SimpleMarkdown'
import { AuthCard } from '../auth/AuthCard'

/** KVKK aydınlatma metni (herkese açık). */
export default function PrivacyNoticePage() {
  const navigate = useNavigate()
  const notice = useQuery({ queryKey: queryKeys.privacyNotice, queryFn: publicApi.privacyNotice, staleTime: 10 * 60_000 })

  return (
    <AuthCard
      title={notice.data?.title ?? 'KVKK aydınlatma metni'}
      maxWidth={820}
      footer={<Button onClick={() => (window.history.state?.idx ? navigate(-1) : navigate('/'))}>Geri dön</Button>}
    >
      {notice.isPending && <PageLoader />}
      {notice.isError && <ErrorAlert error={notice.error} onRetry={() => void notice.refetch()} />}
      {notice.data && (
        <>
          <Typography variant="caption" color="text.secondary">
            Sürüm {notice.data.version}
          </Typography>
          <SimpleMarkdown text={notice.data.content} />
        </>
      )}
    </AuthCard>
  )
}
