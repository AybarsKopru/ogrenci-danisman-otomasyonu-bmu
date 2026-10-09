import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { z } from 'zod'
import { studentsApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { useUnsavedChangesGuard } from '../../components/useUnsavedChangesGuard'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules } from '../../lib/validation'
import { StudentForm } from './form/StudentForm'
import {
  contactSchema,
  emptyContact,
  emptyPersonal,
  emptySchool,
  personalSchema,
  schoolSchema,
  toContactInput,
  toPersonalInput,
  toSchoolInput,
} from './form/schema'

const schema = z.object({ email: rules.email(), personal: personalSchema, school: schoolSchema, contact: contactSchema })
type Values = z.infer<typeof schema>

/** Öğrenci İşleri'nin elle öğrenci kaydı açması. Kayıt onaylı açılır; öğrenciye davet e-postası gider. */
export default function StudentCreatePage() {
  const navigate = useNavigate()
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])

  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { email: '', personal: emptyPersonal(), school: emptySchool(), contact: emptyContact() },
  })

  const mutation = useMutation({
    mutationFn: (values: Values) =>
      studentsApi.create({
        email: values.email.trim(),
        personal: toPersonalInput(values.personal),
        school: toSchoolInput(values.school),
        contact: toContactInput(values.contact),
      }),
    onSuccess: (student) => {
      queryClient.setQueryData(queryKeys.students.detail(student.id), student)
      void queryClient.invalidateQueries({ queryKey: queryKeys.students.all })
      notify.success('Öğrenci eklendi; şifre belirleme bağlantısı e-postayla gönderildi.')
      guard.allowNavigation()
      navigate(`/ogrenciler/${student.id}`, { replace: true })
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })

  const guard = useUnsavedChangesGuard(form.formState.isDirty && !mutation.isSuccess)

  return (
    <>
      <PageHeader title="Yeni öğrenci" back={{ to: '/ogrenciler', label: 'Öğrenciler' }} />
      <StudentForm
        form={form}
        mode="create"
        error={mutation.error}
        unmapped={unmapped}
        saving={mutation.isPending}
        onSubmit={form.handleSubmit((values) => {
          setUnmapped([])
          mutation.mutate(values)
        })}
        onCancel={() => navigate('/ogrenciler')}
      />
      {guard.dialog}
    </>
  )
}
