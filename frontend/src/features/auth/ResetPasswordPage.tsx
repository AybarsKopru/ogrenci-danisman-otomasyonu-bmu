import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Link, Stack } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link as RouterLink } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { ErrorAlert } from '../../components/ErrorAlert'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules, withPasswordConfirmation } from '../../lib/validation'
import { AuthCard } from './AuthCard'
import { useEmailLinkParams } from './linkParams'
import { NewPasswordFields } from './NewPasswordFields'

const schema = withPasswordConfirmation(z.object({ newPassword: rules.newPassword(), confirmPassword: z.string() }))
type Values = z.infer<typeof schema>

/** E-postadaki şifre sıfırlama bağlantısının açtığı sayfa (/sifre-sifirla?userId=&token=). */
export default function ResetPasswordPage() {
  const link = useEmailLinkParams()
  const { control, handleSubmit, setError, getValues } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { newPassword: '', confirmPassword: '' },
  })
  const mutation = useMutation({
    mutationFn: (values: Values) => authApi.resetPassword({ userId: link.userId, token: link.token, newPassword: values.newPassword }),
    onError: (error) => applyServerErrors(error, setError, getValues),
  })

  const invalidLink = !link.valid || (isApiError(mutation.error) && mutation.error.code === 'auth.invalid_link')

  return (
    <AuthCard
      title="Yeni şifre belirle"
      footer={
        <Link component={RouterLink} to="/giris" variant="body2">
          Giriş sayfasına dön
        </Link>
      }
    >
      {mutation.isSuccess ? (
        <Stack spacing={2}>
          <Alert severity="success">Şifreniz değiştirildi. Güvenliğiniz için açık olan tüm oturumlarınız kapatıldı.</Alert>
          <Button component={RouterLink} to="/giris" variant="contained">
            Giriş yap
          </Button>
        </Stack>
      ) : invalidLink ? (
        <Stack spacing={2}>
          <Alert severity="error">Bağlantı geçersiz veya süresi dolmuş. Şifre sıfırlama bağlantıları 2 saat geçerlidir ve bir kez kullanılabilir.</Alert>
          <Button component={RouterLink} to="/sifre-unuttum" variant="contained">
            Yeni bağlantı iste
          </Button>
        </Stack>
      ) : (
        <Box component="form" noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))}>
          <Stack spacing={2}>
            {mutation.error && <ErrorAlert error={mutation.error} />}
            <NewPasswordFields control={control} autoFocus />
            <Button type="submit" variant="contained" size="large" loading={mutation.isPending}>
              Şifreyi kaydet
            </Button>
          </Stack>
        </Box>
      )}
    </AuthCard>
  )
}
