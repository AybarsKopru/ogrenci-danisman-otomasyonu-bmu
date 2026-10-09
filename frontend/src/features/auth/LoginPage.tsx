import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Link, Stack, Typography } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link as RouterLink } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { useAuth } from '../../auth/AuthContext'
import { ErrorAlert } from '../../components/ErrorAlert'
import { FormTextField, PasswordField } from '../../components/form'
import { rules } from '../../lib/validation'
import { AuthCard } from './AuthCard'

const schema = z.object({
  email: rules.email(),
  password: z.string().min(1, 'Şifre zorunludur.'),
})
type Values = z.infer<typeof schema>

/** Giriş. Başarılı girişten sonra yönlendirmeyi AnonymousOnly yapar (dönüş adresi veya role göre ana sayfa). */
export default function LoginPage() {
  const { login, sessionExpired, idleSignedOut } = useAuth()
  const { control, handleSubmit, getValues } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { email: '', password: '' },
  })

  const loginMutation = useMutation({ mutationFn: (values: Values) => login(values.email, values.password) })
  const resendMutation = useMutation({ mutationFn: () => authApi.resendConfirmation({ email: getValues('email') }) })

  const emailNotConfirmed = isApiError(loginMutation.error) && loginMutation.error.code === 'auth.email_not_confirmed'

  return (
    <AuthCard
      title="Giriş yap"
      subtitle="Okul e-posta adresiniz ve şifrenizle giriş yapın."
      footer={
        <Typography variant="body2">
          Öğrenci misiniz ve hesabınız yok mu?{' '}
          <Link component={RouterLink} to="/kayit">
            Kayıt olun
          </Link>
        </Typography>
      }
    >
      <Box component="form" noValidate onSubmit={handleSubmit((values) => loginMutation.mutate(values))}>
        <Stack spacing={2}>
          {sessionExpired && !loginMutation.error && <Alert severity="info">Oturumunuz sona erdi. Lütfen tekrar giriş yapın.</Alert>}
          {idleSignedOut && !loginMutation.error && (
            <Alert severity="info">Uzun süre işlem yapmadığınız için güvenliğiniz gereği oturumunuz kapatıldı.</Alert>
          )}
          {loginMutation.error && (
            <ErrorAlert error={loginMutation.error} severity={emailNotConfirmed ? 'warning' : 'error'}>
              {emailNotConfirmed && (
                <Box sx={{ mt: 1 }}>
                  {resendMutation.isSuccess ? (
                    <Typography variant="body2">Yeni doğrulama bağlantısı gönderildi. Gelen kutunuzu kontrol edin.</Typography>
                  ) : (
                    <Button size="small" variant="outlined" color="inherit" loading={resendMutation.isPending} onClick={() => resendMutation.mutate()}>
                      Doğrulama e-postasını yeniden gönder
                    </Button>
                  )}
                </Box>
              )}
            </ErrorAlert>
          )}
          <FormTextField control={control} name="email" label="E-posta" type="email" autoComplete="username" autoFocus required />
          <PasswordField control={control} name="password" label="Şifre" autoComplete="current-password" required />
          <Box sx={{ textAlign: 'right', mt: -1 }}>
            <Link component={RouterLink} to="/sifre-unuttum" variant="body2">
              Şifremi unuttum
            </Link>
          </Box>
          <Button type="submit" variant="contained" size="large" loading={loginMutation.isPending}>
            Giriş yap
          </Button>
          <Typography variant="caption" color="text.secondary">
            Personel hesapları sistem yöneticisi tarafından açılır; ilk girişte e-postanızdaki davet bağlantısını kullanın.
          </Typography>
        </Stack>
      </Box>
    </AuthCard>
  )
}
