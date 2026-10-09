import { zodResolver } from '@hookform/resolvers/zod'
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack } from '@mui/material'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { usersApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { FormSelect, FormTextField } from '../../components/form'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { useNotify } from '../../components/notify'
import { roleLabels, Roles } from '../../lib/labels'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules } from '../../lib/validation'

const schema = z.object({
  email: rules.email(),
  fullName: rules.personName('Ad soyad', 200),
  role: rules.choice('Rol'),
})
type Values = z.infer<typeof schema>

const roleOptions = [Roles.SchoolOfficial, Roles.Admin].map((role) => ({ value: role, label: roleLabels[role] }))

/** Admin veya Okul Yetkilisi hesabı açar. Kişiye şifresini kendisinin belirleyeceği davet bağlantısı gider. */
export function CreateStaffDialog({ onClose }: { onClose: () => void }) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '', fullName: '', role: Roles.SchoolOfficial } })
  const mutation = useMutation({
    mutationFn: (values: Values) => usersApi.createStaff({ email: values.email.trim(), fullName: values.fullName.trim(), role: values.role }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.users.all })
      notify.success('Hesap açıldı; davet bağlantısı e-postayla gönderildi.')
      onClose()
    },
    onError: (error) => setUnmapped(applyServerErrors(error, form.setError, form.getValues)),
  })

  return (
    <Dialog open onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Yeni personel hesabı</DialogTitle>
      <form noValidate onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <FormTextField control={form.control} name="email" label="E-posta" type="email" required autoFocus />
            <FormTextField control={form.control} name="fullName" label="Ad soyad" required />
            <FormSelect
              control={form.control}
              name="role"
              label="Rol"
              options={roleOptions}
              required
              helperText="Admin: tüm yetkiler. Okul Yetkilisi: öğrenci işleri (kullanıcı ve sistem ayarları hariç)."
            />
            <Alert severity="info">
              Danışman hesapları Danışmanlar sayfasından, öğrenci hesapları Öğrenciler sayfasından açılır. Şifre kimseye gösterilmez; kişi davet
              bağlantısıyla kendisi belirler.
            </Alert>
            <MutationErrorAlert error={mutation.error} unmapped={unmapped} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={mutation.isPending}>
            Vazgeç
          </Button>
          <Button type="submit" variant="contained" loading={mutation.isPending}>
            Hesabı aç
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
