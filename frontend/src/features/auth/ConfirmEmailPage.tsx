import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, CircularProgress, Link, Stack, Typography } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { useForm } from 'react-hook-form'
import { Link as RouterLink } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { FormTextField } from '../../components/form'
import { rules } from '../../lib/validation'
import { AuthCard } from './AuthCard'
import { useEmailLinkParams } from './linkParams'

const resendSchema = z.object({ email: rules.email() })
type ResendValues = z.infer<typeof resendSchema>

/** E-posta doğrulama bağlantısı (/eposta-dogrula?userId=&token=). Sayfa açılınca doğrulama kendiliğinden yapılır. */
export default function ConfirmEmailPage() {
  const link = useEmailLinkParams()
  const confirm = useMutation({ mutationFn: () => authApi.confirmEmail({ userId: link.userId, token: link.token }) })
  const started = useRef(false)

  useEffect(() => {
    // Geliştirme modunda (StrictMode) efekt iki kez çalışır; istek bir kez gönderilsin
    if (link.valid && !started.current) {
      started.current = true
      confirm.mutate()
    }
  }, [link.valid, confirm])

  return (
    <AuthCard
      title="E-posta doğrulama"
      footer={
        <Link component={RouterLink} to="/giris" variant="body2">
          Giriş sayfasına git
        </Link>
      }
    >
      {confirm.isSuccess ? (
        <Stack spacing={2}>
          <Alert severity="success">E-posta adresiniz doğrulandı.</Alert>
          <Typography variant="body2">
            Kaydınız Öğrenci İşleri tarafından incelenecek. Bu sırada giriş yapıp bilgilerinizi görebilir ve düzeltebilirsiniz.
          </Typography>
          <Button component={RouterLink} to="/giris" variant="contained">
            Giriş yap
          </Button>
        </Stack>
      ) : link.valid && !confirm.isError ? (
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }} role="status">
          <CircularProgress size={24} />
          <Typography>E-posta adresiniz doğrulanıyor…</Typography>
        </Box>
      ) : (
        <Stack spacing={2}>
          <Alert severity="error">
            Doğrulama bağlantısı geçersiz veya süresi dolmuş (bağlantılar 3 gün geçerlidir). Yeni bağlantı için e-posta adresinizi yazın.
          </Alert>
          <ResendForm />
        </Stack>
      )}
    </AuthCard>
  )
}

function ResendForm() {
  const { control, handleSubmit } = useForm<ResendValues>({ resolver: zodResolver(resendSchema), defaultValues: { email: '' } })
  const resend = useMutation({ mutationFn: (values: ResendValues) => authApi.resendConfirmation(values) })

  if (resend.isSuccess) {
    return <Alert severity="success">E-posta adresi kayıtlı ve henüz doğrulanmamışsa yeni bir doğrulama bağlantısı gönderildi.</Alert>
  }

  return (
    <Box component="form" noValidate onSubmit={handleSubmit((values) => resend.mutate(values))}>
      <Stack spacing={2}>
        <FormTextField control={control} name="email" label="E-posta" type="email" autoComplete="email" required />
        <Button type="submit" variant="outlined" loading={resend.isPending}>
          Yeni doğrulama bağlantısı gönder
        </Button>
      </Stack>
    </Box>
  )
}
