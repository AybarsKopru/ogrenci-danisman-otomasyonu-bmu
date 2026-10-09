import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Link, Stack, Typography } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link as RouterLink } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { ErrorAlert } from '../../components/ErrorAlert'
import { FormTextField } from '../../components/form'
import { rules } from '../../lib/validation'
import { AuthCard } from './AuthCard'

const schema = z.object({ email: rules.email() })
type Values = z.infer<typeof schema>

/**
 * Şifre sıfırlama bağlantısı isteme. E-posta kayıtlı olsun olmasın aynı mesaj gösterilir
 * (bu sayfa üzerinden kimin kayıtlı olduğu öğrenilemez).
 */
export default function ForgotPasswordPage() {
  const { control, handleSubmit } = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '' } })
  const mutation = useMutation({ mutationFn: (values: Values) => authApi.forgotPassword(values) })

  return (
    <AuthCard
      title="Şifremi unuttum"
      subtitle="E-posta adresinizi yazın; size yeni şifre belirlemeniz için bir bağlantı gönderelim."
      footer={
        <Link component={RouterLink} to="/giris" variant="body2">
          Giriş sayfasına dön
        </Link>
      }
    >
      {mutation.isSuccess ? (
        <Alert severity="success">
          E-posta adresi kayıtlıysa şifre sıfırlama bağlantısı gönderildi. Bağlantı 2 saat geçerlidir ve bir kez kullanılabilir.
          <Typography variant="body2" sx={{ mt: 1 }}>
            E-posta gelmediyse istenmeyen (spam) klasörünü kontrol edin.
          </Typography>
        </Alert>
      ) : (
        <Box component="form" noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))}>
          <Stack spacing={2}>
            {mutation.error && <ErrorAlert error={mutation.error} />}
            <FormTextField control={control} name="email" label="E-posta" type="email" autoComplete="email" autoFocus required />
            <Button type="submit" variant="contained" size="large" loading={mutation.isPending}>
              Bağlantı gönder
            </Button>
          </Stack>
        </Box>
      )}
    </AuthCard>
  )
}
