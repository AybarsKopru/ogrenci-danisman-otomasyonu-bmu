import CheckCircleOutline from '@mui/icons-material/CheckCircleOutlineOutlined'
import HighlightOff from '@mui/icons-material/HighlightOffOutlined'
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  MenuItem,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { studentsApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { AcademicStatusValues, type AcademicStatus, type AdvisorListItemDto, type StudentDetailDto } from '../../api/types.gen'
import { ErrorAlert } from '../../components/ErrorAlert'
import { MutationErrorAlert } from '../../components/MutationErrorAlert'
import { PageLoader } from '../../components/PageLoader'
import { useNotify } from '../../components/notify'
import { academicStatusLabels } from '../../lib/labels'
import { AdvisorAutocomplete } from '../advisors/AdvisorAutocomplete'

interface DialogProps {
  student: StudentDetailDto
  open: boolean
  onClose: () => void
}

/** Öğrenci kaydı değişince detay önbelleğini günceller, listeleri ve paneli yeniler. */
function useStudentUpdated() {
  const queryClient = useQueryClient()
  return (updated?: StudentDetailDto) => {
    if (updated) queryClient.setQueryData(queryKeys.students.detail(updated.id), updated)
    void queryClient.invalidateQueries({ queryKey: queryKeys.students.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.advisors.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.admin.dashboard })
  }
}

function useReload(studentId: string, onClose: () => void) {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.students.detail(studentId) })
    onClose()
  }
}

export function ApproveDialog({ student, open, onClose }: DialogProps) {
  const notify = useNotify()
  const updated = useStudentUpdated()
  const reload = useReload(student.id, onClose)
  const [advisor, setAdvisor] = useState<AdvisorListItemDto | null>(null)
  const mutation = useMutation({
    mutationFn: () => studentsApi.approve(student.id, { advisorId: advisor?.id ?? null, version: student.version }),
    onSuccess: (result) => {
      updated(result)
      notify.success(advisor ? `Kayıt onaylandı ve ${advisor.fullName} danışman olarak atandı.` : 'Kayıt onaylandı.')
      onClose()
    },
  })

  return (
    <Dialog open={open} onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Kaydı onayla</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          <DialogContentText>
            Onaydan sonra öğrencinin kimlik ve okul bilgileri kilitlenir; bu bilgileri yalnızca Öğrenci İşleri değiştirebilir. Onaylamadan önce
            bilgileri okul kaydıyla karşılaştırmanız önerilir.
          </DialogContentText>
          <AdvisorAutocomplete value={advisor} onChange={setAdvisor} label="Danışman (isteğe bağlı)" helperText="Şimdi atamazsanız daha sonra da atayabilirsiniz." />
          <MutationErrorAlert error={mutation.error} onReload={reload} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button variant="contained" color="success" loading={mutation.isPending} onClick={() => mutation.mutate()}>
          Onayla
        </Button>
      </DialogActions>
    </Dialog>
  )
}

export function RejectDialog({ student, open, onClose }: DialogProps) {
  const notify = useNotify()
  const updated = useStudentUpdated()
  const reload = useReload(student.id, onClose)
  const [reason, setReason] = useState('')
  const [touched, setTouched] = useState(false)
  const trimmed = reason.trim()
  const reasonError = trimmed.length < 10 ? 'Gerekçe en az 10 karakter olmalı.' : trimmed.length > 500 ? 'Gerekçe en fazla 500 karakter olabilir.' : null

  const mutation = useMutation({
    mutationFn: () => studentsApi.reject(student.id, { reason: trimmed, version: student.version }),
    onSuccess: (result) => {
      updated(result)
      notify.success('Kayıt reddedildi; öğrenciye gerekçeyle birlikte e-posta gönderildi.')
      onClose()
    },
  })

  return (
    <Dialog open={open} onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Kaydı reddet</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          <DialogContentText>
            Öğrenciye gerekçeyle birlikte e-posta gönderilir. Öğrenci bilgilerini düzeltip kaydını yeniden onaya gönderebilir.
          </DialogContentText>
          <TextField
            label="Ret gerekçesi"
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            onBlur={() => setTouched(true)}
            multiline
            minRows={3}
            required
            autoFocus
            error={touched && !!reasonError}
            helperText={touched && reasonError ? reasonError : `${trimmed.length}/500 — Öğrenci bu metni görecek; ne düzeltmesi gerektiğini açıkça yazın.`}
          />
          <MutationErrorAlert error={mutation.error} onReload={reload} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button
          variant="contained"
          color="error"
          loading={mutation.isPending}
          onClick={() => {
            setTouched(true)
            if (!reasonError) mutation.mutate()
          }}
        >
          Reddet
        </Button>
      </DialogActions>
    </Dialog>
  )
}

export function AcademicStatusDialog({ student, open, onClose }: DialogProps) {
  const notify = useNotify()
  const updated = useStudentUpdated()
  const reload = useReload(student.id, onClose)
  const [status, setStatus] = useState<AcademicStatus>(student.academicStatus)
  const endsAdvisorship = (status === 'Graduated' || status === 'Withdrawn') && !!student.currentAdvisor

  const mutation = useMutation({
    mutationFn: () => studentsApi.changeAcademicStatus(student.id, { status, version: student.version }),
    onSuccess: (result) => {
      updated(result)
      notify.success(`Akademik durum "${academicStatusLabels[status]}" olarak güncellendi.`)
      onClose()
    },
  })

  return (
    <Dialog open={open} onClose={mutation.isPending ? undefined : onClose} maxWidth="xs" fullWidth>
      <DialogTitle>Akademik durumu değiştir</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          <TextField select label="Akademik durum" value={status} onChange={(event) => setStatus(event.target.value as AcademicStatus)}>
            {AcademicStatusValues.map((value) => (
              <MenuItem key={value} value={value}>
                {academicStatusLabels[value]}
              </MenuItem>
            ))}
          </TextField>
          {endsAdvisorship && (
            <Alert severity="warning">
              Mezun olan veya ayrılan öğrencinin danışmanlığı sona erer; {student.currentAdvisor?.fullName} öğrenciyi ve notlarını artık göremez.
            </Alert>
          )}
          <MutationErrorAlert error={mutation.error} onReload={reload} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button variant="contained" loading={mutation.isPending} disabled={status === student.academicStatus} onClick={() => mutation.mutate()}>
          Kaydet
        </Button>
      </DialogActions>
    </Dialog>
  )
}

export function AssignAdvisorDialog({ student, open, onClose }: DialogProps) {
  const notify = useNotify()
  const updated = useStudentUpdated()
  const queryClient = useQueryClient()
  const [advisor, setAdvisor] = useState<AdvisorListItemDto | null>(null)
  const [reason, setReason] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const transfer = !!student.currentAdvisor
  const reasonError = transfer && reason.trim().length === 0 ? 'Danışman değiştirirken gerekçe yazmak zorunludur.' : reason.length > 500 ? 'Gerekçe en fazla 500 karakter olabilir.' : null

  const mutation = useMutation({
    mutationFn: () => studentsApi.assignAdvisor(student.id, { advisorId: advisor!.id, reason: reason.trim() || null }),
    onSuccess: (result) => {
      updated()
      void queryClient.invalidateQueries({ queryKey: queryKeys.students.advisorHistory(student.id) })
      notify.success(transfer ? `Öğrenci ${result.fullName} adlı danışmana aktarıldı.` : `${result.fullName} danışman olarak atandı.`)
      onClose()
    },
  })

  return (
    <Dialog open={open} onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{transfer ? 'Danışmanı değiştir (aktar)' : 'Danışman ata'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          {transfer && (
            <Alert severity="info">
              Şu anki danışman: <strong>{student.currentAdvisor?.fullName}</strong>. Aktarmadan sonra notlar yeni danışmana geçer; eski danışman
              öğrenciyi ve notlarını göremez. Atama geçmişte saklanır.
            </Alert>
          )}
          <AdvisorAutocomplete
            value={advisor}
            onChange={setAdvisor}
            label="Yeni danışman"
            excludeId={student.currentAdvisor?.id}
            error={submitted && !advisor ? 'Danışman seçin.' : undefined}
            autoFocus
          />
          <TextField
            label={transfer ? 'Aktarma gerekçesi' : 'Not (isteğe bağlı)'}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            multiline
            minRows={2}
            required={transfer}
            error={submitted && !!reasonError}
            helperText={submitted && reasonError ? reasonError : 'Atama geçmişinde ve log kayıtlarında görünür.'}
          />
          <MutationErrorAlert error={mutation.error} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button
          variant="contained"
          loading={mutation.isPending}
          onClick={() => {
            setSubmitted(true)
            if (advisor && !reasonError) mutation.mutate()
          }}
        >
          {transfer ? 'Aktar' : 'Ata'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

/** Öğrencinin girdiği bilgileri okulun öğrenci bilgi sistemindeki kayıtla karşılaştırır (onay öncesi kontrol). */
export function RegistryMatchDialog({ student, open, onClose }: DialogProps) {
  const match = useQuery({
    queryKey: queryKeys.students.registryMatch(student.id),
    queryFn: () => studentsApi.registryMatch(student.id),
    enabled: open,
    staleTime: 0,
    retry: false,
  })
  const data = match.data

  return (
    <Dialog open={open} onClose={onClose} maxWidth="md" fullWidth>
      <DialogTitle>Okul kaydıyla karşılaştırma</DialogTitle>
      <DialogContent>
        {match.isPending && <PageLoader />}
        {match.isError && <ErrorAlert error={match.error} onRetry={() => void match.refetch()} />}
        {data && (
          <Stack spacing={2}>
            {!data.found ? (
              <Alert severity="warning">{data.message ?? 'Bu öğrenci okul sisteminde bulunamadı.'}</Alert>
            ) : data.allMatch ? (
              <Alert severity="success">Tüm bilgiler okul kaydıyla eşleşiyor.</Alert>
            ) : (
              <Alert severity="warning">Bazı bilgiler okul kaydından farklı. Onaylamadan önce kontrol edin veya kaydı düzeltin.</Alert>
            )}
            {data.fields.length > 0 && (
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Bilgi</TableCell>
                    <TableCell>Öğrencinin girdiği</TableCell>
                    <TableCell>Okul kaydı</TableCell>
                    <TableCell align="center">Durum</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.fields.map((field) => (
                    <TableRow key={field.field} sx={field.matches ? undefined : { bgcolor: 'warning.light', '& td': { color: 'warning.contrastText' } }}>
                      <TableCell>{field.label}</TableCell>
                      <TableCell>{field.studentValue ?? '—'}</TableCell>
                      <TableCell>{field.registryValue ?? '—'}</TableCell>
                      <TableCell align="center">
                        {field.matches ? (
                          <CheckCircleOutline color="success" fontSize="small" titleAccess="Eşleşiyor" />
                        ) : (
                          <HighlightOff fontSize="small" titleAccess="Farklı" />
                        )}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
            <Typography variant="caption" color="text.secondary">
              Kaynak: {data.source}. Bu sorgu log kayıtlarına yazılır.
            </Typography>
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Kapat</Button>
      </DialogActions>
    </Dialog>
  )
}
