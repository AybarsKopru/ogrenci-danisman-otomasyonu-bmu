import AddIcon from '@mui/icons-material/Add'
import DeleteOutlineOutlined from '@mui/icons-material/DeleteOutlineOutlined'
import EditOutlined from '@mui/icons-material/EditOutlined'
import SearchIcon from '@mui/icons-material/Search'
import SupervisorAccountOutlined from '@mui/icons-material/SupervisorAccountOutlined'
import {
  Button,
  Card,
  Grid,
  IconButton,
  InputAdornment,
  LinearProgress,
  Link,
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
  Tooltip,
  Typography,
} from '@mui/material'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink } from 'react-router'
import { advisorsApi, trashApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { AdvisorListItemDto } from '../../api/types.gen'
import { useCurrentUser } from '../../auth/AuthContext'
import { hasAnyRole } from '../../auth/roles'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { ActiveChip } from '../../components/StatusChips'
import { useDebouncedValue } from '../../lib/hooks'
import { Roles } from '../../lib/labels'
import { useFaculties } from '../organization/useFaculties'
import { MoveToTrashDialog } from '../trash/MoveToTrashDialog'
import { AdvisorFormDialog } from './AdvisorFormDialog'

/** Danışman listesi (Admin ve Okul Yetkilisi). Danışman hesabı açma, düzenleme ve silme yalnızca Admin'dedir. */
export default function AdvisorListPage() {
  const user = useCurrentUser()
  const admin = hasAnyRole(user, [Roles.Admin])
  const faculties = useFaculties()
  const [search, setSearch] = useState('')
  const [facultyId, setFacultyId] = useState('')
  const [departmentId, setDepartmentId] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(20)
  const [dialog, setDialog] = useState<{ advisorId?: string } | null>(null)
  const [deleting, setDeleting] = useState<AdvisorListItemDto | null>(null)
  const debouncedSearch = useDebouncedValue(search.trim())

  const filter = {
    search: debouncedSearch || undefined,
    facultyId: facultyId || undefined,
    departmentId: departmentId || undefined,
    page,
    pageSize,
  }
  const advisors = useQuery({ queryKey: queryKeys.advisors.list(filter), queryFn: () => advisorsApi.list(filter), placeholderData: keepPreviousData })

  const departments = facultyId
    ? (faculties.data?.find((faculty) => faculty.id === facultyId)?.departments ?? [])
    : (faculties.data ?? []).flatMap((faculty) => faculty.departments)
  const data = advisors.data

  return (
    <>
      <PageHeader
        title="Danışmanlar"
        subtitle="Her danışmanın şu anki öğrenci sayısı görünür; öğrencilerini görmek için satırdaki bağlantıyı kullanın."
        actions={
          admin && (
            <Button variant="contained" startIcon={<AddIcon />} onClick={() => setDialog({})}>
              Yeni danışman
            </Button>
          )
        }
      />
      <Card>
        <Grid container spacing={1.5} sx={{ p: 2 }}>
          <Grid size={{ xs: 12, md: 4 }}>
            <TextField
              label="Ara"
              placeholder="Ad, soyad veya e-posta"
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
          <Grid size={{ xs: 12, sm: 6, md: 4 }}>
            <TextField
              select
              label="Fakülte"
              value={facultyId}
              onChange={(event) => {
                setFacultyId(event.target.value)
                setDepartmentId('')
                setPage(1)
              }}
            >
              <MenuItem value="">Tümü</MenuItem>
              {(faculties.data ?? []).map((faculty) => (
                <MenuItem key={faculty.id} value={faculty.id}>
                  {faculty.name}
                </MenuItem>
              ))}
            </TextField>
          </Grid>
          <Grid size={{ xs: 12, sm: 6, md: 4 }}>
            <TextField
              select
              label="Bölüm"
              value={departmentId}
              onChange={(event) => {
                setDepartmentId(event.target.value)
                setPage(1)
              }}
            >
              <MenuItem value="">Tümü</MenuItem>
              {departments.map((department) => (
                <MenuItem key={department.id} value={department.id}>
                  {department.name} ({department.code})
                </MenuItem>
              ))}
            </TextField>
          </Grid>
        </Grid>

        {advisors.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {advisors.isError && <ErrorAlert error={advisors.error} onRetry={() => void advisors.refetch()} sx={{ m: 2 }} />}
        {data && data.items.length === 0 && <EmptyState icon={<SupervisorAccountOutlined />} title="Danışman bulunamadı" />}
        {data && data.items.length > 0 && (
          <>
            <TableContainer>
              <Table size="small" aria-label="Danışman listesi">
                <TableHead>
                  <TableRow>
                    <TableCell>Ad soyad</TableCell>
                    <TableCell>Bölüm</TableCell>
                    <TableCell>E-posta</TableCell>
                    <TableCell align="right">Aktif öğrenci</TableCell>
                    <TableCell>Durum</TableCell>
                    <TableCell align="right">İşlemler</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.map((advisor) => (
                    <TableRow key={advisor.id} hover>
                      <TableCell sx={{ fontWeight: 500 }}>{advisor.fullName}</TableCell>
                      <TableCell>
                        {advisor.department.name}
                        <Typography variant="caption" color="text.secondary" component="div">
                          {advisor.department.facultyName}
                        </Typography>
                      </TableCell>
                      <TableCell>{advisor.email}</TableCell>
                      <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                        {advisor.activeStudentCount > 0 ? (
                          <Link component={RouterLink} to={`/ogrenciler?advisorId=${advisor.id}`} underline="hover">
                            {advisor.activeStudentCount}
                          </Link>
                        ) : (
                          0
                        )}
                      </TableCell>
                      <TableCell>
                        <ActiveChip active={advisor.isActive} />
                      </TableCell>
                      <TableCell align="right">
                        <Stack direction="row" spacing={0.5} sx={{ justifyContent: 'flex-end' }}>
                          <Button size="small" component={RouterLink} to={`/ogrenciler?advisorId=${advisor.id}`}>
                            Öğrencileri
                          </Button>
                          {admin && (
                            <Tooltip title="Düzenle">
                              <IconButton size="small" aria-label={`${advisor.fullName} düzenle`} onClick={() => setDialog({ advisorId: advisor.id })}>
                                <EditOutlined fontSize="small" />
                              </IconButton>
                            </Tooltip>
                          )}
                          {admin && (
                            <Tooltip title="Sil">
                              <IconButton size="small" color="error" aria-label={`${advisor.fullName} sil`} onClick={() => setDeleting(advisor)}>
                                <DeleteOutlineOutlined fontSize="small" />
                              </IconButton>
                            </Tooltip>
                          )}
                        </Stack>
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
      {dialog && <AdvisorFormDialog advisorId={dialog.advisorId} onClose={() => setDialog(null)} />}
      {deleting && (
        <MoveToTrashDialog
          name={deleting.fullName}
          description={
            deleting.activeStudentCount > 0
              ? `Bu danışmanın ${deleting.activeStudentCount} aktif öğrencisi var; silmeden önce öğrencilerini başka bir danışmana aktarmanız gerekir.`
              : 'Danışman listelerden kalkar, hesabı kapanır ve açık oturumları sonlanır. Yazdığı notlar öğrencilerde kalır ("Silinmiş danışman" olarak görünür). Çöp kutusu sayfasından geri alınabilir.'
          }
          onSubmit={async (reason) => {
            // Listede sürüm bilgisi yok: güncel sürüm silmeden hemen önce okunur
            const current = await advisorsApi.get(deleting.id)
            await trashApi.moveAdvisor(deleting.id, { reason, version: current.version })
          }}
          onClose={() => setDeleting(null)}
        />
      )}
    </>
  )
}
