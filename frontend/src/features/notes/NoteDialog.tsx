import { zodResolver } from '@hookform/resolvers/zod'
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Grid, Stack } from '@mui/material'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { notesApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { NoteTypeValues, type NoteDto, type NoteType } from '../../api/types.gen'
import { FormDateField, FormSelect, FormTextField } from '../../components/form'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { useNotify } from '../../components/notify'
import { addYears, todayIso } from '../../lib/format'
import { noteTypeLabels } from '../../lib/labels'
import { applyServerErrors } from '../../lib/serverErrors'
import { rules } from '../../lib/validation'

export const NOTE_SUBJECT_MAX = 200
export const NOTE_CONTENT_MAX = 5000

const schema = z
  .object({
    type: rules.choice('Not türü'),
    meetingDate: z.string(),
    subject: rules.text('Konu', NOTE_SUBJECT_MAX),
    content: rules.text('Not', NOTE_CONTENT_MAX),
  })
  .refine((values) => values.type === 'General' || values.meetingDate !== '', {
    message: 'Görüşme notlarında görüşme tarihi zorunludur.',
    path: ['meetingDate'],
  })
type Values = z.infer<typeof schema>

const typeOptions = NoteTypeValues.map((value) => ({ value, label: noteTypeLabels[value] }))

interface Props {
  studentId: string
  /** Düzenlenecek not; yoksa yeni not eklenir */
  note?: NoteDto
  onClose: () => void
}

/** Not ekleme / düzenleme. Konu ve içerik veritabanında şifreli saklanır. */
export function NoteDialog({ studentId, note, onClose }: Props) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [unmapped, setUnmapped] = useState<string[]>([])
  const today = todayIso()

  const { control, handleSubmit, setError, getValues, formState } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: note
      ? { type: note.type, meetingDate: note.meetingDate ?? '', subject: note.subject, content: note.content }
      : { type: 'Meeting', meetingDate: today, subject: '', content: '' },
  })
  const type = useWatch({ control, name: 'type' })
  const content = useWatch({ control, name: 'content' })

  const mutation = useMutation({
    mutationFn: (values: Values) => {
      const body = {
        type: values.type as NoteType,
        meetingDate: values.meetingDate || null,
        subject: values.subject.trim(),
        content: values.content.trim(),
      }
      return note ? notesApi.update(studentId, note.id, { ...body, version: note.version }) : notesApi.create(studentId, body)
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.notes.all(studentId) })
      notify.success(note ? 'Not güncellendi.' : 'Not eklendi.')
      onClose()
    },
    onError: (error) => setUnmapped(applyServerErrors(error, setError, getValues)),
  })

  const reload = () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.notes.all(studentId) })
    onClose()
  }

  const close = () => {
    if (mutation.isPending) return
    if (formState.isDirty && !window.confirm('Kaydedilmemiş değişiklikler kaybolacak. Kapatılsın mı?')) return
    onClose()
  }

  return (
    <Dialog open onClose={close} maxWidth="md" fullWidth>
      <DialogTitle>{note ? 'Notu düzenle' : 'Yeni not'}</DialogTitle>
      <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))}>
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 6 }}>
                <FormSelect control={control} name="type" label="Not türü" options={typeOptions} required />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <FormDateField
                  control={control}
                  name="meetingDate"
                  label="Görüşme tarihi"
                  required={type !== 'General'}
                  min={addYears(today, -10)}
                  max={today}
                  helperText={type === 'General' ? 'Genel notlarda isteğe bağlı' : undefined}
                />
              </Grid>
            </Grid>
            <FormTextField control={control} name="subject" label="Konu" required slotProps={{ htmlInput: { maxLength: NOTE_SUBJECT_MAX } }} />
            <FormTextField
              control={control}
              name="content"
              label="Not"
              required
              multiline
              minRows={6}
              maxRows={16}
              slotProps={{ htmlInput: { maxLength: NOTE_CONTENT_MAX } }}
              helperText={`${content.length}/${NOTE_CONTENT_MAX}`}
            />
            <MutationErrorAlert error={mutation.error} unmapped={unmapped} onReload={reload} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={close} disabled={mutation.isPending}>
            Vazgeç
          </Button>
          <Button type="submit" variant="contained" loading={mutation.isPending}>
            Kaydet
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
