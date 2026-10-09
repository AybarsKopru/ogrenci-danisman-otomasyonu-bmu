import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Grid } from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { advisorsApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { AcademicTitleValues, type AcademicTitle, type AdvisorDetailDto } from '../../api/types.gen'
import { ErrorAlert } from '../../components/ErrorAlert'
import { FormSelect, FormTextField } from '../../components/form'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { PageLoader } from '../../components/PageLoader'
import { useNotify } from '../../components/notify'
import { formatPhone } from '../../lib/format'
import { academicTitleLabels } from '../../lib/labels'
import { applyServerErrors } from '../../lib/serverErrors'
import { emptyToNull, rules } from '../../lib/validation'
import { useFaculties } from '../organization/useFaculties'

const baseSchema = z.object({
  title: rules.choice('Unvan'),
  firstName: rules.personName('Ad'),
  lastName: rules.personName('Soyad'),
  facultyId: rules.choice('Fakülte'),
  departmentId: rules.choice('Bölüm'),
  officePhone: rules.optionalPhone('Ofis telefonu'),
  officeLocation: rules.optionalText('Ofis', 100),
  officeHours: rules.optionalText('Görüşme saatleri', 500),
})
const createSchema = baseSchema.extend({ email: rules.email('Kurumsal e-posta') })
type Values = z.infer<typeof createSchema>

const titleOptions = AcademicTitleValues.map((value) => ({ value, label: academicTitleLabels[value] }))

const valuesFrom = (advisor: AdvisorDetailDto): Values => ({
  email: advisor.email,
  title: advisor.title,
  firstName: advisor.firstName,
  lastName: advisor.lastName,
  facultyId: advisor.department.facultyId,
  departmentId: advisor.department.id,
  officePhone: advisor.officePhone ? formatPhone(advisor.officePhone) : '',
  officeLocation: advisor.officeLocation ?? '',
  officeHours: advisor.officeHours ?? '',
})

/** Danışman hesabı açma (davet e-postası gider) veya düzenleme. Yalnızca Admin. */
export function AdvisorFormDialog({ advisorId, onClose }: { advisorId?: string; onClose: () => void }) {
  const editing = !!advisorId
  const advisor = useQuery({
    queryKey: queryKeys.advisors.detail(advisorId ?? ''),
    queryFn: () => advisorsApi.get(advisorId!),
    enabled: editing,
    staleTime: 0,
  })

  return (
    <Dialog open onClose={onClose} maxWidth="md" fullWidth>
      <DialogTitle>{editing ? 'Danışmanı düzenle' : 'Yeni danışman'}</DialogTitle>
      {editing && advisor.isPending ? (
        <DialogContent>
          <PageLoader />
        </DialogContent>
      ) : editing && advisor.isError ? (
        <DialogContent>
          <ErrorAlert error={advisor.error} onRetry={() => void advisor.refetch()} />
        </DialogContent>
      ) : (
        <AdvisorForm advisor={advisor.data} onClose={onClose} />
      )}
    </Dialog>
  )
}

function AdvisorForm({ advisor, onClose }: { advisor?: AdvisorDetailDto; onClose: () => void }) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const faculties = useFaculties()
  const [unmapped, setUnmapped] = useState<string[]>([])

  const form = useForm<Values>({
    resolver: zodResolver(advisor ? baseSchema.extend({ email: z.string() }) : createSchema),
    defaultValues: advisor
      ? valuesFrom(advisor)
      : { email: '', title: '', firstName: '', lastName: '', facultyId: '', departmentId: '', officePhone: '', officeLocation: '', officeHours: '' },
  })
  const { control, setValue, getValues } = form
  const facultyId = useWatch({ control, name: 'facultyId' })

  const facultyOptions = (faculties.data ?? []).map((faculty) => ({ value: faculty.id, label: faculty.name }))
  const departmentOptions = useMemo(
    () =>
      (faculties.data?.find((faculty) => faculty.id === facultyId)?.departments ?? []).map((department) => ({
        value: department.id,
        label: `${department.name} (${department.code})`,
      })),
    [faculties.data, facultyId],
  )

  useEffect(() => {
    const departmentId = getValues('departmentId')
    if (departmentId && faculties.data && !departmentOptions.some((option) => option.value === departmentId)) {
      setValue('departmentId', '')
    }
  }, [departmentOptions, faculties.data, getValues, setValue])

  const mutation = useMutation({
    mutationFn: (values: Values) => {
      const body = {
        title: values.title as AcademicTitle,
        firstName: values.firstName.trim(),
        lastName: values.lastName.trim(),
        departmentId: values.departmentId,
        officePhone: emptyToNull(values.officePhone),
        officeLocation: emptyToNull(values.officeLocation),
        officeHours: emptyToNull(values.officeHours),
      }
      return advisor ? advisorsApi.update(advisor.id, { ...body, version: advisor.version }) : advisorsApi.create({ ...body, email: values.email.trim() })
    },
    onSuccess: (saved) => {
      queryClient.setQueryData(queryKeys.advisors.detail(saved.id), saved)
      void queryClient.invalidateQueries({ queryKey: queryKeys.advisors.all })
      notify.success(advisor ? 'Danışman bilgileri kaydedildi.' : 'Danışman hesabı açıldı; şifre belirleme bağlantısı e-postayla gönderildi.')
      onClose()
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })

  return (
    <form noValidate onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
      <DialogContent>
        <Grid container spacing={2} sx={{ pt: 1 }}>
          <Grid size={12}>
            {advisor ? (
              <FormTextField control={control} name="email" label="Kurumsal e-posta" disabled helperText="E-posta adresi değiştirilemez." />
            ) : (
              <FormTextField
                control={control}
                name="email"
                label="Kurumsal e-posta"
                type="email"
                required
                autoFocus
                helperText="Danışmana bu adrese şifresini belirleyeceği bir davet bağlantısı gönderilir (7 gün geçerli)."
              />
            )}
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <FormSelect control={control} name="title" label="Unvan" options={titleOptions} required />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <FormTextField control={control} name="firstName" label="Ad" required />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <FormTextField control={control} name="lastName" label="Soyad" required />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <FormSelect control={control} name="facultyId" label="Fakülte" options={facultyOptions} required />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <FormSelect control={control} name="departmentId" label="Bölüm" options={departmentOptions} required disabled={!facultyId} />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <FormTextField control={control} name="officePhone" label="Ofis telefonu" type="tel" />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <FormTextField control={control} name="officeLocation" label="Ofis" />
          </Grid>
          <Grid size={12}>
            <FormTextField control={control} name="officeHours" label="Görüşme saatleri" multiline minRows={2} />
          </Grid>
          {advisor && (
            <Grid size={12}>
              <Alert severity="info">Hesabı pasifleştirmek için Kullanıcılar sayfasını kullanın. Aktif öğrencisi olan danışman pasifleştirilemez.</Alert>
            </Grid>
          )}
          {mutation.error ? (
            <Grid size={12}>
              <MutationErrorAlert error={mutation.error} unmapped={unmapped} />
            </Grid>
          ) : null}
        </Grid>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button type="submit" variant="contained" loading={mutation.isPending}>
          {advisor ? 'Kaydet' : 'Hesabı aç'}
        </Button>
      </DialogActions>
    </form>
  )
}
