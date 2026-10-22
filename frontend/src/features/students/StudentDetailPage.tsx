import CompareArrows from '@mui/icons-material/CompareArrowsOutlined'
import DeleteOutlineOutlined from '@mui/icons-material/DeleteOutlineOutlined'
import EditOutlined from '@mui/icons-material/EditOutlined'
import HistoryOutlined from '@mui/icons-material/HistoryOutlined'
import PersonAddAlt from '@mui/icons-material/PersonAddAltOutlined'
import { Alert, AlertTitle, Box, Button, Card, Grid, Link, Stack, Tab, Tabs, Typography } from '@mui/material'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink, useNavigate, useParams, useSearchParams } from 'react-router'
import { studentsApi, trashApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import type { StudentDetailDto } from '../../api/types.gen'
import { useCurrentUser } from '../../auth/AuthContext'
import { hasAnyRole, isStaff } from '../../auth/roles'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { SectionCard } from '../../components/SectionCard'
import { ForbiddenPage, NotFoundPage } from '../../components/StatePages'
import { AcademicStatusChip, RegistrationStatusChip } from '../../components/StatusChips'
import { Roles } from '../../lib/labels'
import { NotesPanel } from '../notes/NotesPanel'
import { MoveToTrashDialog } from '../trash/MoveToTrashDialog'
import { AdvisorHistoryPanel } from './AdvisorHistoryPanel'
import { AcademicStatusDialog, ApproveDialog, AssignAdvisorDialog, RegistryMatchDialog, RejectDialog } from './StudentActionDialogs'
import { ContactInfoCard, GuardiansCard, PersonalInfoCard, RegistrationInfoCard, SchoolInfoCard } from './StudentInfo'

type DialogName = 'approve' | 'reject' | 'status' | 'advisor' | 'registry' | 'trash'

/**
 * Öğrenci detayı. Danışman yalnızca kendi öğrencisini açabilir (başkasınınkine backend 403 döner) ve TC'yi maskeli görür.
 * Öğrenci İşleri kaydı onaylar/reddeder, akademik durumu değiştirir, danışman atar/aktarır. Admin kaydı çöp kutusuna taşıyabilir.
 */
export default function StudentDetailPage() {
  const { studentId = '' } = useParams()
  const user = useCurrentUser()
  const staff = isStaff(user)
  const advisor = hasAnyRole(user, [Roles.Advisor])
  const admin = hasAnyRole(user, [Roles.Admin])
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [params, setParams] = useSearchParams()
  const [dialog, setDialog] = useState<DialogName | null>(null)

  const student = useQuery({ queryKey: queryKeys.students.detail(studentId), queryFn: () => studentsApi.get(studentId), retry: false })

  if (student.isPending) return <PageLoader />
  if (student.isError) {
    const error = student.error
    if (isApiError(error) && error.status === 403) return <ForbiddenPage description="Bu öğrenci size atanmış değil; bilgilerini göremezsiniz." />
    if (isApiError(error) && error.status === 404) return <NotFoundPage />
    return <ErrorAlert error={error} onRetry={() => void student.refetch()} />
  }

  const data = student.data
  const tabs = [
    { key: 'bilgiler', label: 'Bilgiler', visible: true },
    { key: 'notlar', label: 'Notlar', visible: advisor && data.currentAdvisor !== null },
    { key: 'gecmis', label: 'Danışman geçmişi', visible: staff },
  ].filter((tab) => tab.visible)
  const requested = params.get('sekme')
  const tab = tabs.some((t) => t.key === requested) ? requested! : 'bilgiler'

  const pending = data.registration.status === 'PendingApproval'
  const approved = data.registration.status === 'Approved'
  const assignable = approved && (data.academicStatus === 'Active' || data.academicStatus === 'Frozen')

  return (
    <>
      <PageHeader
        title={`${data.personal.firstName} ${data.personal.lastName}`}
        subtitle={`${data.school.studentNumber} · ${data.school.department.name} · ${data.email}`}
        back={{ to: '/ogrenciler', label: staff ? 'Öğrenciler' : 'Öğrencilerim' }}
        chips={
          <>
            <RegistrationStatusChip status={data.registration.status} />
            <AcademicStatusChip status={data.academicStatus} />
          </>
        }
        actions={
          staff && (
            <>
              {pending && (
                <>
                  <Button variant="outlined" startIcon={<CompareArrows />} onClick={() => setDialog('registry')}>
                    Okul kaydıyla karşılaştır
                  </Button>
                  <Button variant="outlined" color="error" onClick={() => setDialog('reject')}>
                    Reddet
                  </Button>
                  <Button variant="contained" color="success" onClick={() => setDialog('approve')}>
                    Onayla
                  </Button>
                </>
              )}
              {assignable && (
                <Button variant={data.currentAdvisor ? 'outlined' : 'contained'} startIcon={<PersonAddAlt />} onClick={() => setDialog('advisor')}>
                  {data.currentAdvisor ? 'Danışmanı değiştir' : 'Danışman ata'}
                </Button>
              )}
              {approved && (
                <Button variant="outlined" onClick={() => setDialog('status')}>
                  Akademik durum
                </Button>
              )}
              <Button variant="outlined" startIcon={<EditOutlined />} component={RouterLink} to={`/ogrenciler/${data.id}/duzenle`}>
                Düzenle
              </Button>
              {admin && (
                <Button variant="outlined" color="error" startIcon={<DeleteOutlineOutlined />} onClick={() => setDialog('trash')}>
                  Sil
                </Button>
              )}
            </>
          )
        }
      />

      <StatusBanners student={data} staff={staff} />

      {tabs.length > 1 && (
        <Tabs
          value={tab}
          onChange={(_, key: string) => setParams(key === 'bilgiler' ? {} : { sekme: key }, { replace: true })}
          sx={{ mb: 2, borderBottom: 1, borderColor: 'divider' }}
        >
          {tabs.map((t) => (
            <Tab key={t.key} value={t.key} label={t.label} />
          ))}
        </Tabs>
      )}

      {tab === 'bilgiler' && (
        <Grid container spacing={2}>
          <Grid size={{ xs: 12, lg: 8 }}>
            <Stack spacing={2}>
              <PersonalInfoCard personal={data.personal} />
              <SchoolInfoCard student={data} />
              <ContactInfoCard email={data.email} contact={data.contact} />
              <GuardiansCard contact={data.contact} />
            </Stack>
          </Grid>
          <Grid size={{ xs: 12, lg: 4 }}>
            <Stack spacing={2}>
              <SectionCard title="Danışman">
                {data.currentAdvisor ? (
                  <>
                    <Typography variant="body2" sx={{ fontWeight: 500 }}>
                      {data.currentAdvisor.fullName}
                    </Typography>
                    <Link href={`mailto:${data.currentAdvisor.email}`} variant="body2">
                      {data.currentAdvisor.email}
                    </Link>
                  </>
                ) : (
                  <Typography variant="body2" color="text.secondary">
                    Henüz danışman atanmadı.
                  </Typography>
                )}
              </SectionCard>
              {staff && <RegistrationInfoCard student={data} />}
              {hasAnyRole(user, [Roles.Admin]) && (
                <Card sx={{ p: 2 }}>
                  <Button component={RouterLink} to={`/loglar?subjectStudentId=${data.id}`} startIcon={<HistoryOutlined />} size="small">
                    Bu öğrencinin log kayıtları
                  </Button>
                  <Typography variant="caption" color="text.secondary" component="div" sx={{ mt: 0.5 }}>
                    KVKK: verilerine kimin eriştiğini ve neyin değiştiğini gösterir.
                  </Typography>
                </Card>
              )}
            </Stack>
          </Grid>
        </Grid>
      )}
      {tab === 'notlar' && <NotesPanel studentId={data.id} />}
      {tab === 'gecmis' && <AdvisorHistoryPanel studentId={data.id} />}

      {dialog === 'approve' && <ApproveDialog student={data} open onClose={() => setDialog(null)} />}
      {dialog === 'reject' && <RejectDialog student={data} open onClose={() => setDialog(null)} />}
      {dialog === 'status' && <AcademicStatusDialog student={data} open onClose={() => setDialog(null)} />}
      {dialog === 'advisor' && <AssignAdvisorDialog student={data} open onClose={() => setDialog(null)} />}
      {dialog === 'registry' && <RegistryMatchDialog student={data} open onClose={() => setDialog(null)} />}
      {dialog === 'trash' && (
        <MoveToTrashDialog
          name={`${data.personal.firstName} ${data.personal.lastName}`}
          description={
            <>
              Kayıt hiçbir ekranda görünmez, öğrencinin hesabı kapanır ve açık oturumları sonlanır.
              {data.currentAdvisor && ` ${data.currentAdvisor.fullName} ile danışmanlık ilişkisi sona erer.`} Kayıt kalıcı olarak silinmez; Çöp
              kutusu sayfasından geri alınabilir (danışman yeniden atanır).
            </>
          }
          onSubmit={(reason) => trashApi.moveStudent(data.id, { reason, version: data.version })}
          onReload={() => {
            void queryClient.invalidateQueries({ queryKey: queryKeys.students.detail(data.id) })
            setDialog(null)
          }}
          onClose={() => setDialog(null)}
          onDeleted={() => {
            queryClient.removeQueries({ queryKey: queryKeys.students.detail(data.id) })
            void navigate('/ogrenciler')
          }}
        />
      )}
    </>
  )
}

function StatusBanners({ student, staff }: { student: StudentDetailDto; staff: boolean }) {
  const { registration, contact } = student
  return (
    <Box sx={{ display: 'grid', gap: 1.5, mb: 2, '&:empty': { display: 'none' } }}>
      {staff && registration.status === 'PendingApproval' && (
        <Alert severity="warning">
          <AlertTitle>Onay bekliyor</AlertTitle>
          Öğrenci bu kaydı kendisi oluşturdu. Bilgileri okul kaydıyla karşılaştırıp onaylayın veya gerekçesiyle reddedin.
        </Alert>
      )}
      {staff && registration.status === 'Rejected' && (
        <Alert severity="error">
          <AlertTitle>Kayıt reddedildi</AlertTitle>
          {registration.rejectionReason} — Öğrencinin bilgilerini düzeltip yeniden göndermesi bekleniyor.
        </Alert>
      )}
      {!contact.isComplete && (
        <Alert severity="info">İletişim bilgileri eksik (cep telefonu veya veli bilgisi yok). Öğrenci ilk girişinde tamamlaması için uyarılır.</Alert>
      )}
    </Box>
  )
}
