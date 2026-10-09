import CloudDownloadOutlined from '@mui/icons-material/CloudDownloadOutlined'
import CloudSyncOutlined from '@mui/icons-material/CloudSyncOutlined'
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  LinearProgress,
  Link,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink, useNavigate } from 'react-router'
import { importsApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { ImportStatusChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'

const ACTIVE_STATUSES = ['Pending', 'Ready', 'Committing']

const howItWorks = [
  ['Verileri çekin', 'Okul sistemindeki kayıtlar alınır ve her biri sistemdeki kayıtlarla karşılaştırılır. Bu sırada hiçbir kayıt değişmez.'],
  ['Önizlemeyi inceleyin', 'Yeni, güncellenecek, hatalı ve çakışan kayıtları görürsünüz. Önizleme 60 dakika geçerlidir.'],
  [
    'Onaylayın',
    'Değişiklikler arka planda uygulanır; her satır yeniden kontrol edilir. Yeni öğrencilere şifre belirleme bağlantısı e-postalanır. İletişim ve veli bilgileri öğrenciye aittir, aktarımda üzerine yazılmaz.',
  ],
] as const

/**
 * Okulun öğrenci bilgi sisteminden aktarım. Akış: verileri çek → önizlemeyi incele → onayla.
 * Okulun API anahtarı gelene kadar deneme verisi (mock) kullanılır.
 */
export default function ImportListPage() {
  const navigate = useNavigate()
  const [page, setPage] = useState(1)
  const imports = useQuery({
    queryKey: queryKeys.imports.list({ page, pageSize: 20 }),
    queryFn: () => importsApi.list({ page, pageSize: 20 }),
    placeholderData: keepPreviousData,
  })
  const start = useMutation({
    mutationFn: importsApi.start,
    onSuccess: (created) => navigate(`/aktarimlar/${created.id}`),
  })

  const active = imports.data?.items.find((item) => ACTIVE_STATUSES.includes(item.status))
  const inProgress = isApiError(start.error) && start.error.code === 'import.in_progress'

  return (
    <>
      <PageHeader
        title="Okul sisteminden aktarım"
        subtitle="Öğrenci kayıtları okulun öğrenci bilgi sisteminden alınır; değişiklikler siz onaylayınca uygulanır."
        actions={
          <Button variant="contained" startIcon={<CloudDownloadOutlined />} loading={start.isPending} onClick={() => start.mutate()}>
            Verileri çek ve önizle
          </Button>
        }
      />

      {start.error && (
        <ErrorAlert error={start.error} sx={{ mb: 2 }}>
          {inProgress && active && (
            <Box sx={{ mt: 1 }}>
              <Link component={RouterLink} to={`/aktarimlar/${active.id}`}>
                Devam eden aktarımı aç
              </Link>
            </Box>
          )}
        </ErrorAlert>
      )}
      {!start.error && active && (
        <Alert
          severity="info"
          sx={{ mb: 2 }}
          action={
            <Button color="inherit" size="small" component={RouterLink} to={`/aktarimlar/${active.id}`}>
              Aç
            </Button>
          }
        >
          Devam eden bir aktarım var ({formatDateTime(active.requestedAt)}, {active.requestedBy}).
        </Alert>
      )}

      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Typography variant="subtitle1" sx={{ fontWeight: 600, mb: 1 }}>
            Nasıl çalışır?
          </Typography>
          <Box component="ol" sx={{ m: 0, pl: 2.5, display: 'grid', gap: 1 }}>
            {howItWorks.map(([title, text]) => (
              <li key={title}>
                <Typography variant="body2" sx={{ fontWeight: 600 }}>
                  {title}
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {text}
                </Typography>
              </li>
            ))}
          </Box>
        </CardContent>
      </Card>

      <Card>
        {imports.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {imports.isError && <ErrorAlert error={imports.error} onRetry={() => void imports.refetch()} sx={{ m: 2 }} />}
        {imports.data && imports.data.items.length === 0 && (
          <EmptyState icon={<CloudSyncOutlined />} title="Henüz aktarım yapılmadı" description="İlk aktarımı başlatmak için “Verileri çek ve önizle” düğmesini kullanın." />
        )}
        {imports.data && imports.data.items.length > 0 && (
          <>
            <TableContainer>
              <Table size="small" aria-label="Geçmiş aktarımlar">
                <TableHead>
                  <TableRow>
                    <TableCell>Başlangıç</TableCell>
                    <TableCell>Başlatan</TableCell>
                    <TableCell>Durum</TableCell>
                    <TableCell align="right">Satır</TableCell>
                    <TableCell align="right">Yeni</TableCell>
                    <TableCell align="right">Güncelleme</TableCell>
                    <TableCell align="right">Hatalı / çakışan</TableCell>
                    <TableCell>Onaylayan</TableCell>
                    <TableCell>Bitiş</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {imports.data.items.map((item) => (
                    <TableRow key={item.id} hover sx={{ cursor: 'pointer' }} onClick={() => navigate(`/aktarimlar/${item.id}`)}>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>
                        <Link component={RouterLink} to={`/aktarimlar/${item.id}`} onClick={(event) => event.stopPropagation()} underline="hover">
                          {formatDateTime(item.requestedAt)}
                        </Link>
                      </TableCell>
                      <TableCell>{item.requestedBy}</TableCell>
                      <TableCell>
                        <ImportStatusChip status={item.status} />
                      </TableCell>
                      <TableCell align="right">{item.totalRows}</TableCell>
                      <TableCell align="right">{item.counts.create}</TableCell>
                      <TableCell align="right">{item.counts.update}</TableCell>
                      <TableCell align="right">{item.counts.invalid + item.counts.conflict}</TableCell>
                      <TableCell>{item.commitRequestedBy ?? '—'}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(item.completedAt)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
            <TablePagination
              component="div"
              count={imports.data.totalCount}
              page={page - 1}
              rowsPerPage={20}
              rowsPerPageOptions={[20]}
              onPageChange={(_, value) => setPage(value + 1)}
            />
          </>
        )}
      </Card>
    </>
  )
}
