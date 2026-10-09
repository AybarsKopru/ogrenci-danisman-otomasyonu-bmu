import { zodResolver } from '@hookform/resolvers/zod'
import { Alert } from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate, useParams } from 'react-router'
import { z } from 'zod'
import { studentsApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import type { StudentDetailDto } from '../../api/types.gen'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { NotFoundPage } from '../../components/StatePages'
import { useUnsavedChangesGuard } from '../../components/useUnsavedChangesGuard'
import { applyServerErrors } from '../../lib/serverErrors'
import { StudentForm } from './form/StudentForm'
import {
  contactSchema,
  contactValuesFrom,
  personalSchema,
  personalValuesFrom,
  schoolSchema,
  schoolValuesFrom,
  toContactInput,
  toPersonalInput,
  toSchoolInput,
} from './form/schema'

const schema = z.object({ personal: personalSchema, school: schoolSchema, contact: contactSchema })
type Values = z.infer<typeof schema>

const valuesFrom = (student: StudentDetailDto): Values => ({
  personal: personalValuesFrom(student.personal),
  school: schoolValuesFrom(student.school),
  contact: contactValuesFrom(student.contact),
})

/** Öğrenci İşleri'nin tüm öğrenci bilgilerini düzeltmesi. */
export default function StudentEditPage() {
  const { studentId = '' } = useParams()
  const student = useQuery({ queryKey: queryKeys.students.detail(studentId), queryFn: () => studentsApi.get(studentId), retry: false })

  if (student.isPending) return <PageLoader />
  if (student.isError) {
    if (isApiError(student.error) && student.error.status === 404) return <NotFoundPage />
    return <ErrorAlert error={student.error} onRetry={() => void student.refetch()} />
  }
  return <EditForm initial={student.data} reload={async () => (await student.refetch()).data} />
}

/**
 * Form, kayıt ilk okunduğundaki değerlerle açılır; arka plandaki yenilemeler formu ezmez. Kaydederken son okunan
 * "version" gönderilir: bu arada başkası kaydı değiştirdiyse 409 döner ve kullanıcıya güncel hali yükleme seçeneği sunulur.
 */
function EditForm({ initial, reload }: { initial: StudentDetailDto; reload: () => Promise<StudentDetailDto | undefined> }) {
  const navigate = useNavigate()
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const [version, setVersion] = useState(initial.version)
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: valuesFrom(initial) })

  const mutation = useMutation({
    mutationFn: (values: Values) =>
      studentsApi.update(initial.id, {
        personal: toPersonalInput(values.personal),
        school: toSchoolInput(values.school),
        contact: toContactInput(values.contact),
        version,
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKeys.students.detail(updated.id), updated)
      void queryClient.invalidateQueries({ queryKey: queryKeys.students.all })
      notify.success('Öğrenci bilgileri kaydedildi.')
      guard.allowNavigation()
      navigate(`/ogrenciler/${updated.id}`, { replace: true })
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })

  const guard = useUnsavedChangesGuard(form.formState.isDirty && !mutation.isSuccess)

  const loadLatest = async () => {
    const latest = await reload()
    if (latest) {
      form.reset(valuesFrom(latest))
      setVersion(latest.version)
      mutation.reset()
    }
  }

  return (
    <>
      <PageHeader
        title={`${initial.personal.firstName} ${initial.personal.lastName} — düzenle`}
        back={{ to: `/ogrenciler/${initial.id}`, label: 'Öğrenci detayı' }}
      />
      <StudentForm
        form={form}
        mode="edit"
        email={initial.email}
        currentDepartment={initial.school.department}
        error={mutation.error}
        unmapped={unmapped}
        saving={mutation.isPending}
        onSubmit={form.handleSubmit((values) => {
          setUnmapped([])
          mutation.mutate(values)
        })}
        onCancel={() => navigate(`/ogrenciler/${initial.id}`)}
        onReload={() => void loadLatest()}
        notice={
          initial.registration.status === 'PendingApproval' ? (
            <Alert severity="info">Kayıt henüz onaylanmadı; öğrenci de bu sırada bilgilerini değiştirebilir.</Alert>
          ) : undefined
        }
      />
      {guard.dialog}
    </>
  )
}
