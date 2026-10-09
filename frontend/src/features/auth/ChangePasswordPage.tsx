import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Box, Button, Stack } from '@mui/material'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link as RouterLink, useNavigate } from 'react-router'
import { z } from 'zod'
import { authApi } from '../../api/endpoints'
import { useAuth, useCurrentUser } from '../../auth/AuthContext'
import { homePathFor } from '../../auth/roles'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PasswordField } from '../../components/form'
import { useNotify } from '../../components/notify'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules, withPasswordConfirmation } from '../../lib/validation'
import { AuthCard } from './AuthCard'
import { NewPasswordFields } from './NewPasswordFields'

const schema = withPasswordConfirmation(
  z.object({
    currentPassword: z.string().min(1, 'Mevcut şifre zorunludur.'),
    newPassword: rules.newPassword(),
    confirmPassword: z.string(),
  }),
).refine((values) => values.newPassword !== values.currentPassword, {
  message: 'Yeni şifre mevcut şifreyle aynı olamaz.',
  path: ['newPassword'],
})
type Values = z.infer<typeof schema>

/** Şifre değiştirme. İlk girişte zorunludur; başarılı olunca diğer cihazlardaki oturumlar kapanır. */
export default function ChangePasswordPage() {
  const user = useCurrentUser()
  const { applySession, logout } = useAuth()
  const navigate = useNavigate()
  const notify = useNotify()
  const forced = user.mustChangePassword

  const { control, handleSubmit, setError, getValues } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  })
  const mutation = useMutation({
    mutationFn: (values: Values) => authApi.changePassword({ currentPassword: values.currentPassword, newPassword: values.newPassword }),
    onSuccess: (response) => {
      applySession(response)
      notify.success('Şifreniz değiştirildi. Diğer cihazlardaki oturumlarınız kapatıldı.')
      navigate(homePathFor(response.user), { replace: true })
    },
    onError: (error) => applyServerErrors(error, setError, getValues),
  })

  return (
    <AuthCard
      title="Şifre değiştir"
      subtitle={forced ? undefined : 'Şifreniz değişince diğer cihazlardaki oturumlarınız kapatılır.'}
      footer={
        forced ? (
          <Button size="small" onClick={() => void logout()}>
            Çıkış yap
          </Button>
        ) : (
          <Button size="small" component={RouterLink} to="/">
            Vazgeç ve geri dön
          </Button>
        )
      }
    >
      <Box component="form" noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))}>
        <Stack spacing={2}>
          {forced && <Alert severity="info">Güvenliğiniz için ilk girişte size verilen şifreyi değiştirmeniz gerekiyor.</Alert>}
          {mutation.error && <ErrorAlert error={mutation.error} />}
          <PasswordField control={control} name="currentPassword" label="Mevcut şifre" autoComplete="current-password" autoFocus required />
          <NewPasswordFields control={control} />
          <Button type="submit" variant="contained" size="large" loading={mutation.isPending}>
            Şifreyi değiştir
          </Button>
        </Stack>
      </Box>
    </AuthCard>
  )
}
