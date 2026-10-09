import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Link, Stack } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link as RouterLink, useNavigate } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { useAuth } from '../../auth/AuthContext'
import { homePathFor } from '../../auth/roles'
import { ErrorAlert } from '../../components/ErrorAlert'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules, withPasswordConfirmation } from '../../lib/validation'
import { AuthCard } from './AuthCard'
import { useEmailLinkParams } from './linkParams'
import { NewPasswordFields } from './NewPasswordFields'

const schema = withPasswordConfirmation(z.object({ newPassword: rules.newPassword(), confirmPassword: z.string() }))
type Values = z.infer<typeof schema>

/**
 * Davet bağlantısı (/davet?userId=&token=). Admin'in açtığı hesaplarda kişi şifresini kendisi belirler;
 * şifre hiçbir zaman başkasına gösterilmez. Şifre belirlenince oturum açılır.
 */
export default function AcceptInvitationPage() {
  const link = useEmailLinkParams()
  const { applySession } = useAuth()
  const navigate = useNavigate()
  const { control, handleSubmit, setError, getValues } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { newPassword: '', confirmPassword: '' },
  })
  const mutation = useMutation({
    mutationFn: (values: Values) => authApi.acceptInvitation({ userId: link.userId, token: link.token, newPassword: values.newPassword }),
    onSuccess: (response) => {
      applySession(response)
      navigate(homePathFor(response.user), { replace: true })
    },
    onError: (error) => applyServerErrors(error, setError, getValues),
  })

  const errorCode = isApiError(mutation.error) ? mutation.error.code : undefined

  return (
    <AuthCard
      title="Hesabınızı etkinleştirin"
      subtitle="Hesabınız açıldı. Giriş için kullanacağınız şifreyi belirleyin."
      footer={
        <Link component={RouterLink} to="/giris" variant="body2">
          Giriş sayfasına git
        </Link>
      }
    >
      {errorCode === 'auth.invitation_already_accepted' ? (
        <Stack spacing={2}>
          <Alert severity="info">Bu davet zaten kullanılmış. Şifrenizi unuttuysanız şifre sıfırlamayı kullanın.</Alert>
          <Button component={RouterLink} to="/giris" variant="contained">
            Giriş yap
          </Button>
        </Stack>
      ) : !link.valid || errorCode === 'auth.invalid_link' ? (
        <Alert severity="error">
          Davet bağlantısı geçersiz veya süresi dolmuş (davetler 7 gün geçerlidir). Sistem yöneticisinden yeni bir davet ya da şifre sıfırlama
          bağlantısı isteyin.
        </Alert>
      ) : (
        <Box component="form" noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))}>
          <Stack spacing={2}>
            {mutation.error && <ErrorAlert error={mutation.error} />}
            <NewPasswordFields control={control} autoFocus />
            <Button type="submit" variant="contained" size="large" loading={mutation.isPending}>
              Şifreyi belirle ve giriş yap
            </Button>
          </Stack>
        </Box>
      )}
    </AuthCard>
  )
}
