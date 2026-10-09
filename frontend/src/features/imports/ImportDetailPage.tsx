import { Alert, AlertTitle, Box, Button, Card, CardContent, Grid, LinearProgress, Link, MenuItem, Stack, Step, StepLabel, Stepper, Table, TableBody, TableCell, TableContainer, TableHead, TablePagination, TableRow, TextField, Typography } from '@mui/material'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Link as RouterLink, useParams } from 'react-router'
import { importsApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import { ImportRowOutcomeValues, type ImportDto, type ImportRowAction, type ImportRowOutcome, type ImportStatus } from '../../api/types.gen'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { NotFoundPage } from '../../components/StatePages'
import { StatTile } from '../../components/stats'
import { ImportRowActionChip, ImportRowOutcomeChip, ImportStatusChip } from '../../components/StatusChips'
import { formatDateTime, formatTime } from '../../lib/format'
import { importRowActionLabels, importRowOutcomeLabels } from '../../lib/labels'

const POLLING_STATUSES: ImportStatus[] = ['Pending', 'Committing']
const STEP_BY_STATUS: Partial<Record<ImportStatus, number>> = { Pending: 0, Ready: 1, Committing: 2, Completed: 4 }
const ROWS_PAGE_SIZE = 50

const actionTiles: { action: ImportRowAction; key: keyof ImportDto['counts']; hint: string }[] = [
  { action: 'Create', key: 'create', hint: 'Sisteme yeni öğrenci olarak eklenecek' },
  { action: 'Update', key: 'update', hint: 'Kimlik / okul bilgisi güncellenecek' },
  { action: 'Unchanged', key: 'unchanged', hint: 'Sistemdeki kayıtla aynı' },
  { action: 'PendingRegistration', key: 'pendingRegistration', hint: 'Öğrencinin onay bekleyen kendi kaydı var' },
  { action: 'Conflict', key: 'conflict', hint: 'Başka bir kayıtla çakışıyor; uygulanmaz' },
  { action: 'Invalid', key: 'invalid', hint: 'Okuldan gelen veri hatalı; uygulanmaz' },
  { action: 'Ignored', key: 'ignored', hint: 'Aktarım kapsamı dışında' },
]

/**
 * Aktarım detayı. Önizleme hazırlanırken ve uygulanırken durum 2 sn'de bir sorulur
 * (Pending → Ready → Committing → Completed). Önizleme hazırken satırlar incelenip onaylanır.
 */
export default function ImportDetailPage() {
  const { importId = '' } = useParams()
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [actionFilter, setActionFilter] = useState<ImportRowAction | ''>('')
  const [outcomeFilter, setOutcomeFilter] = useState<ImportRowOutcome | ''>('')
  const [page, setPage] = useState(1)
  const [confirm, setConfirm] = useState<'commit' | 'cancel' | null>(null)

  const importQuery = useQuery({
    queryKey: queryKeys.imports.detail(importId),
    queryFn: () => importsApi.get(importId),
    refetchInterval: (query) => (query.state.data && POLLING_STATUSES.includes(query.state.data.status) ? 2000 : false),
    retry: false,
  })
  const data = importQuery.data

  const rowFilter = { action: actionFilter || undefined, outcome: outcomeFilter || undefined, page, pageSize: ROWS_PAGE_SIZE }
  const rows = useQuery({
    queryKey: [...queryKeys.imports.rows(importId, rowFilter), data?.status, data?.processedRows],
    queryFn: () => importsApi.rows(importId, rowFilter),
    enabled: !!data && data.status !== 'Pending',
    placeholderData: keepPreviousData,
  })

  // Aktarım bitince öğrenci listeleri ve panel güncel veriyi göstersin
  const previousStatus = useRef<ImportStatus | undefined>(undefined)
  useEffect(() => {
    if (previousStatus.current === 'Committing' && data?.status === 'Completed') {
      void queryClient.invalidateQueries({ queryKey: queryKeys.students.all })
      void queryClient.invalidateQueries({ queryKey: queryKeys.admin.dashboard })
      notify.success('Aktarım tamamlandı.')
    }
    previousStatus.current = data?.status
  }, [data?.status, notify, queryClient])

  const onChanged = (updated: ImportDto) => {
    queryClient.setQueryData(queryKeys.imports.detail(importId), updated)
    void queryClient.invalidateQueries({ queryKey: queryKeys.imports.all })
    setConfirm(null)
  }
  const commit = useMutation({ mutationFn: () => importsApi.commit(importId, { version: data!.version }), onSuccess: onChanged })
  const cancel = useMutation({
    mutationFn: () => importsApi.cancel(importId, { version: data!.version }),
    onSuccess: (updated) => {
      onChanged(updated)
      notify.info('Aktarım iptal edildi; okuldan gelen veriler silindi.')
    },
  })

  if (importQuery.isPending) return <PageLoader />
  if (importQuery.isError) {
    if (isApiError(importQuery.error) && importQuery.error.status === 404) return <NotFoundPage />
    return <ErrorAlert error={importQuery.error} onRetry={() => void importQuery.refetch()} />
  }
  if (!data) return null

  const committed = data.status === 'Committing' || data.status === 'Completed'
  const step = STEP_BY_STATUS[data.status]
  const progress = data.totalRows > 0 ? Math.round((data.processedRows / data.totalRows) * 100) : 0
  const toApply = data.counts.create + data.counts.update

  return (
    <>
      <PageHeader
        title="Okul sisteminden aktarım"
        subtitle={`${data.requestedBy} · ${formatDateTime(data.requestedAt)} · Kaynak: ${data.source}`}
        back={{ to: '/aktarimlar', label: 'Aktarımlar' }}
        chips={<ImportStatusChip status={data.status} />}
        actions={
          data.status === 'Ready' && (
            <>
              <Button variant="outlined" color="error" onClick={() => setConfirm('cancel')}>
                İptal et
              </Button>
              <Button variant="contained" onClick={() => setConfirm('commit')} disabled={toApply === 0}>
                Onayla ve uygula
              </Button>
            </>
          )
        }
      />

      <Stack spacing={2}>
        {step !== undefined && (
          <Card>
            <CardContent>
              <Stepper activeStep={step} alternativeLabel>
                {['Önizleme hazırlanıyor', 'İnceleme ve onay', 'Uygulanıyor', 'Tamamlandı'].map((label) => (
                  <Step key={label}>
                    <StepLabel>{label}</StepLabel>
                  </Step>
                ))}
              </Stepper>
              {data.status === 'Pending' && (
                <Box sx={{ mt: 3 }} role="status">
                  <LinearProgress />
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
                    Okul sisteminden veriler alınıyor ve sistemdeki kayıtlarla karşılaştırılıyor…
                  </Typography>
                </Box>
              )}
              {data.status === 'Committing' && (
                <Box sx={{ mt: 3 }} role="status">
                  <LinearProgress variant="determinate" value={progress} />
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
                    Uygulanıyor: {data.processedRows} / {data.totalRows} satır (%{progress}). Bu sayfadan ayrılabilirsiniz; işlem arka planda sürer.
                  </Typography>
                </Box>
              )}
            </CardContent>
          </Card>
        )}

        {data.status === 'Ready' && data.expiresAt && toApply > 0 && (
          <Alert severity="info">
            Önizleme saat <strong>{formatTime(data.expiresAt)}</strong>'e kadar geçerli. Onaylandığında {toApply} kayıt uygulanır; çakışan ve hatalı
            satırlar atlanır. Her satır uygulanmadan önce yeniden kontrol edilir.
          </Alert>
        )}
        {data.status === 'Ready' && toApply === 0 && (
          <Alert severity="success">
            Okul sistemindeki kayıtlarla sistem güncel; uygulanacak yeni kayıt veya güncelleme yok. Hatalı ve çakışan satırları aşağıda
            inceleyebilir, ardından aktarımı iptal edebilirsiniz.
          </Alert>
        )}
        {data.status === 'Failed' && (
          <Alert severity="error">
            <AlertTitle>Aktarım başarısız oldu</AlertTitle>
            {data.failureReason ?? 'Okul sistemine ulaşılamadı veya veriler işlenemedi.'} Yeni bir aktarım başlatabilirsiniz.
          </Alert>
        )}
        {data.status === 'Expired' && (
          <Alert severity="warning">
            Önizlemenin süresi doldu; okul verisi bu arada değişmiş olabileceği için uygulanmadı.{' '}
            <Link component={RouterLink} to="/aktarimlar">
              Verileri yeniden çekin
            </Link>
            .
          </Alert>
        )}
        {data.status === 'Cancelled' && <Alert severity="info">Bu aktarım iptal edildi; hiçbir kayıt değiştirilmedi.</Alert>}
        {data.status === 'Completed' && (
          <Alert severity="success">
            {formatDateTime(data.completedAt)} tarihinde tamamlandı: {data.counts.applied} satır uygulandı
            {data.counts.failed > 0 ? `, ${data.counts.failed} satır başarısız oldu` : ''}. Onaylayan: {data.commitRequestedBy}.
          </Alert>
        )}

        {data.status !== 'Pending' && (
          <>
            <Grid container spacing={1.5}>
              {actionTiles.map((tile) => (
                <Grid key={tile.action} size={{ xs: 6, sm: 4, md: 3 }}>
                  <StatTile
                    label={importRowActionLabels[tile.action]}
                    value={data.counts[tile.key]}
                    caption={tile.hint}
                    selected={actionFilter === tile.action}
                    onClick={() => {
                      setActionFilter(actionFilter === tile.action ? '' : tile.action)
                      setPage(1)
                    }}
                  />
                </Grid>
              ))}
            </Grid>

            <Card>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ p: 2, alignItems: { sm: 'center' } }}>
                <Typography variant="subtitle1" sx={{ fontWeight: 600, flexGrow: 1 }}>
                  Satırlar ({data.totalRows})
                </Typography>
                <TextField
                  select
                  label="İşlem"
                  value={actionFilter}
                  onChange={(event) => {
                    setActionFilter(event.target.value as ImportRowAction | '')
                    setPage(1)
                  }}
                  fullWidth={false}
                  sx={{ width: { xs: '100%', sm: 240 } }}
                >
                  <MenuItem value="">Tümü</MenuItem>
                  {actionTiles.map((tile) => (
                    <MenuItem key={tile.action} value={tile.action}>
                      {importRowActionLabels[tile.action]}
                    </MenuItem>
                  ))}
                </TextField>
                {committed && (
                  <TextField
                    select
                    label="Sonuç"
                    value={outcomeFilter}
                    onChange={(event) => {
                      setOutcomeFilter(event.target.value as ImportRowOutcome | '')
                      setPage(1)
                    }}
                    fullWidth={false}
                    sx={{ width: { xs: '100%', sm: 200 } }}
                  >
                    <MenuItem value="">Tümü</MenuItem>
                    {ImportRowOutcomeValues.map((value) => (
                      <MenuItem key={value} value={value}>
                        {importRowOutcomeLabels[value]}
                      </MenuItem>
                    ))}
                  </TextField>
                )}
              </Stack>
              {rows.isFetching && <LinearProgress sx={{ height: 2 }} />}
              {rows.isError && <ErrorAlert error={rows.error} onRetry={() => void rows.refetch()} sx={{ m: 2 }} />}
              {rows.data && (
                <>
                  <TableContainer>
                    <Table size="small" aria-label="Aktarım satırları">
                      <TableHead>
                        <TableRow>
                          <TableCell align="right">Satır</TableCell>
                          <TableCell>Öğrenci no</TableCell>
                          <TableCell>Ad soyad</TableCell>
                          <TableCell>İşlem</TableCell>
                          {committed && <TableCell>Sonuç</TableCell>}
                          <TableCell>Açıklama</TableCell>
                        </TableRow>
                      </TableHead>
                      <TableBody>
                        {rows.data.items.length === 0 && (
                          <TableRow>
                            <TableCell colSpan={committed ? 6 : 5} align="center" sx={{ py: 4, color: 'text.secondary' }}>
                              Bu filtreye uyan satır yok.
                            </TableCell>
                          </TableRow>
                        )}
                        {rows.data.items.map((row) => (
                          <TableRow key={row.rowNumber}>
                            <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                              {row.rowNumber}
                            </TableCell>
                            <TableCell sx={{ fontVariantNumeric: 'tabular-nums' }}>{row.studentNumber || '—'}</TableCell>
                            <TableCell>
                              {row.studentId ? (
                                <Link component={RouterLink} to={`/ogrenciler/${row.studentId}`} underline="hover">
                                  {row.fullName || '—'}
                                </Link>
                              ) : (
                                row.fullName || '—'
                              )}
                            </TableCell>
                            <TableCell>
                              <ImportRowActionChip action={row.action} />
                            </TableCell>
                            {committed && (
                              <TableCell>
                                <ImportRowOutcomeChip outcome={row.outcome} />
                              </TableCell>
                            )}
                            <TableCell sx={{ maxWidth: 480 }}>
                              {row.messages.length === 0
                                ? '—'
                                : row.messages.map((message) => (
                                    <Typography key={message} variant="body2" sx={{ overflowWrap: 'anywhere' }}>
                                      {message}
                                    </Typography>
                                  ))}
                            </TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </TableContainer>
                  <TablePagination
                    component="div"
                    count={rows.data.totalCount}
                    page={page - 1}
                    rowsPerPage={ROWS_PAGE_SIZE}
                    rowsPerPageOptions={[ROWS_PAGE_SIZE]}
                    onPageChange={(_, value) => setPage(value + 1)}
                  />
                </>
              )}
            </Card>
          </>
        )}
      </Stack>

      <ConfirmDialog
        open={confirm === 'commit'}
        title="Aktarım onaylansın mı?"
        confirmLabel="Onayla ve uygula"
        loading={commit.isPending}
        error={commit.error}
        onConfirm={() => commit.mutate()}
        onClose={() => {
          setConfirm(null)
          commit.reset()
        }}
      >
        {`${data.counts.create} yeni öğrenci eklenecek ve ${data.counts.update} kayıt güncellenecek. Yeni öğrencilere şifre belirleme bağlantısı e-postalanır. Çakışan (${data.counts.conflict}) ve hatalı (${data.counts.invalid}) satırlar uygulanmaz.`}
      </ConfirmDialog>
      <ConfirmDialog
        open={confirm === 'cancel'}
        title="Aktarım iptal edilsin mi?"
        confirmLabel="İptal et"
        confirmColor="error"
        loading={cancel.isPending}
        error={cancel.error}
        onConfirm={() => cancel.mutate()}
        onClose={() => {
          setConfirm(null)
          cancel.reset()
        }}
      >
        Hiçbir kayıt değiştirilmez ve okuldan gelen veriler silinir.
      </ConfirmDialog>
    </>
  )
}
