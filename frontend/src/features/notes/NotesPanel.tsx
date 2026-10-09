import AddIcon from '@mui/icons-material/Add'
import DeleteOutline from '@mui/icons-material/DeleteOutlineOutlined'
import EditOutlined from '@mui/icons-material/EditOutlined'
import LockOutlined from '@mui/icons-material/LockOutlined'
import NotesOutlined from '@mui/icons-material/NotesOutlined'
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  IconButton,
  LinearProgress,
  MenuItem,
  Pagination,
  Stack,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { notesApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { NoteTypeValues, type NoteDto, type NoteType } from '../../api/types.gen'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { EmptyState } from '../../components/StatePages'
import { SoftChip } from '../../components/StatusChips'
import { formatDate, formatDateTime } from '../../lib/format'
import { noteTypeLabels } from '../../lib/labels'
import { NoteDialog } from './NoteDialog'

const PAGE_SIZE = 10

/**
 * Danışman notları. Yalnızca öğrencinin şu anki danışmanı görür; öğrenci aktarılınca notlar yeni danışmana geçer.
 * Notu yalnızca yazan danışman düzenleyebilir/silebilir; silinen not iz olarak saklanır.
 */
export function NotesPanel({ studentId }: { studentId: string }) {
  const notify = useNotify()
  const queryClient = useQueryClient()
  const [page, setPage] = useState(1)
  const [type, setType] = useState<NoteType | ''>('')
  const [editing, setEditing] = useState<NoteDto | 'new' | null>(null)
  const [deleting, setDeleting] = useState<NoteDto | null>(null)

  const query = { page, pageSize: PAGE_SIZE, type: type || undefined }
  const notes = useQuery({
    queryKey: queryKeys.notes.list(studentId, query),
    queryFn: () => notesApi.list(studentId, query),
    placeholderData: keepPreviousData,
  })

  const remove = useMutation({
    mutationFn: (note: NoteDto) => notesApi.remove(studentId, note.id, note.version),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.notes.all(studentId) })
      notify.success('Not silindi.')
      setDeleting(null)
    },
  })

  const data = notes.data
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  return (
    <Stack spacing={2}>
      <Alert severity="info" icon={<LockOutlined />}>
        Notlar şifreli saklanır ve yalnızca öğrencinin şu anki danışmanı tarafından görülebilir. Öğrenci, Öğrenci İşleri ve sistem yöneticisi not
        içeriğini göremez.
      </Alert>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ justifyContent: 'space-between' }}>
        <TextField
          select
          label="Not türü"
          value={type}
          onChange={(event) => {
            setType(event.target.value as NoteType | '')
            setPage(1)
          }}
          sx={{ maxWidth: { sm: 260 } }}
        >
          <MenuItem value="">Tümü</MenuItem>
          {NoteTypeValues.map((value) => (
            <MenuItem key={value} value={value}>
              {noteTypeLabels[value]}
            </MenuItem>
          ))}
        </TextField>
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => setEditing('new')}>
          Yeni not
        </Button>
      </Stack>

      {notes.isFetching && <LinearProgress sx={{ height: 2 }} />}
      {notes.isError && <ErrorAlert error={notes.error} onRetry={() => void notes.refetch()} />}

      {data && data.items.length === 0 && (
        <EmptyState
          icon={<NotesOutlined />}
          title="Henüz not yok"
          description="Görüşmelerinizi ve öğrenciyle ilgili gözlemlerinizi buraya kaydedebilirsiniz."
        />
      )}

      {data?.items.map((note) => (
        <Card key={note.id}>
          <CardContent>
            <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start', justifyContent: 'space-between' }}>
              <Box sx={{ minWidth: 0 }}>
                <Stack direction="row" spacing={1} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap', mb: 0.5 }}>
                  <SoftChip label={noteTypeLabels[note.type]} tone={note.type === 'General' ? 'neutral' : 'primary'} />
                  {note.meetingDate && (
                    <Typography variant="body2" color="text.secondary">
                      {formatDate(note.meetingDate)}
                    </Typography>
                  )}
                </Stack>
                <Typography variant="subtitle1" component="h3" sx={{ fontWeight: 600, overflowWrap: 'anywhere' }}>
                  {note.subject}
                </Typography>
              </Box>
              {note.canEdit ? (
                <Stack direction="row">
                  <Tooltip title="Düzenle">
                    <IconButton aria-label="Notu düzenle" onClick={() => setEditing(note)} size="small">
                      <EditOutlined fontSize="small" />
                    </IconButton>
                  </Tooltip>
                  <Tooltip title="Sil">
                    <IconButton aria-label="Notu sil" onClick={() => setDeleting(note)} size="small">
                      <DeleteOutline fontSize="small" />
                    </IconButton>
                  </Tooltip>
                </Stack>
              ) : (
                <Tooltip title="Bu notu önceki danışman yazdı; yalnızca okuyabilirsiniz.">
                  <SoftChip label="Salt okunur" />
                </Tooltip>
              )}
            </Stack>
            <Typography variant="body2" sx={{ mt: 1.5, whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
              {note.content}
            </Typography>
            <Typography variant="caption" color="text.secondary" component="div" sx={{ mt: 1.5 }}>
              {note.author.fullName} · {formatDateTime(note.createdAt)}
              {note.updatedAt !== note.createdAt && ` · düzenlendi: ${formatDateTime(note.updatedAt)}`}
            </Typography>
          </CardContent>
        </Card>
      ))}

      {data && totalPages > 1 && (
        <Box sx={{ display: 'flex', justifyContent: 'center' }}>
          <Pagination count={totalPages} page={page} onChange={(_, value) => setPage(value)} />
        </Box>
      )}

      {editing && <NoteDialog studentId={studentId} note={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} />}
      <ConfirmDialog
        open={!!deleting}
        title="Not silinsin mi?"
        confirmLabel="Sil"
        confirmColor="error"
        loading={remove.isPending}
        error={remove.error}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onClose={() => {
          setDeleting(null)
          remove.reset()
        }}
      >
        Not listeden kaldırılır. Denetim için kaydı silindi olarak saklanır.
      </ConfirmDialog>
    </Stack>
  )
}
