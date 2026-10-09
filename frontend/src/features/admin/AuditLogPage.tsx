import CloseIcon from '@mui/icons-material/Close'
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
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link as RouterLink, useSearchParams } from 'react-router'
import { adminApi, type AuditLogFilter } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { AuditCategoryValues, type AuditCategory, type AuditLogDto } from '../../api/types.gen'
import type { Tone } from '../../app/theme'
import { DetailList } from '../../components/DetailList'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { SoftChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'
import { auditActionLabels, auditCategoryLabels, auditReasonLabels, auditTableLabels, labelOf } from '../../lib/labels'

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
 * Değiştirilemez log kayıtları (yalnızca Admin). TC kimlik no maskeli, not içerikleri "[gizli]" olarak yazılır;
 * Admin de bu verileri loglardan göremez. Bir öğrenciye göre filtrelenince "verilerime kim erişti" sorusu yanıtlanır.
 */
export default function AuditLogPage() {
  const [params, setParams] = useSearchParams()
  const [selected, setSelected] = useState<AuditLogDto | null>(null)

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

  const update = (changes: Partial<Record<string, string | undefined>>) => {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    if (!('page' in changes)) next.delete('page')
    setParams(next, { replace: true })
  }

  const data = logs.data
  const hasFilters = [...params.keys()].some((key) => key !== 'page')

  return (
    <>
      <PageHeader
        title="Log kayıtları"
        subtitle="Kayıtlar değiştirilemez ve silinemez. Kişisel veriler loglarda maskeli tutulur."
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
          <Grid size={{ xs: 12, sm: 4, md: 2 }}>
            <TextField select label="Kategori" value={filter.category ?? ''} onChange={(event) => update({ category: event.target.value || undefined })}>
              <MenuItem value="">Tümü</MenuItem>
              {AuditCategoryValues.map((value) => (
                <MenuItem key={value} value={value}>
                  {auditCategoryLabels[value]}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 12, sm: 4, md: 2 }}>
            <TextField select label="İşlem" value={filter.action ?? ''} onChange={(event) => update({ action: event.target.value || undefined })}>
              <MenuItem value="">Tümü</MenuItem>
              {Object.entries(auditActionLabels).map(([value, label]) => (
                <MenuItem key={value} value={value}>
                  {label}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 12, sm: 4, md: 2 }}>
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
            {filter.userId && <Chip label="Seçili kullanıcının işlemleri" onDelete={() => update({ userId: undefined })} color="primary" variant="outlined" />}
            {filter.subjectStudentId && (
              <Chip label="Seçili öğrenciyle ilgili kayıtlar" onDelete={() => update({ subjectStudentId: undefined })} color="primary" variant="outlined" />
            )}
            {filter.recordId && <Chip label={`Kayıt: ${filter.recordId}`} onDelete={() => update({ recordId: undefined })} color="primary" variant="outlined" />}
            <Button size="small" startIcon={<FilterAltOffOutlined />} onClick={() => setParams(new URLSearchParams(), { replace: true })}>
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
                    <TableCell>Tablo</TableCell>
                    <TableCell>Kullanıcı</TableCell>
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
                      <TableCell>{labelOf(auditActionLabels, log.action)}</TableCell>
                      <TableCell>{labelOf(auditTableLabels, log.tableName)}</TableCell>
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
            onFilter={(changes) => {
              update(changes)
              setSelected(null)
            }}
          />
        )}
      </Drawer>
    </>
  )
}

function AuditLogDetail({
  log,
  onClose,
  onFilter,
}: {
  log: AuditLogDto
  onClose: () => void
  onFilter: (changes: Record<string, string | undefined>) => void
}) {
  const changes = useMemo(() => diff(log.oldValues, log.newValues), [log])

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
          { label: 'Kayıt', value: log.recordId, wide: true },
          {
            label: 'Kullanıcı',
            value: log.userId ? (
              <Link component="button" type="button" onClick={() => onFilter({ userId: log.userId ?? undefined })}>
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
                <Link component="button" type="button" onClick={() => onFilter({ subjectStudentId: log.subjectStudentId ?? undefined })}>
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
        {log.category === 'DataChange' ? 'Değişen alanlar' : 'Ayrıntılar'}
      </Typography>
      {changes.length === 0 ? (
        <Typography variant="body2" color="text.secondary">
          Ek bilgi yok.
        </Typography>
      ) : (
        <Table size="small" sx={{ tableLayout: 'fixed' }}>
          <TableHead>
            <TableRow>
              <TableCell sx={{ width: '30%' }}>Alan</TableCell>
              {log.category === 'DataChange' && <TableCell>Eski değer</TableCell>}
              <TableCell>{log.category === 'DataChange' ? 'Yeni değer' : 'Değer'}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {changes.map((change) => (
              <TableRow key={change.field}>
                <TableCell sx={{ fontFamily: 'monospace', fontSize: 12, overflowWrap: 'anywhere' }}>{change.field}</TableCell>
                {log.category === 'DataChange' && <TableCell sx={{ fontSize: 12, overflowWrap: 'anywhere', color: 'text.secondary' }}>{change.before}</TableCell>}
                <TableCell sx={{ fontSize: 12, overflowWrap: 'anywhere' }}>{change.after}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </Box>
  )
}

/** Eski ve yeni değerleri alan alan karşılaştırır (log kayıtlarında yalnızca değişen alanlar tutulur). */
function diff(oldValues: unknown, newValues: unknown) {
  const asRecord = (value: unknown): Record<string, unknown> =>
    value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : value === null || value === undefined ? {} : { değer: value }
  const before = asRecord(oldValues)
  const after = asRecord(newValues)
  const show = (field: string, value: unknown) => {
    if (value === undefined) return ''
    if (value === null) return '(boş)'
    if (field === 'reason' && typeof value === 'string') return labelOf(auditReasonLabels, value)
    return typeof value === 'object' ? JSON.stringify(value) : String(value)
  }
  return [...new Set([...Object.keys(before), ...Object.keys(after)])].map((field) => ({
    field,
    before: show(field, before[field]),
    after: show(field, after[field]),
  }))
}
