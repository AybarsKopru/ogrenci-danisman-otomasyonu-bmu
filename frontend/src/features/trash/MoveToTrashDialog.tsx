import DeleteOutlineOutlined from '@mui/icons-material/DeleteOutlineOutlined'
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, Stack, TextField } from '@mui/material'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { queryKeys } from '../../api/queryKeys'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { useNotify } from '../../components/notify'

const MAX_REASON = 500

interface Props {
  /** Silinecek kaydın adı (başlıkta ve bildirimde) */
  name: string
  description: ReactNode
  onSubmit: (reason: string) => Promise<void>
  onClose: () => void
  /** Silme başarılı olunca (ör. listeye dön) */
  onDeleted?: () => void
  /** Eşzamanlı düzenleme çakışmasında kaydın güncel halini yükler */
  onReload?: () => void
}

/**
 * Öğrenci veya danışmanı çöp kutusuna taşıma (yalnızca Admin). Gerekçe zorunludur ve log'a yazılır.
 * Kayıt kalıcı olarak silinmez; Çöp kutusu sayfasından geri alınabilir.
 */
export function MoveToTrashDialog({ name, description, onSubmit, onClose, onDeleted, onReload }: Props) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [reason, setReason] = useState('')
  const [touched, setTouched] = useState(false)
  const trimmed = reason.trim()
  const reasonError =
    trimmed.length < 10 ? 'Gerekçe en az 10 karakter olmalı.' : trimmed.length > MAX_REASON ? `Gerekçe en fazla ${MAX_REASON} karakter olabilir.` : null

  const mutation = useMutation({
    mutationFn: () => onSubmit(trimmed),
    onSuccess: () => {
      for (const queryKey of [queryKeys.students.all, queryKeys.advisors.all, queryKeys.trash.all, queryKeys.admin.dashboard]) {
        void queryClient.invalidateQueries({ queryKey })
      }
      notify.success(`${name} çöp kutusuna taşındı. Gerekirse Çöp kutusu sayfasından geri alabilirsiniz.`)
      onClose()
      onDeleted?.()
    },
  })

  return (
    <Dialog open onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{name} silinsin mi?</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          <DialogContentText component="div">{description}</DialogContentText>
          <TextField
            label="Silme gerekçesi"
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            onBlur={() => setTouched(true)}
            multiline
            minRows={2}
            required
            autoFocus
            error={touched && !!reasonError}
            helperText={touched && reasonError ? reasonError : `${trimmed.length}/${MAX_REASON} — Log kayıtlarına yazılır.`}
          />
          <MutationErrorAlert error={mutation.error} onReload={onReload} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button
          variant="contained"
          color="error"
          startIcon={<DeleteOutlineOutlined />}
          loading={mutation.isPending}
          onClick={() => {
            setTouched(true)
            if (!reasonError) mutation.mutate()
          }}
        >
          Çöp kutusuna taşı
        </Button>
      </DialogActions>
    </Dialog>
  )
}
