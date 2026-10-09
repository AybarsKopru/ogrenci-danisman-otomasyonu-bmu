import CheckCircleOutline from '@mui/icons-material/CheckCircleOutlineOutlined'
import ContactPhoneOutlined from '@mui/icons-material/ContactPhoneOutlined'
import GroupsOutlined from '@mui/icons-material/GroupsOutlined'
import ManageAccountsOutlined from '@mui/icons-material/ManageAccountsOutlined'
import PendingActionsOutlined from '@mui/icons-material/PendingActionsOutlined'
import PersonOffOutlined from '@mui/icons-material/PersonOffOutlined'
import SupervisorAccountOutlined from '@mui/icons-material/SupervisorAccountOutlined'
import RefreshIcon from '@mui/icons-material/Refresh'
import WarningAmber from '@mui/icons-material/WarningAmberOutlined'
import {
  Box,
  Button,
  Grid,
  Link,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { Link as RouterLink } from 'react-router'
import { adminApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { AcademicStatusValues, type DashboardDto } from '../../api/types.gen'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { SectionCard } from '../../components/SectionCard'
import { MeterRow, StatTile } from '../../components/stats'
import { ImportStatusChip, SoftChip } from '../../components/StatusChips'
import { formatDateTime, formatNumber } from '../../lib/format'
import { academicStatusLabels, roleLabels, Roles } from '../../lib/labels'

const attention = (count: number, text: string) =>
  count > 0
    ? { icon: <WarningAmber />, text, color: 'warning.main' as const }
    : { icon: <CheckCircleOutline />, text: 'Bekleyen iş yok', color: 'success.main' as const }

/** Admin paneli: sistemin özet durumu ve yapılacak işler. */
export default function DashboardPage() {
  const dashboard = useQuery({ queryKey: queryKeys.admin.dashboard, queryFn: adminApi.dashboard })

  return (
    <>
      <PageHeader
        title="Panel"
        subtitle={dashboard.data ? `Son güncelleme: ${formatDateTime(dashboard.data.generatedAt)}` : undefined}
        actions={
          <Button startIcon={<RefreshIcon />} onClick={() => void dashboard.refetch()} loading={dashboard.isFetching}>
            Yenile
          </Button>
        }
      />
      {dashboard.isPending && <PageLoader />}
      {dashboard.isError && <ErrorAlert error={dashboard.error} onRetry={() => void dashboard.refetch()} />}
      {dashboard.data && <DashboardContent data={dashboard.data} />}
    </>
  )
}

function DashboardContent({ data }: { data: DashboardDto }) {
  const { students, advisors, users, security } = data
  const securityIssues = security.failedLoginsLast24Hours + security.lockoutsLast24Hours + security.sessionTheftSuspectedLast7Days

  return (
    <Stack spacing={2}>
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile label="Öğrenci" icon={<GroupsOutlined />} value={students.total} caption={`Son 7 günde ${formatNumber(students.registeredLast7Days)} yeni kayıt`} to="/ogrenciler" />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile
            label="Onay bekleyen kayıt"
            icon={<PendingActionsOutlined />}
            value={students.pendingApproval}
            status={attention(students.pendingApproval, 'İncelenmeli')}
            to="/ogrenciler?registrationStatus=PendingApproval"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile
            label="Danışmanı olmayan"
            icon={<PersonOffOutlined />}
            value={students.withoutAdvisor}
            status={attention(students.withoutAdvisor, 'Danışman atanmalı')}
            to="/ogrenciler?registrationStatus=Approved&hasAdvisor=false"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile label="İletişim bilgisi eksik" icon={<ContactPhoneOutlined />} value={students.incompleteContact} caption="Telefon veya veli bilgisi yok" />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile
            label="Danışman"
            icon={<SupervisorAccountOutlined />}
            value={advisors.total}
            caption={`Danışman başına ort. ${formatNumber(advisors.averageLoad, 1)} öğrenci; öğrencisi olmayan ${advisors.withoutStudents}`}
            to="/danismanlar"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, md: 4, xl: 2 }}>
          <StatTile
            label="Kullanıcı"
            icon={<ManageAccountsOutlined />}
            value={users.total}
            caption={`Aktif ${formatNumber(users.active)} · davet bekleyen ${formatNumber(users.pendingInvitation)}`}
            to="/kullanicilar"
          />
        </Grid>
      </Grid>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <SectionCard title="Akademik duruma göre öğrenciler">
            <Stack spacing={1.5}>
              {AcademicStatusValues.map((status) => {
                const count = students.byAcademicStatus[status] ?? 0
                return (
                  <MeterRow
                    key={status}
                    label={
                      <Link component={RouterLink} to={`/ogrenciler?academicStatus=${status}`} underline="hover" color="inherit">
                        {academicStatusLabels[status]}
                      </Link>
                    }
                    value={count}
                    max={students.total}
                    detail={students.total > 0 ? `%${formatNumber((count / students.total) * 100)}` : undefined}
                  />
                )
              })}
              <Typography variant="caption" color="text.secondary">
                Kayıt durumu: {formatNumber(students.approved)} onaylı, {formatNumber(students.pendingApproval)} bekleyen,{' '}
                {formatNumber(students.rejected)} reddedilmiş.
              </Typography>
            </Stack>
          </SectionCard>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <SectionCard title="En yoğun danışmanlar" subtitle={`En yüksek yük ${advisors.maxLoad} öğrenci`}>
            {advisors.highestLoads.length === 0 ? (
              <Typography variant="body2" color="text.secondary">
                Henüz atama yok.
              </Typography>
            ) : (
              <Stack spacing={1.5}>
                {advisors.highestLoads.map((load) => (
                  <MeterRow
                    key={load.advisorId}
                    label={
                      <Link component={RouterLink} to={`/ogrenciler?advisorId=${load.advisorId}`} underline="hover" color="inherit">
                        {load.fullName}
                      </Link>
                    }
                    value={load.activeStudents}
                    max={advisors.maxLoad}
                    caption={load.departmentName}
                  />
                ))}
              </Stack>
            )}
          </SectionCard>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Stack spacing={2}>
            <SectionCard title="Güvenlik" subtitle="Ayrıntılar log kayıtlarında">
              <Stack spacing={1}>
                <SecurityRow label="Başarısız giriş (son 24 saat)" value={security.failedLoginsLast24Hours} action="LoginFailed" />
                <SecurityRow label="Kilitlenen hesap (son 24 saat)" value={security.lockoutsLast24Hours} action="LockedOut" />
                <SecurityRow label="Oturum çalınma şüphesi (son 7 gün)" value={security.sessionTheftSuspectedLast7Days} action="SessionTheftSuspected" />
                <SecurityRow label="Şu an kilitli hesap" value={users.lockedOut} />
                {securityIssues === 0 && users.lockedOut === 0 && (
                  <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center', color: 'success.main' }}>
                    <CheckCircleOutline fontSize="small" />
                    <Typography variant="body2" color="text.primary">
                      Dikkat gerektiren güvenlik olayı yok.
                    </Typography>
                  </Stack>
                )}
              </Stack>
            </SectionCard>
            <SectionCard title="Kullanıcılar (role göre)">
              <Stack spacing={1.5}>
                {Object.values(Roles).map((role) => (
                  <MeterRow key={role} label={roleLabels[role]} value={users.byRole[role] ?? 0} max={users.total} />
                ))}
              </Stack>
            </SectionCard>
          </Stack>
        </Grid>
      </Grid>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, lg: 7 }}>
          <SectionCard title="Son atama ve aktarmalar">
            {data.recentAssignments.length === 0 ? (
              <Typography variant="body2" color="text.secondary">
                Henüz atama yapılmadı.
              </Typography>
            ) : (
              <TableContainer sx={{ mx: -2.5, width: 'auto' }}>
                <Table size="small" aria-label="Son atama ve aktarmalar">
                  <TableHead>
                    <TableRow>
                      <TableCell>Tarih</TableCell>
                      <TableCell>Öğrenci</TableCell>
                      <TableCell>İşlem</TableCell>
                      <TableCell>Danışman</TableCell>
                      <TableCell>Yapan</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.recentAssignments.map((item) => (
                      <TableRow key={`${item.studentId}-${item.at}`}>
                        <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(item.at)}</TableCell>
                        <TableCell>
                          <Link component={RouterLink} to={`/ogrenciler/${item.studentId}`} underline="hover">
                            {item.studentName}
                          </Link>
                          <Typography variant="caption" color="text.secondary" component="div">
                            {item.studentNumber}
                          </Typography>
                        </TableCell>
                        <TableCell>
                          <SoftChip label={item.isTransfer ? 'Aktarma' : 'İlk atama'} tone={item.isTransfer ? 'primary' : 'neutral'} />
                        </TableCell>
                        <TableCell>
                          {item.isTransfer && item.fromAdvisor ? `${item.fromAdvisor} → ` : ''}
                          {item.toAdvisor}
                          {item.reason && (
                            <Typography variant="caption" color="text.secondary" component="div" sx={{ overflowWrap: 'anywhere' }}>
                              {item.reason}
                            </Typography>
                          )}
                        </TableCell>
                        <TableCell>{item.assignedBy}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>
            )}
          </SectionCard>
        </Grid>
        <Grid size={{ xs: 12, lg: 5 }}>
          <Stack spacing={2}>
            <SectionCard title="Son okul aktarımı">
              {data.lastImport ? (
                <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
                  <ImportStatusChip status={data.lastImport.status} />
                  <Typography variant="body2">
                    {formatDateTime(data.lastImport.requestedAt)} · {formatNumber(data.lastImport.totalRows)} satır
                  </Typography>
                  <Button size="small" component={RouterLink} to={`/aktarimlar/${data.lastImport.id}`} sx={{ ml: 'auto' }}>
                    Aç
                  </Button>
                </Stack>
              ) : (
                <Typography variant="body2" color="text.secondary">
                  Henüz aktarım yapılmadı.
                </Typography>
              )}
            </SectionCard>
            <SectionCard title="Bölümler">
              <TableContainer sx={{ mx: -2.5, width: 'auto', maxHeight: 360 }}>
                <Table size="small" stickyHeader aria-label="Bölümlere göre öğrenci ve danışman sayıları">
                  <TableHead>
                    <TableRow>
                      <TableCell>Bölüm</TableCell>
                      <TableCell align="right">Öğrenci</TableCell>
                      <TableCell align="right">Danışman</TableCell>
                      <TableCell align="right">Öğr./dan.</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.departments.map((department) => (
                      <TableRow key={department.departmentId}>
                        <TableCell>
                          {department.departmentName}
                          <Typography variant="caption" color="text.secondary" component="div">
                            {department.facultyName}
                          </Typography>
                        </TableCell>
                        <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                          {formatNumber(department.activeStudents)}
                        </TableCell>
                        <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                          {formatNumber(department.advisors)}
                        </TableCell>
                        <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                          {department.advisors > 0 ? formatNumber(department.activeStudents / department.advisors, 1) : '—'}
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>
            </SectionCard>
          </Stack>
        </Grid>
      </Grid>
    </Stack>
  )
}

function SecurityRow({ label, value, action }: { label: string; value: number; action?: string }) {
  return (
    <Stack direction="row" spacing={1} sx={{ alignItems: 'center', justifyContent: 'space-between' }}>
      <Stack direction="row" spacing={0.75} sx={{ alignItems: 'center', minWidth: 0 }}>
        {value > 0 && <WarningAmber fontSize="small" sx={{ color: 'warning.main' }} titleAccess="Dikkat" />}
        <Typography variant="body2">
          {action ? (
            <Link component={RouterLink} to={`/loglar?category=Security&action=${action}`} underline="hover" color="inherit">
              {label}
            </Link>
          ) : (
            label
          )}
        </Typography>
      </Stack>
      <Box component="span" sx={{ fontWeight: 600, fontVariantNumeric: 'tabular-nums' }}>
        {formatNumber(value)}
      </Box>
    </Stack>
  )
}
