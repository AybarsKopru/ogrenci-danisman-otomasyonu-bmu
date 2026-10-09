import { Chip, type ChipProps } from '@mui/material'
import type { AcademicStatus, ImportRowAction, ImportRowOutcome, ImportStatus, RegistrationStatus } from '../api/types.gen'
import { tones, type Tone } from '../app/theme'
import {
  academicStatusLabels,
  importRowActionLabels,
  importRowOutcomeLabels,
  importStatusLabels,
  registrationStatusLabels,
} from '../lib/labels'

/**
 * Açık zeminli, koyu yazılı durum etiketi. Durum yalnız renkle değil, her zaman yazıyla da belirtilir
 * (renk körlüğü ve yazıcı çıktısı için).
 */
export function SoftChip({ tone = 'neutral', sx, ...props }: Omit<ChipProps, 'color' | 'variant'> & { tone?: Tone }) {
  const { bg, fg } = tones[tone]
  return <Chip {...props} sx={[{ bgcolor: bg, color: fg, '& .MuiChip-icon': { color: fg } }, ...(Array.isArray(sx) ? sx : [sx])]} />
}

const registrationTones: Record<RegistrationStatus, Tone> = {
  PendingApproval: 'warning',
  Approved: 'success',
  Rejected: 'error',
}

const academicTones: Record<AcademicStatus, Tone> = {
  Active: 'primary',
  Frozen: 'warning',
  Graduated: 'secondary',
  Withdrawn: 'neutral',
}

const importTones: Record<ImportStatus, Tone> = {
  Pending: 'info',
  Ready: 'primary',
  Committing: 'info',
  Completed: 'success',
  Failed: 'error',
  Cancelled: 'neutral',
  Expired: 'neutral',
}

const rowActionTones: Record<ImportRowAction, Tone> = {
  Create: 'success',
  Update: 'primary',
  Unchanged: 'neutral',
  PendingRegistration: 'warning',
  Conflict: 'error',
  Invalid: 'error',
  Ignored: 'neutral',
}

const rowOutcomeTones: Record<ImportRowOutcome, Tone> = {
  NotApplied: 'neutral',
  Applied: 'success',
  Skipped: 'neutral',
  Failed: 'error',
}

export const RegistrationStatusChip = ({ status }: { status: RegistrationStatus }) => (
  <SoftChip label={registrationStatusLabels[status]} tone={registrationTones[status]} />
)

export const AcademicStatusChip = ({ status }: { status: AcademicStatus }) => (
  <SoftChip label={academicStatusLabels[status]} tone={academicTones[status]} />
)

export const ImportStatusChip = ({ status }: { status: ImportStatus }) => <SoftChip label={importStatusLabels[status]} tone={importTones[status]} />

export const ImportRowActionChip = ({ action }: { action: ImportRowAction }) => (
  <SoftChip label={importRowActionLabels[action]} tone={rowActionTones[action]} />
)

export const ImportRowOutcomeChip = ({ outcome }: { outcome: ImportRowOutcome }) => (
  <SoftChip label={importRowOutcomeLabels[outcome]} tone={rowOutcomeTones[outcome]} />
)

export const ActiveChip = ({ active }: { active: boolean }) => <SoftChip label={active ? 'Aktif' : 'Pasif'} tone={active ? 'success' : 'neutral'} />
