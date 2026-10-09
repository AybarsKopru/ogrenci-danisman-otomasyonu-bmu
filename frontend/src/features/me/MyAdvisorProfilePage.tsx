import { zodResolver } from '@hookform/resolvers/zod'
import { Box, Button, Grid, Stack } from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { meApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { AdvisorDetailDto } from '../../api/types.gen'
import { DetailList } from '../../components/DetailList'
import { ErrorAlert } from '../../components/ErrorAlert'
import { FormTextField } from '../../components/form'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { SectionCard } from '../../components/SectionCard'
import { useUnsavedChangesGuard } from '../../components/useUnsavedChangesGuard'
import { formatPhone } from '../../lib/format'
import { academicTitleLabels } from '../../lib/labels'
import { applyServerErrors } from '../../lib/serverErrors'
import { emptyToNull, rules } from '../../lib/validation'

const schema = z.object({
  officePhone: rules.optionalPhone('Ofis telefonu'),
  officeLocation: rules.optionalText('Ofis', 100),
  officeHours: rules.optionalText('Görüşme saatleri', 500),
})
type Values = z.infer<typeof schema>

const valuesFrom = (profile: AdvisorDetailDto): Values => ({
  officePhone: profile.officePhone ? formatPhone(profile.officePhone) : '',
  officeLocation: profile.officeLocation ?? '',
  officeHours: profile.officeHours ?? '',
})

/** Danışmanın kendi profili: ofis telefonu, ofis yeri ve görüşme saatleri öğrencilerine gösterilir. */
export default function MyAdvisorProfilePage() {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const profile = useQuery({ queryKey: queryKeys.me.advisor, queryFn: meApi.advisorProfile })
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { officePhone: '', officeLocation: '', officeHours: '' } })
  const { reset } = form

  useEffect(() => {
    if (profile.data) reset(valuesFrom(profile.data))
  }, [profile.data, reset])

  const mutation = useMutation({
    mutationFn: (values: Values) =>
      meApi.updateAdvisorProfile({
        officePhone: emptyToNull(values.officePhone),
        officeLocation: emptyToNull(values.officeLocation),
        officeHours: emptyToNull(values.officeHours),
        version: profile.data!.version,
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKeys.me.advisor, updated)
      notify.success('Profiliniz kaydedildi.')
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })
  const guard = useUnsavedChangesGuard(form.formState.isDirty)

  if (profile.isPending) return <PageLoader />
  if (profile.isError) return <ErrorAlert error={profile.error} onRetry={() => void profile.refetch()} />

  const data = profile.data
  return (
    <>
      <PageHeader title="Profilim" subtitle="Ofis ve görüşme bilgileriniz öğrencilerinize gösterilir." />
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 5 }}>
          <SectionCard title="Danışman bilgileri" subtitle="Bu bilgileri yalnızca sistem yöneticisi değiştirebilir.">
            <DetailList
              items={[
                { label: 'Ad soyad', value: `${academicTitleLabels[data.title]} ${data.firstName} ${data.lastName}`, wide: true },
                { label: 'E-posta', value: data.email, wide: true },
                { label: 'Bölüm', value: `${data.department.name} (${data.department.code})`, wide: true },
                { label: 'Fakülte', value: data.department.facultyName, wide: true },
                { label: 'Aktif öğrenci sayısı', value: data.activeStudentCount, wide: true },
              ]}
            />
          </SectionCard>
        </Grid>
        <Grid size={{ xs: 12, md: 7 }}>
          <SectionCard title="Ofis ve görüşme bilgileri">
            <Box component="form" noValidate onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
              <Stack spacing={2}>
                <FormTextField control={form.control} name="officePhone" label="Ofis telefonu" type="tel" placeholder="0312 123 45 67" />
                <FormTextField control={form.control} name="officeLocation" label="Ofis" placeholder="ör. B Blok, 2. kat, 214" />
                <FormTextField
                  control={form.control}
                  name="officeHours"
                  label="Görüşme saatleri"
                  multiline
                  minRows={3}
                  placeholder={'ör. Pazartesi 14:00-16:00\nÇarşamba 10:00-12:00'}
                />
                <MutationErrorAlert
                  error={mutation.error}
                  unmapped={unmapped}
                  onReload={() => {
                    mutation.reset()
                    void profile.refetch()
                  }}
                />
                <Stack direction="row" spacing={1} sx={{ justifyContent: 'flex-end' }}>
                  <Button onClick={() => reset(valuesFrom(data))} disabled={!form.formState.isDirty || mutation.isPending}>
                    Değişiklikleri geri al
                  </Button>
                  <Button type="submit" variant="contained" loading={mutation.isPending} disabled={!form.formState.isDirty}>
                    Kaydet
                  </Button>
                </Stack>
              </Stack>
            </Box>
          </SectionCard>
        </Grid>
      </Grid>
      {guard.dialog}
    </>
  )
}
