import { Typography } from '@mui/material'
import type { Control, FieldValues, Path } from 'react-hook-form'
import { PasswordField } from '../../components/form'
import { passwordHint } from '../../lib/validation'

/** "Yeni şifre" ve "Yeni şifre (tekrar)" alanları; şifre kuralları altında yazılır. */
export function NewPasswordFields<T extends FieldValues & { newPassword: string; confirmPassword: string }>({
  control,
  autoFocus,
}: {
  control: Control<T>
  autoFocus?: boolean
}) {
  return (
    <>
      <PasswordField
        control={control}
        name={'newPassword' as Path<T>}
        label="Yeni şifre"
        autoComplete="new-password"
        autoFocus={autoFocus}
        required
        helperText={passwordHint}
      />
      <PasswordField control={control} name={'confirmPassword' as Path<T>} label="Yeni şifre (tekrar)" autoComplete="new-password" required />
      <Typography variant="caption" color="text.secondary">
        Başka sitelerde kullandığınız bir şifreyi kullanmayın.
      </Typography>
    </>
  )
}
