import CloseIcon from '@mui/icons-material/Close'
import FileDownloadOutlined from '@mui/icons-material/FileDownloadOutlined'
import FilterAltOffOutlined from '@mui/icons-material/FilterAltOffOutlined'
import HistoryOutlined from '@mui/icons-material/HistoryOutlined'
import {
  Box,
  Button,
  Card,
  Chip,
  Drawer,
  Grid,
  IconButton,
  LinearProgress,
  Link,
  MenuItem,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TablePagination,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link as RouterLink, useSearchParams } from 'react-router'
import { adminApi, type AuditLogFilter } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import { AuditCategoryValues, type AuditCategory, type AuditLogDto } from '../../api/types.gen'
import type { Tone } from '../../app/theme'
import { DetailList } from '../../components/DetailList'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { SoftChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'
import { saveFile } from '../../lib/hooks'
import { auditActionLabels, auditCategoryLabels, auditTableLabels, labelOf } from '../../lib/labels'
import { UserAutocomplete, type UserRef } from '../users/UserAutocomplete'

const PAGE_SIZE = 50
const TEXT_KEYS = ['action', 'tableName', 'recordId', 'userId', 'subjectStudentId'] as const

const categoryTones: Record<AuditCategory, Tone> = {
  DataChange: 'neutral',
  Security: 'warning',
  DataAccess: 'info',
}

/** "2026-10-09T11:30" (tarayıcı saati) ↔ ISO; tarih filtreleri için */
const toIso = (local: string) => (local ? new Date(local).toISOString() : undefined)
const toLocalInput = (iso: string | null) => {
  if (!iso) return ''
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

/**
 * Değiştirilemez log kayıtları (yalnızca Admin): kim, ne zaman, hangi kayıtta, neyi değiştirdi. Alan adları ve değerler
 * backend'den Türkçe gelir (ekran ve Excel aynı metni gösterir). TC kimlik no maskeli, not içerikleri "[gizli]" olarak yazılır;
 * Admin de bu verileri loglardan göremez. Bir öğrenciye göre filtrelenince "verilerime kim erişti" sorusu yanıtlanır.
 */
export default function AuditLogPage() {
  const notify = useNotify()
  const [params, setParams] = useSearchParams()
  const [selected, setSelected] = useState<AuditLogDto | null>(null)
  // Kullanıcı filtresinde adres çubuğunda yalnızca kimlik durur; seçilen kişinin adı ekranda tutulur
  const [selectedUser, setSelectedUser] = useState<UserRef | null>(null)

  const filter = useMemo<AuditLogFilter>(() => {
    const category = params.get('category')
    const value: AuditLogFilter = {
      from: params.get('from') ?? undefined,
      to: params.get('to') ?? undefined,
      category: AuditCategoryValues.includes(category as AuditCategory) ? (category as AuditCategory) : undefined,
      page: Math.max(1, Number(params.get('page')) || 1),
      pageSize: PAGE_SIZE,
    }
    for (const key of TEXT_KEYS) value[key] = params.get(key) ?? undefined
    return value
  }, [params])

  const logs = useQuery({ queryKey: queryKeys.admin.auditLogs(filter), queryFn: () => adminApi.auditLogs(filter), placeholderData: keepPreviousData })

  const exportMutation = useMutation({
    mutationFn: () => adminApi.exportAuditLogs(filter),
    onSuccess: (file) => saveFile(file.blob, file.fileName),
    onError: (error) => notify.error(errorMessage(error)),
  })

  const update = (changes: Partial<Record<string, string | undefined>>) => {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    if (!('page' in changes)) next.delete('page')
    setParams(next, { replace: true })
  }

  const filterByUser = (user: UserRef | null) => {
    setSelectedUser(user)
    update({ userId: user?.id })
  }

  const data = logs.data
  const hasFilters = [...params.keys()].some((key) => key !== 'page')
  const shownUser = selectedUser && selectedUser.id === filter.userId ? selectedUser : null
  const userChipLabel = shownUser ? `Kullanıcı: ${shownUser.fullName}` : 'Seçili kullanıcının işlemleri'

  return (
    <>
      <PageHeader
        title="Log kayıtları"
        subtitle="Kim, ne zaman, hangi kayıtta, neyi değiştirdi. Kayıtlar değiştirilemez ve silinemez; kişisel veriler maskeli tutulur."
        actions={
          <Button
            variant="outlined"
            startIcon={<FileDownloadOutlined />}
            loading={exportMutation.isPending}
            onClick={() => exportMutation.mutate()}
            disabled={!data || data.totalCount === 0}
          >
            Excel'e aktar
          </Button>
        }
      />
      <Card>
        <Grid container spacing={1.5} sx={{ p: 2 }}>
          <Grid size={{ xs: 12, sm: 6, md: 3 }}>
            <TextField
              label="Başlangıç"
              type="datetime-local"
              value={toLocalInput(filter.from ?? null)}
              onChange={(event) => update({ from: toIso(event.target.value) })}
              slotProps={{ inputLabel: { shrink: true } }}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 6, md: 3 }}>
            <TextField
              label="Bitiş"
              type="datetime-local"
              value={toLocalInput(filter.to ?? null)}
              onChange={(event) => update({ to: toIso(event.target.value) })}
              slotProps={{ inputLabel: { shrink: true } }}
            />
          </Grid>
          <Grid size={{ xs: 12, md: 6 }}>
            <UserAutocomplete
              label="İşlemi yapan kişi"
              value={shownUser}
              onChange={filterByUser}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField select label="Kategori" value={filter.category ?? ''} onChange={(event) => update({ category: event.target.value || undefined })}>
              <MenuItem value="">Tümü</MenuItem>
              {AuditCategoryValues.map((value) => (
                <MenuItem key={value} value={value}>
                  {auditCategoryLabels[value]}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField select label="İşlem" value={filter.action ?? ''} onChange={(event) => update({ action: event.target.value || undefined })}>
              <MenuItem value="">Tümü</MenuItem>
              {Object.entries(auditActionLabels).map(([value, label]) => (
                <MenuItem key={value} value={value}>
                  {label}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField select label="Tablo" value={filter.tableName ?? ''} onChange={(event) => update({ tableName: event.target.value || undefined })}>
              <MenuItem value="">Tümü</MenuItem>
              {Object.entries(auditTableLabels).map(([value, label]) => (
                <MenuItem key={value} value={value}>
                  {label}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
        </Grid>

        {hasFilters && (
          <Stack direction="row" spacing={1} useFlexGap sx={{ px: 2, pb: 2, alignItems: 'center', flexWrap: 'wrap' }}>
            {filter.userId && <Chip label={userChipLabel} onDelete={() => filterByUser(null)} color="primary" variant="outlined" />}
            {filter.subjectStudentId && (
              <Chip label="Seçili öğrenciyle ilgili kayıtlar" onDelete={() => update({ subjectStudentId: undefined })} color="primary" variant="outlined" />
            )}
            {filter.recordId && <Chip label={`Kayıt: ${filter.recordId}`} onDelete={() => update({ recordId: undefined })} color="primary" variant="outlined" />}
            <Button
              size="small"
              startIcon={<FilterAltOffOutlined />}
              onClick={() => {
                setSelectedUser(null)
                setParams(new URLSearchParams(), { replace: true })
              }}
            >
              Filtreleri temizle
            </Button>
          </Stack>
        )}

        {logs.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {logs.isError && <ErrorAlert error={logs.error} onRetry={() => void logs.refetch()} sx={{ m: 2 }} />}
        {data && data.items.length === 0 && <EmptyState icon={<HistoryOutlined />} title="Kayıt bulunamadı" description="Seçilen filtrelere uyan log kaydı yok." />}
        {data && data.items.length > 0 && (
          <>
            <TableContainer>
              <Table size="small" aria-label="Log kayıtları">
                <TableHead>
                  <TableRow>
                    <TableCell>Zaman</TableCell>
                    <TableCell>Kategori</TableCell>
                    <TableCell>İşlem</TableCell>
                    <TableCell>Kayıt</TableCell>
                    <TableCell>Ne değişti</TableCell>
                    <TableCell>Kim yaptı</TableCell>
                    <TableCell>IP</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.map((log) => (
                    <TableRow key={log.id} hover sx={{ cursor: 'pointer' }} onClick={() => setSelected(log)} selected={selected?.id === log.id}>
                      <TableCell sx={{ whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums' }}>{formatDateTime(log.timestamp)}</TableCell>
                      <TableCell>
                        <SoftChip label={auditCategoryLabels[log.category]} tone={categoryTones[log.category]} />
                      </TableCell>
                      <TableCell>
                        {labelOf(auditActionLabels, log.action)}
                        <Typography variant="caption" color="text.secondary" component="div">
                          {labelOf(auditTableLabels, log.tableName)}
                        </Typography>
                      </TableCell>
                      <TableCell sx={{ maxWidth: 220, overflowWrap: 'anywhere' }}>{log.recordLabel ?? '—'}</TableCell>
                      <TableCell sx={{ maxWidth: 280, overflowWrap: 'anywhere', color: 'text.secondary' }}>{summarize(log)}</TableCell>
                      <TableCell>
                        {log.userName ?? (log.userId ? 'Silinmiş kullanıcı' : 'Sistem')}
                        {log.userEmail && (
                          <Typography variant="caption" color="text.secondary" component="div">
                            {log.userEmail}
                          </Typography>
                        )}
                      </TableCell>
                      <TableCell sx={{ fontFamily: 'monospace', fontSize: 12 }}>{log.ipAddress ?? '—'}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
            <TablePagination
              component="div"
              count={data.totalCount}
              page={data.page - 1}
              rowsPerPage={PAGE_SIZE}
              rowsPerPageOptions={[PAGE_SIZE]}
              onPageChange={(_, page) => update({ page: page > 0 ? String(page + 1) : undefined })}
            />
          </>
        )}
      </Card>

      <Drawer
        anchor="right"
        open={!!selected}
        onClose={() => setSelected(null)}
        sx={{ zIndex: (t) => t.zIndex.modal }}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 560 } } } }}
      >
        {selected && (
          <AuditLogDetail
            log={selected}
            onClose={() => setSelected(null)}
            onFilterUser={() => {
              filterByUser({ id: selected.userId!, fullName: selected.userName ?? 'seçili kullanıcı' })
              setSelected(null)
            }}
            onFilterStudent={() => {
              update({ subjectStudentId: selected.subjectStudentId ?? undefined })
              setSelected(null)
            }}
          />
        )}
      </Drawer>
    </>
  )
}

/** Listede bir bakışta "ne oldu": değişen alanlar, silme gerekçesi veya olayın ayrıntısı. */
function summarize(log: AuditLogDto): string {
  const changes = log.changes
  if (log.action === 'Created') return 'Yeni kayıt'
  if (log.action === 'Deleted') return 'Kayıt kalıcı olarak silindi'
  if (log.action === 'MovedToTrash' || log.action === 'RestoredFromTrash') {
    const reason = changes.find((c) => c.field === 'DeletionReason')
    return reason?.newValue ? `Gerekçe: ${reason.newValue}` : ''
  }
  if (log.category === 'DataChange') {
    const labels = changes.map((c) => c.label)
    return labels.length === 0 ? '' : `${labels.slice(0, 3).join(', ')}${labels.length > 3 ? ` +${labels.length - 3} alan` : ''} değişti`
  }
  return changes
    .filter((c) => c.newValue)
    .slice(0, 2)
    .map((c) => `${c.label}: ${c.newValue}`)
    .join(' · ')
}

function AuditLogDetail({
  log,
  onClose,
  onFilterUser,
  onFilterStudent,
}: {
  log: AuditLogDto
  onClose: () => void
  onFilterUser: () => void
  onFilterStudent: () => void
}) {
  const dataChange = log.category === 'DataChange'

  return (
    <Box sx={{ p: 3 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 2 }}>
        <Typography variant="h6" component="h2">
          {labelOf(auditActionLabels, log.action)}
        </Typography>
        <IconButton aria-label="Kapat" onClick={onClose}>
          <CloseIcon />
        </IconButton>
      </Stack>
      <DetailList
        items={[
          { label: 'Zaman', value: formatDateTime(log.timestamp) },
          { label: 'Kategori', value: auditCategoryLabels[log.category] },
          { label: 'Tablo', value: labelOf(auditTableLabels, log.tableName) },
          { label: 'Kayıt', value: log.recordLabel ?? log.recordId, wide: true },
          {
            label: 'Kim yaptı',
            value: log.userId ? (
              <Link component="button" type="button" onClick={onFilterUser}>
                {log.userName ?? log.userId} — tüm işlemleri
              </Link>
            ) : (
              'Sistem'
            ),
            wide: true,
          },
          {
            label: 'İlgili öğrenci',
            value: log.subjectStudentId ? (
              <Stack direction="row" spacing={2}>
                <Link component={RouterLink} to={`/ogrenciler/${log.subjectStudentId}`}>
                  Öğrenciyi aç
                </Link>
                <Link component="button" type="button" onClick={onFilterStudent}>
                  Bu öğrenciyle ilgili tüm kayıtlar
                </Link>
              </Stack>
            ) : null,
            wide: true,
          },
          { label: 'IP adresi', value: log.ipAddress },
          { label: 'Destek kodu (traceId)', value: log.traceId, wide: true },
        ]}
      />
      <Typography variant="subtitle2" sx={{ mt: 3, mb: 1 }}>
        {dataChange ? 'Değişen alanlar' : 'Ayrıntılar'}
      </Typography>
      {log.changes.length === 0 ? (
        <Typography variant="body2" color="text.secondary">
          Ek bilgi yok.
        </Typography>
      ) : (
        <Table size="small" sx={{ tableLayout: 'fixed' }} aria-label={dataChange ? 'Değişen alanlar' : 'Ayrıntılar'}>
          <TableHead>
            <TableRow>
              <TableCell sx={{ width: '30%' }}>Alan</TableCell>
              {dataChange && <TableCell>Eski değer</TableCell>}
              <TableCell>{dataChange ? 'Yeni değer' : 'Değer'}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {log.changes.map((change) => (
              <TableRow key={change.field}>
                <TableCell sx={{ fontSize: 12, fontWeight: 500, overflowWrap: 'anywhere' }}>{change.label}</TableCell>
                {dataChange && <TableCell sx={{ fontSize: 12, overflowWrap: 'anywhere', color: 'text.secondary' }}>{shown(change.oldValue)}</TableCell>}
                <TableCell sx={{ fontSize: 12, overflowWrap: 'anywhere' }}>{shown(change.newValue)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </Box>
  )
}

const shown = (value: string | null | undefined) => value ?? '(boş)'
