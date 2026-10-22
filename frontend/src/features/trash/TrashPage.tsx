import DeleteOutlineOutlined from '@mui/icons-material/DeleteOutlineOutlined'
import RestoreFromTrashOutlined from '@mui/icons-material/RestoreFromTrashOutlined'
import SearchIcon from '@mui/icons-material/Search'
import {
  Button,
  Card,
  InputAdornment,
  LinearProgress,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  Tabs,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { trashApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { TrashItemDto, TrashItemType } from '../../api/types.gen'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { formatDateTime } from '../../lib/format'
import { useDebouncedValue } from '../../lib/hooks'

const PAGE_SIZE = 20

const tabs: { key: string; type: TrashItemType; label: string }[] = [
  { key: 'ogrenci', type: 'Student', label: 'Öğrenciler' },
  { key: 'danisman', type: 'Advisor', label: 'Danışmanlar' },
]

/**
 * Silinen öğrenci ve danışmanlar (yalnızca Admin). Silme kalıcı değildir: kayıt buradan geri alınınca ekranlara döner
 * ve giriş hesabı yeniden açılır. Arama metni (kişisel veri) adres çubuğuna yazılmaz; yalnızca sekme yazılır.
 */
export default function TrashPage() {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [params, setParams] = useSearchParams()
  const tab = tabs.find((t) => t.key === params.get('tur')) ?? tabs[0]
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [restoring, setRestoring] = useState<TrashItemDto | null>(null)
  const debouncedSearch = useDebouncedValue(search.trim())

  const filter = { type: tab.type, search: debouncedSearch || undefined, page, pageSize: PAGE_SIZE }
  const items = useQuery({ queryKey: queryKeys.trash.list(filter), queryFn: () => trashApi.list(filter), placeholderData: keepPreviousData })

  const restore = useMutation({
    mutationFn: (item: TrashItemDto) => (item.type === 'Student' ? trashApi.restoreStudent(item.id) : trashApi.restoreAdvisor(item.id)),
    onSuccess: (_, item) => {
      for (const queryKey of [queryKeys.trash.all, queryKeys.students.all, queryKeys.advisors.all, queryKeys.users.all, queryKeys.admin.dashboard]) {
        void queryClient.invalidateQueries({ queryKey })
      }
      notify.success(
        item.type === 'Student'
          ? `${item.fullName} geri alındı. Öğrenciye yeniden danışman atamayı unutmayın.`
          : `${item.fullName} geri alındı; danışman listesinde yeniden görünüyor.`,
      )
      setRestoring(null)
    },
  })

  const data = items.data

  return (
    <>
      <PageHeader
        title="Çöp kutusu"
        subtitle="Silinen öğrenci ve danışmanlar burada durur; geri alınınca kayıt ve giriş hesabı eski haline döner. Her işlem log'a yazılır."
      />
      <Card>
        <Tabs
          value={tab.key}
          onChange={(_, key: string) => {
            setParams(key === tabs[0].key ? {} : { tur: key }, { replace: true })
            setPage(1)
          }}
          sx={{ px: 2, borderBottom: 1, borderColor: 'divider' }}
        >
          {tabs.map((t) => (
            <Tab key={t.key} value={t.key} label={t.label} />
          ))}
        </Tabs>
        <TextField
          label="Ara"
          placeholder={tab.type === 'Student' ? 'Ad, soyad, öğrenci no veya e-posta' : 'Ad, soyad veya e-posta'}
          value={search}
          onChange={(event) => {
            setSearch(event.target.value)
            setPage(1)
          }}
          sx={{ p: 2, maxWidth: 480 }}
          slotProps={{
            input: {
              startAdornment: (
                <InputAdornment position="start">
                  <SearchIcon fontSize="small" />
                </InputAdornment>
              ),
            },
          }}
        />

        {items.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {items.isError && <ErrorAlert error={items.error} onRetry={() => void items.refetch()} sx={{ m: 2 }} />}
        {data && data.items.length === 0 && (
          <EmptyState icon={<DeleteOutlineOutlined />} title="Çöp kutusu boş" description={`Silinmiş ${tab.label.toLocaleLowerCase('tr')} yok.`} />
        )}
        {data && data.items.length > 0 && (
          <>
            <TableContainer>
              <Table size="small" aria-label={`Silinmiş ${tab.label.toLocaleLowerCase('tr')}`}>
                <TableHead>
                  <TableRow>
                    <TableCell>Ad soyad</TableCell>
                    <TableCell>{tab.type === 'Student' ? 'Numara · bölüm' : 'Bölüm'}</TableCell>
                    <TableCell>Silinme zamanı</TableCell>
                    <TableCell>Silen</TableCell>
                    <TableCell>Gerekçe</TableCell>
                    <TableCell align="right">İşlem</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.map((item) => (
                    <TableRow key={item.id} hover>
                      <TableCell sx={{ fontWeight: 500 }}>
                        {item.fullName}
                        <Typography variant="caption" color="text.secondary" component="div">
                          {item.email}
                        </Typography>
                      </TableCell>
                      <TableCell>{item.detail}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums' }}>{formatDateTime(item.deletedAt)}</TableCell>
                      <TableCell>{item.deletedByName}</TableCell>
                      <TableCell sx={{ maxWidth: 320, overflowWrap: 'anywhere' }}>{item.reason}</TableCell>
                      <TableCell align="right">
                        <Button size="small" startIcon={<RestoreFromTrashOutlined />} onClick={() => setRestoring(item)} aria-label={`${item.fullName} geri al`}>
                          Geri al
                        </Button>
                      </TableCell>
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
              onPageChange={(_, value) => setPage(value + 1)}
            />
          </>
        )}
      </Card>

      {restoring && (
        <ConfirmDialog
          open
          title={`${restoring.fullName} geri alınsın mı?`}
          confirmLabel="Geri al"
          loading={restore.isPending}
          error={restore.error}
          onConfirm={() => restore.mutate(restoring)}
          onClose={() => {
            restore.reset()
            setRestoring(null)
          }}
        >
          {restoring.type === 'Student'
            ? 'Öğrenci kaydı ekranlara döner ve silinmeden önce açıksa giriş hesabı yeniden açılır. Danışman ataması geri gelmez; yeniden atamanız gerekir.'
            : 'Danışman listelere döner ve silinmeden önce açıksa giriş hesabı yeniden açılır.'}
        </ConfirmDialog>
      )}
    </>
  )
}
