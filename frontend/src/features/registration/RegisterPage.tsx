import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Grid, Link, Stack, Step, StepLabel, Stepper, Typography } from '@mui/material'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { FormProvider, useForm, type FieldPath } from 'react-hook-form'
import { Link as RouterLink } from 'react-router'
import { z } from 'zod'
import { publicApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import { ErrorAlert } from '../../components/ErrorAlert'
import { FormCheckbox, FormTextField, PasswordField } from '../../components/form'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { SimpleMarkdown } from '../../components/SimpleMarkdown'
import { useUnsavedChangesGuard } from '../../components/useUnsavedChangesGuard'
import { applyServerErrors } from '../../lib/serverErrors'
import { passwordHint, rules } from '../../lib/validation'
import { AuthCard } from '../auth/AuthCard'
import { ContactInfoSection } from '../students/form/ContactInfoSection'
import { PersonalInfoSection } from '../students/form/PersonalInfoSection'
import { SchoolInfoSection } from '../students/form/SchoolInfoSection'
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
} from '../students/form/schema'

const schema = z.object({
  email: rules.email(),
  password: rules.newPassword(),
  confirmPassword: z.string(),
  personal: personalSchema,
  school: schoolSchema,
  contact: contactSchema,
  kvkkConsent: z.boolean().refine((value) => value, 'Kayıt için aydınlatma metnini okuyup onaylamanız gerekiyor.'),
})
type Values = z.infer<typeof schema>

const steps: { label: string; fields: FieldPath<Values>[] }[] = [
  { label: 'Hesap', fields: ['email', 'password', 'confirmPassword'] },
  { label: 'Kimlik', fields: ['personal'] },
  { label: 'Okul', fields: ['school'] },
  { label: 'İletişim ve veli', fields: ['contact'] },
  { label: 'Onay', fields: ['kvkkConsent'] },
]

/** Hata hangi alandaysa o adımı açar ("personal.nationalId" → Kimlik adımı). */
function stepOf(field: string) {
  const root = field.split(/[.[]/)[0]
  const index = steps.findIndex((step) => step.fields.includes(root as FieldPath<Values>))
  return index >= 0 ? index : steps.length - 1
}

/**
 * Öğrencinin kendi kaydı. Akış: form → e-posta doğrulama → Öğrenci İşleri onayı → danışman ataması.
 * KVKK aydınlatma metni okunup onaylanmadan kayıt gönderilemez; onaylanan metin sürümü kaydedilir.
 */
export default function RegisterPage() {
  const [activeStep, setActiveStep] = useState(0)
  const [noticeOpen, setNoticeOpen] = useState(false)
  const [unmapped, setUnmapped] = useState<string[]>([])

  const notice = useQuery({ queryKey: queryKeys.privacyNotice, queryFn: publicApi.privacyNotice, staleTime: 10 * 60_000 })

  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      email: '',
      password: '',
      confirmPassword: '',
      personal: emptyPersonal(),
      school: emptySchool(),
      contact: emptyContact(),
      kvkkConsent: false,
    },
  })
  const { control, handleSubmit, trigger, getValues, setError, formState } = form

  const mutation = useMutation({
    mutationFn: (values: Values) =>
      publicApi.register({
        email: values.email.trim(),
        password: values.password,
        personal: toPersonalInput(values.personal),
        school: toSchoolInput(values.school),
        contact: toContactInput(values.contact),
        kvkkConsent: values.kvkkConsent,
        kvkkConsentVersion: notice.data?.version ?? '',
      }),
    onSuccess: () => guard.allowNavigation(),
    onError: (error) => {
      setUnmapped(applyServerErrors(error, setError, getValues))
      const fields = isApiError(error) ? Object.keys(error.fieldErrors) : []
      if (fields.length > 0) setActiveStep(Math.min(...fields.map(stepOf)))
    },
  })

  const guard = useUnsavedChangesGuard(formState.isDirty && !mutation.isSuccess)

  const next = async () => {
    const valid = await trigger(steps[activeStep].fields, { shouldFocus: true })
    if (activeStep === 0 && getValues('password') !== getValues('confirmPassword')) {
      setError('confirmPassword', { type: 'validate', message: 'Şifreler eşleşmiyor.' }, { shouldFocus: true })
      return
    }
    if (valid) setActiveStep((step) => step + 1)
  }

  const submit = handleSubmit(
    (values) => {
      if (values.password !== values.confirmPassword) {
        setActiveStep(0)
        setError('confirmPassword', { type: 'validate', message: 'Şifreler eşleşmiyor.' })
        return
      }
      setUnmapped([])
      mutation.mutate(values)
    },
    (errors) => setActiveStep(Math.min(...Object.keys(errors).map(stepOf))),
  )

  if (mutation.isSuccess) {
    return (
      <AuthCard title="Kaydınız alındı" maxWidth={560}>
        <Stack spacing={2}>
          <Alert severity="success">
            <strong>{getValues('email')}</strong> adresine bir doğrulama bağlantısı gönderdik. Bağlantıya tıklayarak e-posta adresinizi doğrulayın
            (bağlantı 3 gün geçerlidir).
          </Alert>
          <Typography variant="body2">
            Ardından kaydınız Öğrenci İşleri tarafından incelenecek. Onaylanana kadar giriş yapıp bilgilerinizi düzeltebilirsiniz. Onaydan sonra size
            bir danışman atanır.
          </Typography>
          <Button component={RouterLink} to="/giris" variant="contained">
            Giriş sayfasına git
          </Button>
        </Stack>
      </AuthCard>
    )
  }

  const isLast = activeStep === steps.length - 1

  return (
    <AuthCard
      title="Öğrenci kaydı"
      subtitle="Bilgileriniz Öğrenci İşleri onayından sonra danışmanınızla paylaşılır."
      maxWidth={760}
      footer={
        <Typography variant="body2">
          Zaten hesabınız var mı?{' '}
          <Link component={RouterLink} to="/giris">
            Giriş yapın
          </Link>
        </Typography>
      }
    >
      <Stepper activeStep={activeStep} alternativeLabel sx={{ mb: 4, '& .MuiStepLabel-label': { fontSize: 12 } }}>
        {steps.map((step) => (
          <Step key={step.label}>
            <StepLabel>{step.label}</StepLabel>
          </Step>
        ))}
      </Stepper>

      <FormProvider {...form}>
        <Box
          component="form"
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            if (isLast) void submit(event)
            else void next()
          }}
        >
          <Stack spacing={3}>
            {activeStep === 0 && (
              <Grid container spacing={2}>
                <Grid size={12}>
                  <FormTextField
                    control={control}
                    name="email"
                    label="E-posta"
                    type="email"
                    autoComplete="email"
                    required
                    helperText="Okul e-posta adresinizi kullanın; doğrulama bağlantısı bu adrese gönderilir."
                  />
                </Grid>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <PasswordField control={control} name="password" label="Şifre" autoComplete="new-password" required helperText={passwordHint} />
                </Grid>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <PasswordField control={control} name="confirmPassword" label="Şifre (tekrar)" autoComplete="new-password" required />
                </Grid>
              </Grid>
            )}
            {activeStep === 1 && <PersonalInfoSection />}
            {activeStep === 2 && <SchoolInfoSection />}
            {activeStep === 3 && <ContactInfoSection />}
            {activeStep === 4 && (
              <Stack spacing={2}>
                <Typography variant="body2">
                  Kişisel verileriniz 6698 sayılı KVKK kapsamında yalnızca akademik danışmanlık ve öğrenci işleri süreçleri için işlenir. Sağlık, din,
                  kan grubu gibi özel nitelikli veriler istenmez.
                </Typography>
                {notice.isError && <ErrorAlert error={notice.error} onRetry={() => void notice.refetch()} />}
                <Box>
                  <Button variant="outlined" onClick={() => setNoticeOpen(true)} disabled={!notice.data}>
                    Aydınlatma metnini oku
                  </Button>
                </Box>
                <FormCheckbox
                  control={control}
                  name="kvkkConsent"
                  label={`Kişisel Verilerin Korunması Hakkında Aydınlatma Metni'ni okudum ve anladım.${notice.data ? ` (Sürüm ${notice.data.version})` : ''}`}
                />
              </Stack>
            )}

            {mutation.error ? <MutationErrorAlert error={mutation.error} unmapped={unmapped} /> : null}

            <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between' }}>
              <Button onClick={() => setActiveStep((step) => step - 1)} disabled={activeStep === 0 || mutation.isPending}>
                Geri
              </Button>
              <Button type="submit" variant="contained" loading={mutation.isPending} disabled={isLast && !notice.data}>
                {isLast ? 'Kaydı gönder' : 'Devam'}
              </Button>
            </Stack>
          </Stack>
        </Box>
      </FormProvider>

      <Dialog open={noticeOpen} onClose={() => setNoticeOpen(false)} maxWidth="md" fullWidth scroll="paper">
        <DialogTitle>{notice.data?.title}</DialogTitle>
        <DialogContent dividers>{notice.data && <SimpleMarkdown text={notice.data.content} />}</DialogContent>
        <DialogActions>
          <Button onClick={() => setNoticeOpen(false)}>Kapat</Button>
          <Button
            variant="contained"
            onClick={() => {
              form.setValue('kvkkConsent', true, { shouldDirty: true, shouldValidate: true })
              setNoticeOpen(false)
            }}
          >
            Okudum, onaylıyorum
          </Button>
        </DialogActions>
      </Dialog>
      {guard.dialog}
    </AuthCard>
  )
}
