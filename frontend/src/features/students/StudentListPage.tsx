import AddIcon from '@mui/icons-material/Add'
import FileDownloadOutlined from '@mui/icons-material/FileDownloadOutlined'
import FilterAltOffOutlined from '@mui/icons-material/FilterAltOffOutlined'
import SchoolOutlined from '@mui/icons-material/SchoolOutlined'
import SearchIcon from '@mui/icons-material/Search'
import TuneOutlined from '@mui/icons-material/TuneOutlined'
import {
  Box,
  Button,
  ButtonBase,
  Card,
  Chip,
  Grid,
  InputAdornment,
  LinearProgress,
  Link,
  MenuItem,
  Stack,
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
  useMediaQuery,
} from '@mui/material'
import { useTheme } from '@mui/material/styles'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link as RouterLink, useNavigate, useSearchParams } from 'react-router'
import { advisorsApi, studentsApi, type ExportFormat, type StudentFilter } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import { AcademicStatusValues, RegistrationStatusValues } from '../../api/types.gen'
import { useCurrentUser } from '../../auth/AuthContext'
import { isStaff } from '../../auth/roles'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { EmptyState } from '../../components/StatePages'
import { AcademicStatusChip, RegistrationStatusChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'
import { saveFile, useDebouncedValue } from '../../lib/hooks'
import { academicStatusLabels, classYearLabel, classYearOptions, registrationStatusLabels } from '../../lib/labels'
import { useMemoryState } from '../../lib/memoryState'
import { useFaculties } from '../organization/useFaculties'
import { activeQuickView, PAGE_SIZES, quickViews, readListState, sortOptions, writeListState, type StudentListState } from './studentListParams'

/**
 * Öğrenci listesi. Admin ve Okul Yetkilisi tüm öğrencileri, danışman yalnızca şu an kendisine atanmış
 * öğrencileri görür (bu sınır backend'de uygulanır). Excel/PDF indirme aynı filtrelerle çalışır.
 */
export default function StudentListPage() {
  const user = useCurrentUser()
  const staff = isStaff(user)
  const theme = useTheme()
  // Telefonda tablo yerine kart listesi (tablo dar ekrana sığmaz)
  const compact = useMediaQuery(theme.breakpoints.down('sm'))
  const [filtersOpen, setFiltersOpen] = useState(false)
  const navigate = useNavigate()
  const notify = useNotify()
  const [params, setParams] = useSearchParams()
  const state = useMemo(() => readListState(params), [params])
  const [search, setSearch] = useMemoryState('students.search')
  const debouncedSearch = useDebouncedValue(search.trim())

  const faculties = useFaculties()
  const query = { ...state.filter, search: debouncedSearch || undefined, page: state.page, pageSize: state.pageSize }
  const students = useQuery({
    queryKey: queryKeys.students.list(query),
    queryFn: () => studentsApi.list(query),
    placeholderData: keepPreviousData,
  })

  const advisorId = state.filter.advisorId
  const advisor = useQuery({
    queryKey: queryKeys.advisors.detail(advisorId ?? ''),
    queryFn: () => advisorsApi.get(advisorId!),
    enabled: staff && !!advisorId,
  })

  const exportMutation = useMutation({
    mutationFn: (format: ExportFormat) => studentsApi.export({ ...state.filter, search: debouncedSearch || undefined }, format),
    onSuccess: (file) => saveFile(file.blob, file.fileName),
    onError: (error) => notify.error(errorMessage(error)),
  })

  const update = (changes: Partial<StudentListState['filter']>, page = 1) =>
    setParams(writeListState({ ...state, filter: { ...state.filter, ...changes }, page }), { replace: true })

  const selectedFaculty = faculties.data?.find((faculty) => faculty.id === state.filter.facultyId)
  const departments = selectedFaculty ? selectedFaculty.departments : (faculties.data ?? []).flatMap((faculty) => faculty.departments)
  const hasFilters = Object.values(state.filter).some((value) => value !== undefined && value !== '') || !!search
  const quickView = activeQuickView(state.filter)
  // Telefonda arama dışındaki filtreler "Filtreler" düğmesiyle açılır
  const phoneHidden = compact && !filtersOpen ? { display: 'none' } : undefined
  const activeFilterCount = Object.entries(state.filter).filter(([key, value]) => key !== 'sort' && value !== undefined && value !== '').length
  const data = students.data

  return (
    <>
      <PageHeader
        title={staff ? 'Öğrenciler' : 'Öğrencilerim'}
        subtitle={staff ? undefined : 'Şu an danışmanı olduğunuz öğrenciler. TC kimlik numaraları gizlilik gereği maskeli gösterilir.'}
        actions={
          <>
            <Button
              variant="outlined"
              startIcon={<FileDownloadOutlined />}
              loading={exportMutation.isPending && exportMutation.variables === 'xlsx'}
              disabled={exportMutation.isPending}
              onClick={() => exportMutation.mutate('xlsx')}
            >
              Excel
            </Button>
            <Button
              variant="outlined"
              startIcon={<FileDownloadOutlined />}
              loading={exportMutation.isPending && exportMutation.variables === 'pdf'}
              disabled={exportMutation.isPending}
              onClick={() => exportMutation.mutate('pdf')}
            >
              PDF
            </Button>
            {staff && (
              <Button variant="contained" startIcon={<AddIcon />} component={RouterLink} to="/ogrenciler/yeni">
                Yeni öğrenci
              </Button>
            )}
          </>
        }
      />

      <Card>
        {staff && (
          <Tabs
            value={quickView}
            onChange={(_, key) => {
              const view = quickViews.find((candidate) => candidate.key === key)
              if (view) update({ registrationStatus: undefined, hasAdvisor: undefined, ...view.filter })
            }}
            variant="scrollable"
            sx={{ borderBottom: 1, borderColor: 'divider', px: 1 }}
          >
            {quickViews.map((view) => (
              <Tab key={view.key} value={view.key} label={view.label} />
            ))}
          </Tabs>
        )}

        <Box sx={{ p: 2 }}>
          <Grid container spacing={1.5}>
            <Grid size={{ xs: 12, md: 4 }}>
              <TextField
                label="Ara"
                placeholder={staff ? 'Ad, soyad, öğrenci no, e-posta veya TC' : 'Ad, soyad, öğrenci no veya e-posta'}
                value={search}
                onChange={(event) => {
                  setSearch(event.target.value)
                  if (state.page !== 1) update({})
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
            {compact && (
              <Grid size={12}>
                <Button
                  size="small"
                  startIcon={<TuneOutlined />}
                  onClick={() => setFiltersOpen((open) => !open)}
                  aria-expanded={filtersOpen}
                >
                  {filtersOpen ? 'Filtreleri gizle' : `Filtreler${activeFilterCount ? ` (${activeFilterCount})` : ''}`}
                </Button>
              </Grid>
            )}
            <Grid size={{ xs: 12, sm: 6, md: 4 }} sx={phoneHidden}>
              <TextField
                select
                label="Fakülte"
                value={state.filter.facultyId ?? ''}
                onChange={(event) => update({ facultyId: event.target.value || undefined, departmentId: undefined })}
              >
                <MenuItem value="">Tümü</MenuItem>
                {(faculties.data ?? []).map((faculty) => (
                  <MenuItem key={faculty.id} value={faculty.id}>
                    {faculty.name}
                  </MenuItem>
                ))}
              </TextField>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }} sx={phoneHidden}>
              <TextField
                select
                label="Bölüm"
                value={departments.some((d) => d.id === state.filter.departmentId) ? state.filter.departmentId : ''}
                onChange={(event) => update({ departmentId: event.target.value || undefined })}
              >
                <MenuItem value="">Tümü</MenuItem>
                {departments.map((department) => (
                  <MenuItem key={department.id} value={department.id}>
                    {department.name} ({department.code})
                  </MenuItem>
                ))}
              </TextField>
            </Grid>
            <Grid size={{ xs: 6, md: staff ? 2 : 3 }} sx={phoneHidden}>
              <TextField
                select
                label="Sınıf"
                value={state.filter.classYear ?? ''}
                onChange={(event) => update({ classYear: event.target.value === '' ? undefined : Number(event.target.value) })}
              >
                <MenuItem value="">Tümü</MenuItem>
                {classYearOptions.map((option) => (
                  <MenuItem key={option.value} value={option.value}>
                    {option.label}
                  </MenuItem>
                ))}
              </TextField>
            </Grid>
            <Grid size={{ xs: 6, md: staff ? 2 : 3 }} sx={phoneHidden}>
              <TextField
                select
                label="Akademik durum"
                value={state.filter.academicStatus ?? ''}
                onChange={(event) => update({ academicStatus: (event.target.value || undefined) as StudentFilter['academicStatus'] })}
              >
                <MenuItem value="">Tümü</MenuItem>
                {AcademicStatusValues.map((value) => (
                  <MenuItem key={value} value={value}>
                    {academicStatusLabels[value]}
                  </MenuItem>
                ))}
              </TextField>
            </Grid>
            {staff && (
              <>
                <Grid size={{ xs: 6, md: 2 }} sx={phoneHidden}>
                  <TextField
                    select
                    label="Kayıt durumu"
                    value={state.filter.registrationStatus ?? ''}
                    onChange={(event) =>
                      update({ registrationStatus: (event.target.value || undefined) as StudentFilter['registrationStatus'] })
                    }
                  >
                    <MenuItem value="">Tümü</MenuItem>
                    {RegistrationStatusValues.map((value) => (
                      <MenuItem key={value} value={value}>
                        {registrationStatusLabels[value]}
                      </MenuItem>
                    ))}
                  </TextField>
                </Grid>
                <Grid size={{ xs: 6, md: 2 }} sx={phoneHidden}>
                  <TextField
                    select
                    label="Danışman"
                    value={state.filter.hasAdvisor === undefined ? '' : String(state.filter.hasAdvisor)}
                    onChange={(event) => update({ hasAdvisor: event.target.value === '' ? undefined : event.target.value === 'true' })}
                  >
                    <MenuItem value="">Tümü</MenuItem>
                    <MenuItem value="true">Danışmanı olanlar</MenuItem>
                    <MenuItem value="false">Danışmanı olmayanlar</MenuItem>
                  </TextField>
                </Grid>
              </>
            )}
            <Grid size={{ xs: 12, md: staff ? 4 : 6 }} sx={phoneHidden}>
              <TextField
                select
                label="Sıralama"
                value={state.filter.sort ?? 'name'}
                onChange={(event) => update({ sort: event.target.value === 'name' ? undefined : (event.target.value as StudentFilter['sort']) }, state.page)}
              >
                {sortOptions.map((option) => (
                  <MenuItem key={option.value} value={option.value}>
                    {option.label}
                  </MenuItem>
                ))}
              </TextField>
            </Grid>
          </Grid>

          {(advisorId || hasFilters) && (
            <Stack direction="row" spacing={1} useFlexGap sx={{ mt: 1.5, alignItems: 'center', flexWrap: 'wrap' }}>
              {advisorId && (
                <Chip
                  label={`Danışman: ${advisor.data?.fullName ?? '…'}`}
                  onDelete={() => update({ advisorId: undefined })}
                  color="primary"
                  variant="outlined"
                />
              )}
              {hasFilters && (
                <Button
                  size="small"
                  startIcon={<FilterAltOffOutlined />}
                  onClick={() => {
                    setSearch('')
                    setParams(new URLSearchParams(), { replace: true })
                  }}
                >
                  Filtreleri temizle
                </Button>
              )}
            </Stack>
          )}
        </Box>

        {students.isFetching && <LinearProgress sx={{ height: 2 }} />}
        {students.isError && <ErrorAlert error={students.error} onRetry={() => void students.refetch()} sx={{ m: 2 }} />}

        {data && data.items.length === 0 && (
          <EmptyState
            icon={<SchoolOutlined />}
            title="Öğrenci bulunamadı"
            description={
              hasFilters
                ? 'Seçilen filtrelere uyan öğrenci yok. Filtreleri değiştirmeyi deneyin.'
                : staff
                  ? 'Henüz öğrenci kaydı yok. Yeni öğrenci ekleyebilir veya okul sisteminden aktarım yapabilirsiniz.'
                  : 'Size henüz öğrenci atanmadı.'
            }
          />
        )}

        {data && data.items.length > 0 && (
          <>
            {compact ? (
              <Box component="ul" aria-label="Öğrenci listesi" sx={{ listStyle: 'none', m: 0, p: 0 }}>
                {data.items.map((student) => (
                  <Box component="li" key={student.id} sx={{ borderTop: 1, borderColor: 'divider' }}>
                    <ButtonBase
                      component={RouterLink}
                      to={`/ogrenciler/${student.id}`}
                      sx={{ display: 'block', width: '100%', textAlign: 'left', px: 2, py: 1.5, '&:hover': { bgcolor: 'action.hover' } }}
                    >
                      <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between', alignItems: 'flex-start' }}>
                        <Box sx={{ minWidth: 0 }}>
                          <Typography variant="body2" sx={{ fontWeight: 600, color: 'primary.main' }}>
                            {student.firstName} {student.lastName}
                          </Typography>
                          <Typography variant="caption" color="text.secondary" component="div">
                            {student.studentNumber} · {student.departmentCode} · {classYearLabel(student.classYear)}
                          </Typography>
                        </Box>
                        <AcademicStatusChip status={student.academicStatus} />
                      </Stack>
                      {staff && (
                        <Stack direction="row" spacing={1} useFlexGap sx={{ mt: 1, alignItems: 'center', flexWrap: 'wrap' }}>
                          <RegistrationStatusChip status={student.registrationStatus} />
                          <Typography variant="caption" color={student.currentAdvisor ? 'text.secondary' : 'warning.main'}>
                            {student.currentAdvisor ? student.currentAdvisor.fullName : 'Danışman atanmadı'}
                          </Typography>
                        </Stack>
                      )}
                    </ButtonBase>
                  </Box>
                ))}
              </Box>
            ) : (
              <TableContainer>
                <Table size="small" aria-label="Öğrenci listesi">
                  <TableHead>
                    <TableRow>
                      <TableCell>Öğrenci no</TableCell>
                      <TableCell>Ad soyad</TableCell>
                      <TableCell>Bölüm</TableCell>
                      <TableCell>Sınıf</TableCell>
                      <TableCell>Akademik durum</TableCell>
                      {staff && <TableCell>Kayıt durumu</TableCell>}
                      {staff && <TableCell>Danışman</TableCell>}
                      {staff && <TableCell>Kayıt tarihi</TableCell>}
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.items.map((student) => (
                      <TableRow key={student.id} hover sx={{ cursor: 'pointer' }} onClick={() => navigate(`/ogrenciler/${student.id}`)}>
                        <TableCell sx={{ fontVariantNumeric: 'tabular-nums' }}>{student.studentNumber}</TableCell>
                        <TableCell sx={{ minWidth: 190 }}>
                          <Link component={RouterLink} to={`/ogrenciler/${student.id}`} onClick={(event) => event.stopPropagation()} underline="hover" sx={{ fontWeight: 500 }}>
                            {student.firstName} {student.lastName}
                          </Link>
                          <Typography variant="caption" color="text.secondary" component="div">
                            {student.email}
                          </Typography>
                        </TableCell>
                        <TableCell sx={{ minWidth: 220 }}>
                          {student.departmentName}
                          <Typography variant="caption" color="text.secondary" component="div">
                            {student.departmentCode}
                          </Typography>
                        </TableCell>
                        <TableCell sx={{ whiteSpace: 'nowrap' }}>{classYearLabel(student.classYear)}</TableCell>
                        <TableCell>
                          <AcademicStatusChip status={student.academicStatus} />
                        </TableCell>
                        {staff && (
                          <TableCell>
                            <RegistrationStatusChip status={student.registrationStatus} />
                          </TableCell>
                        )}
                        {staff && (
                          <TableCell sx={{ minWidth: 180 }}>
                            {student.currentAdvisor ? (
                              student.currentAdvisor.fullName
                            ) : (
                              <Typography variant="body2" color={student.registrationStatus === 'Approved' ? 'warning.main' : 'text.secondary'}>
                                Atanmadı
                              </Typography>
                            )}
                          </TableCell>
                        )}
                        {staff && <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(student.submittedAt)}</TableCell>}
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>
            )}
            <TablePagination
              component="div"
              count={data.totalCount}
              page={data.page - 1}
              rowsPerPage={data.pageSize}
              rowsPerPageOptions={PAGE_SIZES}
              onPageChange={(_, page) => setParams(writeListState({ ...state, page: page + 1 }), { replace: true })}
              onRowsPerPageChange={(event) => setParams(writeListState({ ...state, page: 1, pageSize: Number(event.target.value) }), { replace: true })}
            />
          </>
        )}
      </Card>
    </>
  )
}
