import { zodResolver } from '@hookform/resolvers/zod'
import { Box, Button, Stack } from '@mui/material'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { FormProvider, useForm } from 'react-hook-form'
import { z } from 'zod'
import { meApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { StudentDetailDto } from '../../api/types.gen'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { useNotify } from '../../components/notify'
import { SectionCard } from '../../components/SectionCard'
import { useUnsavedChangesGuard } from '../../components/useUnsavedChangesGuard'
import { applyServerErrors } from '../../lib/serverErrors'
import { ContactInfoSection } from '../students/form/ContactInfoSection'
import { PersonalInfoSection } from '../students/form/PersonalInfoSection'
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
} from '../students/form/schema'
import { SchoolInfoSection } from '../students/form/SchoolInfoSection'

const registrationSchema = z.object({ personal: personalSchema, school: schoolSchema })
const contactFormSchema = z.object({ contact: contactSchema })

interface Props {
  student: StudentDetailDto
  onDone: () => void
}

function useSaved(onDone: () => void, message: string) {
  const queryClient = useQueryClient()
  const notify = useNotify()
  return (updated: StudentDetailDto) => {
    queryClient.setQueryData(queryKeys.me.student, updated)
    notify.success(message)
    onDone()
  }
}

/** Kimlik ve okul bilgileri: yalnızca kayıt onaylanana kadar öğrenci tarafından değiştirilebilir. */
export function RegistrationEditForm({ student, onDone }: Props) {
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const saved = useSaved(onDone, 'Kimlik ve okul bilgileriniz kaydedildi.')
  const form = useForm<z.infer<typeof registrationSchema>>({
    resolver: zodResolver(registrationSchema),
    defaultValues: { personal: personalValuesFrom(student.personal), school: schoolValuesFrom(student.school) },
  })
  const mutation = useMutation({
    mutationFn: (values: z.infer<typeof registrationSchema>) =>
      meApi.updateRegistration({ personal: toPersonalInput(values.personal), school: toSchoolInput(values.school), version: student.version }),
    onSuccess: (updated) => {
      guard.allowNavigation()
      saved(updated)
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })
  const guard = useUnsavedChangesGuard(form.formState.isDirty && !mutation.isSuccess)

  return (
    <FormProvider {...form}>
      <Box component="form" noValidate onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
        <Stack spacing={2}>
          <SectionCard title="Kimlik bilgileri">
            <PersonalInfoSection />
          </SectionCard>
          <SectionCard title="Okul bilgileri">
            <SchoolInfoSection currentDepartment={student.school.department} />
          </SectionCard>
          <MutationErrorAlert
            error={mutation.error}
            unmapped={unmapped}
            onReload={() => {
              void queryClient.invalidateQueries({ queryKey: queryKeys.me.student })
              onDone()
            }}
          />
          <FormActions saving={mutation.isPending} onCancel={onDone} />
        </Stack>
      </Box>
      {guard.dialog}
    </FormProvider>
  )
}

/** İletişim, adres ve veli bilgileri: öğrenci her zaman güncelleyebilir. */
export function ContactEditForm({ student, onDone }: Props) {
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const saved = useSaved(onDone, 'İletişim bilgileriniz kaydedildi.')
  const form = useForm<z.infer<typeof contactFormSchema>>({
    resolver: zodResolver(contactFormSchema),
    defaultValues: { contact: contactValuesFrom(student.contact) },
  })
  const mutation = useMutation({
    mutationFn: (values: z.infer<typeof contactFormSchema>) =>
      meApi.updateContact({ contact: toContactInput(values.contact), version: student.version }),
    onSuccess: (updated) => {
      guard.allowNavigation()
      saved(updated)
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })
  const guard = useUnsavedChangesGuard(form.formState.isDirty && !mutation.isSuccess)

  return (
    <FormProvider {...form}>
      <Box component="form" noValidate onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
        <Stack spacing={2}>
          <SectionCard title="İletişim ve veli bilgileri">
            <ContactInfoSection />
          </SectionCard>
          <MutationErrorAlert
            error={mutation.error}
            unmapped={unmapped}
            onReload={() => {
              void queryClient.invalidateQueries({ queryKey: queryKeys.me.student })
              onDone()
            }}
          />
          <FormActions saving={mutation.isPending} onCancel={onDone} />
        </Stack>
      </Box>
      {guard.dialog}
    </FormProvider>
  )
}

function FormActions({ saving, onCancel }: { saving: boolean; onCancel: () => void }) {
  return (
    <Stack direction="row" spacing={1} sx={{ justifyContent: 'flex-end' }}>
      <Button onClick={onCancel} disabled={saving}>
        Vazgeç
      </Button>
      <Button type="submit" variant="contained" loading={saving}>
        Kaydet
      </Button>
    </Stack>
  )
}
