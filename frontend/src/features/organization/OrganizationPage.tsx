import AccountTreeOutlined from '@mui/icons-material/AccountTreeOutlined'
import AddIcon from '@mui/icons-material/Add'
import EditOutlined from '@mui/icons-material/EditOutlined'
import {
  Button,
  Card,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  FormControlLabel,
  IconButton,
  Stack,
  Switch,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { organizationApi } from '../../api/endpoints'
import { isApiError } from '../../api/http'
import { queryKeys } from '../../api/queryKeys'
import type { DepartmentDto, FacultyDto } from '../../api/types.gen'
import { ErrorAlert } from '../../components/ErrorAlert'
import { useNotify } from '../../components/notify'
import { PageHeader } from '../../components/PageHeader'
import { PageLoader } from '../../components/PageLoader'
import { EmptyState } from '../../components/StatePages'
import { ActiveChip } from '../../components/StatusChips'
import { useFaculties } from './useFaculties'

type DialogState =
  | { kind: 'faculty'; faculty?: FacultyDto }
  | { kind: 'department'; faculty: FacultyDto; department?: DepartmentDto }

/**
 * Fakülte ve bölüm tanımları (yalnızca Admin). Kayıtlar silinmez, pasifleştirilir: pasif bölüm yeni kayıt
 * formlarında görünmez ama mevcut öğrencilerin kaydı korunur.
 */
export default function OrganizationPage() {
  const faculties = useFaculties(true)
  const [dialog, setDialog] = useState<DialogState | null>(null)

  return (
    <>
      <PageHeader
        title="Fakülte ve bölümler"
        subtitle="Pasif bölümler kayıt formlarında görünmez; o bölümdeki öğrencilerin kaydı korunur."
        actions={
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => setDialog({ kind: 'faculty' })}>
            Fakülte ekle
          </Button>
        }
      />
      {faculties.isPending && <PageLoader />}
      {faculties.isError && <ErrorAlert error={faculties.error} onRetry={() => void faculties.refetch()} />}
      {faculties.data?.length === 0 && <EmptyState icon={<AccountTreeOutlined />} title="Henüz fakülte tanımlanmadı" />}
      <Stack spacing={2}>
        {faculties.data?.map((faculty) => (
          <Card key={faculty.id}>
            <Stack direction="row" spacing={1} useFlexGap sx={{ px: 2.5, py: 1.5, alignItems: 'center', flexWrap: 'wrap' }}>
              <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 600 }}>
                {faculty.name}
              </Typography>
              <ActiveChip active={faculty.isActive} />
              <Stack direction="row" spacing={1} sx={{ ml: 'auto' }}>
                <Button size="small" startIcon={<EditOutlined />} onClick={() => setDialog({ kind: 'faculty', faculty })}>
                  Düzenle
                </Button>
                <Button size="small" startIcon={<AddIcon />} onClick={() => setDialog({ kind: 'department', faculty })}>
                  Bölüm ekle
                </Button>
              </Stack>
            </Stack>
            <Divider />
            {faculty.departments.length === 0 ? (
              <Typography variant="body2" color="text.secondary" sx={{ px: 2.5, py: 2 }}>
                Bu fakültede bölüm yok.
              </Typography>
            ) : (
              <Table size="small" aria-label={`${faculty.name} bölümleri`} sx={{ tableLayout: 'fixed' }}>
                <TableHead>
                  <TableRow>
                    <TableCell>Bölüm</TableCell>
                    <TableCell sx={{ width: 140 }}>Kod</TableCell>
                    <TableCell sx={{ width: 140 }}>Durum</TableCell>
                    <TableCell align="right" sx={{ width: 80 }} />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {faculty.departments.map((department) => (
                    <TableRow key={department.id} hover>
                      <TableCell>{department.name}</TableCell>
                      <TableCell sx={{ fontFamily: 'monospace' }}>{department.code}</TableCell>
                      <TableCell>
                        <ActiveChip active={department.isActive} />
                      </TableCell>
                      <TableCell align="right">
                        <Tooltip title="Düzenle">
                          <IconButton
                            size="small"
                            aria-label={`${department.name} düzenle`}
                            onClick={() => setDialog({ kind: 'department', faculty, department })}
                          >
                            <EditOutlined fontSize="small" />
                          </IconButton>
                        </Tooltip>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Card>
        ))}
      </Stack>
      {dialog?.kind === 'faculty' && <FacultyDialog faculty={dialog.faculty} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'department' && <DepartmentDialog faculty={dialog.faculty} department={dialog.department} onClose={() => setDialog(null)} />}
    </>
  )
}

function useSaved(onClose: () => void, message: string) {
  const queryClient = useQueryClient()
  const notify = useNotify()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.allFaculties })
    notify.success(message)
    onClose()
  }
}

const fieldError = (error: unknown, field: string) => (isApiError(error) ? error.fieldErrors[field]?.join(' ') : undefined)

function FacultyDialog({ faculty, onClose }: { faculty?: FacultyDto; onClose: () => void }) {
  const [name, setName] = useState(faculty?.name ?? '')
  const [isActive, setIsActive] = useState(faculty?.isActive ?? true)
  const saved = useSaved(onClose, faculty ? 'Fakülte güncellendi.' : 'Fakülte eklendi.')
  const mutation = useMutation({
    mutationFn: async () => {
      if (faculty) await organizationApi.updateFaculty(faculty.id, { name: name.trim(), isActive })
      else await organizationApi.createFaculty({ name: name.trim() })
    },
    onSuccess: saved,
  })
  const nameError = fieldError(mutation.error, 'name')

  return (
    <Dialog open onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{faculty ? 'Fakülteyi düzenle' : 'Fakülte ekle'}</DialogTitle>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          mutation.mutate()
        }}
      >
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <TextField
              label="Fakülte adı"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
              autoFocus
              error={!!nameError}
              helperText={nameError}
              slotProps={{ htmlInput: { maxLength: 200 } }}
            />
            {faculty && (
              <FormControlLabel
                control={<Switch checked={isActive} onChange={(event) => setIsActive(event.target.checked)} />}
                label={isActive ? 'Aktif' : 'Pasif (yeni kayıtlarda seçilemez)'}
              />
            )}
            {mutation.error && !nameError ? <ErrorAlert error={mutation.error} /> : null}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={mutation.isPending}>
            Vazgeç
          </Button>
          <Button type="submit" variant="contained" loading={mutation.isPending} disabled={!name.trim()}>
            Kaydet
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}

function DepartmentDialog({ faculty, department, onClose }: { faculty: FacultyDto; department?: DepartmentDto; onClose: () => void }) {
  const [name, setName] = useState(department?.name ?? '')
  const [code, setCode] = useState(department?.code ?? '')
  const [isActive, setIsActive] = useState(department?.isActive ?? true)
  const saved = useSaved(onClose, department ? 'Bölüm güncellendi.' : 'Bölüm eklendi.')
  const codeValid = /^[A-Za-z0-9]{2,10}$/.test(code.trim())
  const mutation = useMutation({
    mutationFn: async () => {
      if (department) await organizationApi.updateDepartment(department.id, { name: name.trim(), code: code.trim(), isActive })
      else await organizationApi.createDepartment({ facultyId: faculty.id, name: name.trim(), code: code.trim() })
    },
    onSuccess: saved,
  })
  const nameError = fieldError(mutation.error, 'name')
  const codeError = fieldError(mutation.error, 'code') ?? (code && !codeValid ? '2-10 karakter, yalnızca harf ve rakam.' : undefined)

  return (
    <Dialog open onClose={mutation.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{department ? 'Bölümü düzenle' : `${faculty.name} — bölüm ekle`}</DialogTitle>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          mutation.mutate()
        }}
      >
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <TextField
              label="Bölüm adı"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
              autoFocus
              error={!!nameError}
              helperText={nameError}
              slotProps={{ htmlInput: { maxLength: 200 } }}
            />
            <TextField
              label="Bölüm kodu"
              value={code}
              onChange={(event) => setCode(event.target.value.toUpperCase())}
              required
              error={!!codeError}
              helperText={codeError ?? 'Kısa kod (ör. BLM). Okul sistemindeki bölüm koduyla aynı olmalı.'}
              slotProps={{ htmlInput: { maxLength: 10 } }}
            />
            {department && (
              <FormControlLabel
                control={<Switch checked={isActive} onChange={(event) => setIsActive(event.target.checked)} />}
                label={isActive ? 'Aktif' : 'Pasif (yeni kayıtlarda seçilemez)'}
              />
            )}
            {mutation.error && !nameError && !fieldError(mutation.error, 'code') ? <ErrorAlert error={mutation.error} /> : null}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={mutation.isPending}>
            Vazgeç
          </Button>
          <Button type="submit" variant="contained" loading={mutation.isPending} disabled={!name.trim() || !codeValid}>
            Kaydet
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
