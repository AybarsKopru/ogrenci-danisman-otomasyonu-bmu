import AddIcon from '@mui/icons-material/Add'
import ManageAccountsOutlined from '@mui/icons-material/ManageAccountsOutlined'
import MoreVert from '@mui/icons-material/MoreVert'
import SearchIcon from '@mui/icons-material/Search'
import {
  Button,
  Card,
  Grid,
  IconButton,
  InputAdornment,
  LinearProgress,
  ListItemText,
  Menu,
  MenuItem,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { usersApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { UserListItemDto } from '../../api/types.gen'
import { useCurrentUser } from '../../auth/AuthContext'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { ActiveChip, SoftChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'
import { useDebouncedValue } from '../../lib/hooks'
import { roleLabels, Roles } from '../../lib/labels'
import { CreateStaffDialog } from './CreateStaffDialog'

type PendingAction = { kind: 'deactivate' | 'activate' | 'reset'; user: UserListItemDto }

const actionText: Record<PendingAction['kind'], { title: string; confirm: string; body: (name: string) => string; done: string }> = {
  deactivate: {
    title: 'Hesap pasifleştirilsin mi?',
    confirm: 'Pasifleştir',
    body: (name) => `${name} artık giriş yapamaz ve açık oturumları hemen kapanır. Kayıtları silinmez; hesap daha sonra yeniden etkinleştirilebilir.`,
    done: 'Hesap pasifleştirildi.',
  },
  activate: {
    title: 'Hesap etkinleştirilsin mi?',
    confirm: 'Etkinleştir',
    body: (name) => `${name} yeniden giriş yapabilecek.`,
    done: 'Hesap etkinleştirildi.',
  },
  reset: {
    title: 'Şifre sıfırlama bağlantısı gönderilsin mi?',
    confirm: 'Gönder',
    body: (name) => `${name} adlı kişinin e-posta adresine 2 saat geçerli bir şifre sıfırlama bağlantısı gönderilir. Şifreyi siz görmezsiniz.`,
    done: 'Şifre sıfırlama bağlantısı gönderildi.',
  },
}

/** Kullanıcı hesapları (yalnızca Admin): personel hesabı açma, pasifleştirme, şifre sıfırlama bağlantısı. */
export default function UsersPage() {
  const currentUser = useCurrentUser()
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [search, setSearch] = useState('')
  const [role, setRole] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(20)
  const [creating, setCreating] = useState(false)
  const [menu, setMenu] = useState<{ anchor: HTMLElement; user: UserListItemDto } | null>(null)
  const [pending, setPending] = useState<PendingAction | null>(null)
  const debouncedSearch = useDebouncedValue(search.trim())

  const filter = {
    search: debouncedSearch || undefined,
    role: role || undefined,
    isActive: status === '' ? undefined : status === 'active',
    page,
    pageSize,
  }
  const users = useQuery({ queryKey: queryKeys.users.list(filter), queryFn: () => usersApi.list(filter), placeholderData: keepPreviousData })

  const action = useMutation({
    mutationFn: ({ kind, user }: PendingAction) =>
      kind === 'deactivate' ? usersApi.deactivate(user.id) : kind === 'activate' ? usersApi.activate(user.id) : usersApi.sendPasswordReset(user.id),
    onSuccess: (_, { kind }) => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.users.all })
      void queryClient.invalidateQueries({ queryKey: queryKeys.advisors.all })
      notify.success(actionText[kind].done)
      setPending(null)
    },
  })

  const openAction = (kind: PendingAction['kind']) => {
    if (menu) setPending({ kind, user: menu.user })
    setMenu(null)
    action.reset()
  }

  const data = users.data

  return (
    <>
      <PageHeader
        title="Kullanıcılar"
        subtitle="Hesaplar silinmez; ayrılan personelin hesabı pasifleştirilir."
        actions={
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => setCreating(true)}>
            Yeni personel
          </Button>
        }
      />
      <Card>
        <Grid container spacing={1.5} sx={{ p: 2 }}>
          <Grid size={{ xs: 12, md: 6 }}>
            <TextField
              label="Ara"
              placeholder="Ad soyad veya e-posta"
              value={search}
              onChange={(event) => {
                setSearch(event.target.value)
                setPage(1)
              }}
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
          </Grid>
          <Grid size={{ xs: 6, md: 3 }}>
            <TextField
              select
              label="Rol"
              value={role}
              onChange={(event) => {
                setRole(event.target.value)
                setPage(1)
              }}
            >
              <MenuItem value="">Tümü</MenuItem>
              {Object.values(Roles).map((value) => (
                <MenuItem key={value} value={value}>
                  {roleLabels[value]}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 6, md: 3 }}>
            <TextField
              select
              label="Durum"
              value={status}
              onChange={(event) => {
                setStatus(event.target.value)
                setPage(1)
              }}
            >
              <MenuItem value="">Tümü</MenuItem>
              <MenuItem value="active">Aktif</MenuItem>
              <MenuItem value="inactive">Pasif</MenuItem>
            </TextField>
          </Grid>
        </Grid>

        {users.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {users.isError && <ErrorAlert error={users.error} onRetry={() => void users.refetch()} sx={{ m: 2 }} />}
        {data && data.items.length === 0 && <EmptyState icon={<ManageAccountsOutlined />} title="Kullanıcı bulunamadı" />}
        {data && data.items.length > 0 && (
          <>
            <TableContainer>
              <Table size="small" aria-label="Kullanıcı listesi">
                <TableHead>
                  <TableRow>
                    <TableCell>Ad soyad</TableCell>
                    <TableCell>Rol</TableCell>
                    <TableCell>Durum</TableCell>
                    <TableCell>Oluşturulma</TableCell>
                    <TableCell>Son giriş</TableCell>
                    <TableCell align="right" />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.map((user) => (
                    <TableRow key={user.id} hover>
                      <TableCell>
                        <Typography variant="body2" sx={{ fontWeight: 500 }}>
                          {user.fullName}
                          {user.id === currentUser.id && (
                            <Typography component="span" variant="caption" color="text.secondary">
                              {' '}
                              (siz)
                            </Typography>
                          )}
                        </Typography>
                        <Typography variant="caption" color="text.secondary">
                          {user.email}
                        </Typography>
                      </TableCell>
                      <TableCell>
                        <Stack direction="row" spacing={0.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
                          {user.roles.map((value) => (
                            <SoftChip key={value} label={roleLabels[value] ?? value} tone={value === 'Admin' ? 'primary' : 'neutral'} />
                          ))}
                        </Stack>
                      </TableCell>
                      <TableCell>
                        <Stack direction="row" spacing={0.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
                          <ActiveChip active={user.isActive} />
                          {!user.emailConfirmed && <SoftChip label="Davet / doğrulama bekliyor" tone="warning" />}
                        </Stack>
                      </TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(user.createdAt)}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{user.lastLoginAt ? formatDateTime(user.lastLoginAt) : 'Hiç giriş yapmadı'}</TableCell>
                      <TableCell align="right">
                        <IconButton aria-label={`${user.fullName} için işlemler`} size="small" onClick={(event) => setMenu({ anchor: event.currentTarget, user })}>
                          <MoreVert fontSize="small" />
                        </IconButton>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
            <TablePagination
              component="div"
              count={data.totalCount}
              page={page - 1}
              rowsPerPage={pageSize}
              rowsPerPageOptions={[20, 50, 100]}
              onPageChange={(_, value) => setPage(value + 1)}
              onRowsPerPageChange={(event) => {
                setPageSize(Number(event.target.value))
                setPage(1)
              }}
            />
          </>
        )}
      </Card>

      <Menu anchorEl={menu?.anchor} open={!!menu} onClose={() => setMenu(null)}>
        <MenuItem onClick={() => openAction('reset')} disabled={!menu?.user.isActive}>
          <ListItemText primary="Şifre sıfırlama bağlantısı gönder" />
        </MenuItem>
        {menu?.user.isActive ? (
          <MenuItem onClick={() => openAction('deactivate')} disabled={menu.user.id === currentUser.id}>
            <ListItemText
              primary="Hesabı pasifleştir"
              secondary={menu.user.id === currentUser.id ? 'Kendi hesabınızı pasifleştiremezsiniz' : undefined}
            />
          </MenuItem>
        ) : (
          <MenuItem onClick={() => openAction('activate')}>
            <ListItemText primary="Hesabı etkinleştir" />
          </MenuItem>
        )}
      </Menu>

      {pending && (
        <ConfirmDialog
          open
          title={actionText[pending.kind].title}
          confirmLabel={actionText[pending.kind].confirm}
          confirmColor={pending.kind === 'deactivate' ? 'error' : 'primary'}
          loading={action.isPending}
          error={action.error}
          onConfirm={() => action.mutate(pending)}
          onClose={() => setPending(null)}
        >
          {actionText[pending.kind].body(pending.user.fullName)}
        </ConfirmDialog>
      )}
      {creating && <CreateStaffDialog onClose={() => setCreating(false)} />}
    </>
  )
}
