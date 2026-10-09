import EditOutlined from '@mui/icons-material/EditOutlined'
import { Alert, AlertTitle, Box, Button, Grid, Link, Stack, Typography } from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { meApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import type { StudentDetailDto } from '../../api/types.gen'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { DetailList } from '../../components/DetailList'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { SectionCard } from '../../components/SectionCard'
import { AcademicStatusChip, RegistrationStatusChip } from '../../components/StatusChips'
import { formatPhone } from '../../lib/format'
import { ContactInfoCard, GuardiansCard, PersonalInfoCard, SchoolInfoCard } from '../students/StudentInfo'
import { ContactEditForm, RegistrationEditForm } from './MyStudentEditForms'

type Editing = 'registration' | 'contact' | null

/**
 * Öğrencinin kendi bilgileri. İletişim, adres ve veli bilgilerini her zaman; kimlik ve okul bilgilerini yalnızca
 * kayıt onaylanana kadar değiştirebilir (onaydan sonra Öğrenci İşleri değiştirir; backend de bunu zorunlu kılar).
 */
export default function MyStudentPage() {
  const [editing, setEditing] = useState<Editing>(null)
  const student = useQuery({ queryKey: queryKeys.me.student, queryFn: meApi.student })

  if (student.isPending) return <PageLoader />
  if (student.isError) return <ErrorAlert error={student.error} onRetry={() => void student.refetch()} />

  const data = student.data
  const locked = data.registration.status === 'Approved'

  const editButton = (target: Exclude<Editing, null>, label = 'Düzenle') =>
    editing === null ? (
      <Button size="small" startIcon={<EditOutlined />} onClick={() => setEditing(target)}>
        {label}
      </Button>
    ) : undefined

  return (
    <>
      <PageHeader
        title="Bilgilerim"
        subtitle={`${data.personal.firstName} ${data.personal.lastName} · ${data.school.studentNumber}`}
        chips={
          <>
            <RegistrationStatusChip status={data.registration.status} />
            <AcademicStatusChip status={data.academicStatus} />
          </>
        }
      />

      <Banners student={data} onCompleteContact={editing === null ? () => setEditing('contact') : undefined} />

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Stack spacing={2}>
            {editing === 'registration' ? (
              <RegistrationEditForm student={data} onDone={() => setEditing(null)} />
            ) : (
              <>
                <PersonalInfoCard personal={data.personal} action={locked ? undefined : editButton('registration')} />
                <SchoolInfoCard student={data} action={locked ? undefined : editButton('registration')} />
                {locked && (
                  <Typography variant="caption" color="text.secondary">
                    Kaydınız onaylandığı için kimlik ve okul bilgilerinizi yalnızca Öğrenci İşleri değiştirebilir. Bir hata varsa Öğrenci İşleri'ne
                    başvurun.
                  </Typography>
                )}
              </>
            )}
            {editing === 'contact' ? (
              <ContactEditForm student={data} onDone={() => setEditing(null)} />
            ) : (
              <>
                <ContactInfoCard email={data.email} contact={data.contact} action={editButton('contact')} />
                <GuardiansCard contact={data.contact} action={editButton('contact')} />
              </>
            )}
          </Stack>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <MyAdvisorCard enabled={data.currentAdvisor !== null} />
        </Grid>
      </Grid>
    </>
  )
}

function Banners({ student, onCompleteContact }: { student: StudentDetailDto; onCompleteContact?: () => void }) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const resubmit = useMutation({
    mutationFn: () => meApi.resubmit({ version: student.version }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKeys.me.student, updated)
      notify.success('Kaydınız yeniden onaya gönderildi.')
      setConfirming(false)
    },
  })
  const { registration } = student

  return (
    <Box sx={{ display: 'grid', gap: 1.5, mb: 2 }}>
      {!student.contact.isComplete && (
        <Alert
          severity="warning"
          action={
            onCompleteContact && (
              <Button color="inherit" size="small" onClick={onCompleteContact}>
                Şimdi tamamla
              </Button>
            )
          }
        >
          <AlertTitle>İletişim ve veli bilgilerinizi tamamlayın</AlertTitle>
          Danışmanınızın size ve gerektiğinde velinize ulaşabilmesi için cep telefonunuzu ve en az bir veli / yakın bilgisini girin.
        </Alert>
      )}
      {registration.status === 'PendingApproval' && (
        <Alert severity="info">
          <AlertTitle>Kaydınız onay bekliyor</AlertTitle>
          Öğrenci İşleri kaydınızı inceliyor. Bu sürede tüm bilgilerinizi düzeltebilirsiniz. Onaydan sonra size bir danışman atanacak.
        </Alert>
      )}
      {registration.status === 'Rejected' && (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => setConfirming(true)}>
              Yeniden gönder
            </Button>
          }
        >
          <AlertTitle>Kaydınız reddedildi</AlertTitle>
          <strong>Gerekçe:</strong> {registration.rejectionReason}
          <Typography variant="body2" sx={{ mt: 0.5 }}>
            Bilgilerinizi düzelttikten sonra kaydınızı yeniden onaya gönderin.
          </Typography>
        </Alert>
      )}
      <ConfirmDialog
        open={confirming}
        title="Kaydı yeniden gönder"
        confirmLabel="Gönder"
        loading={resubmit.isPending}
        error={resubmit.error}
        onConfirm={() => resubmit.mutate()}
        onClose={() => {
          setConfirming(false)
          resubmit.reset()
        }}
      >
        Ret gerekçesindeki eksikleri düzelttiyseniz kaydınızı Öğrenci İşleri'nin onayına yeniden gönderin.
      </ConfirmDialog>
    </Box>
  )
}

function MyAdvisorCard({ enabled }: { enabled: boolean }) {
  const advisor = useQuery({ queryKey: queryKeys.me.studentAdvisor, queryFn: meApi.studentAdvisor, enabled, retry: false })
  const noAdvisor = !enabled || (isApiError(advisor.error) && advisor.error.code === 'student.no_advisor')

  return (
    <SectionCard title="Danışmanım">
      {noAdvisor ? (
        <Typography variant="body2" color="text.secondary">
          Henüz danışman atanmadı. Kaydınız onaylandıktan sonra Öğrenci İşleri size bir danışman atayacak.
        </Typography>
      ) : advisor.isPending ? (
        <PageLoader />
      ) : advisor.isError ? (
        <ErrorAlert error={advisor.error} onRetry={() => void advisor.refetch()} />
      ) : (
        <Stack spacing={2}>
          <Box>
            <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>
              {advisor.data.fullName}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {advisor.data.department.name} · {advisor.data.department.facultyName}
            </Typography>
          </Box>
          <DetailList
            items={[
              { label: 'E-posta', value: <Link href={`mailto:${advisor.data.email}`}>{advisor.data.email}</Link>, wide: true },
              {
                label: 'Ofis telefonu',
                value: advisor.data.officePhone ? <Link href={`tel:${advisor.data.officePhone}`}>{formatPhone(advisor.data.officePhone)}</Link> : null,
                wide: true,
              },
              { label: 'Ofis', value: advisor.data.officeLocation, wide: true },
              { label: 'Görüşme saatleri', value: advisor.data.officeHours, wide: true },
            ]}
          />
        </Stack>
      )}
    </SectionCard>
  )
}
