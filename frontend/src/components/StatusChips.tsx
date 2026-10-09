import { Chip, type ChipProps } from '@mui/material'
import type { AcademicStatus, ImportRowAction, ImportRowOutcome, ImportStatus, RegistrationStatus } from '../api/types.gen'
import {
  academicStatusLabels,
  importRowActionLabels,
  importRowOutcomeLabels,
  importStatusLabels,
  registrationStatusLabels,
} from '../lib/labels'

type Color = ChipProps['color']

const registrationColors: Record<RegistrationStatus, Color> = {
  PendingApproval: 'warning',
  Approved: 'success',
  Rejected: 'error',
}

const academicColors: Record<AcademicStatus, Color> = {
  Active: 'primary',
  Frozen: 'warning',
  Graduated: 'secondary',
  Withdrawn: 'default',
}

const importColors: Record<ImportStatus, Color> = {
  Pending: 'info',
  Ready: 'primary',
  Committing: 'info',
  Completed: 'success',
  Failed: 'error',
  Cancelled: 'default',
  Expired: 'default',
}

const rowActionColors: Record<ImportRowAction, Color> = {
  Create: 'success',
  Update: 'primary',
  Unchanged: 'default',
  PendingRegistration: 'warning',
  Conflict: 'error',
  Invalid: 'error',
  Ignored: 'default',
}

const rowOutcomeColors: Record<ImportRowOutcome, Color> = {
  NotApplied: 'default',
  Applied: 'success',
  Skipped: 'default',
  Failed: 'error',
}

export const RegistrationStatusChip = ({ status }: { status: RegistrationStatus }) => (
  <Chip label={registrationStatusLabels[status]} color={registrationColors[status]} variant="outlined" />
)

export const AcademicStatusChip = ({ status }: { status: AcademicStatus }) => (
  <Chip label={academicStatusLabels[status]} color={academicColors[status]} variant="outlined" />
)

export const ImportStatusChip = ({ status }: { status: ImportStatus }) => (
  <Chip label={importStatusLabels[status]} color={importColors[status]} />
)

export const ImportRowActionChip = ({ action }: { action: ImportRowAction }) => (
  <Chip label={importRowActionLabels[action]} color={rowActionColors[action]} variant="outlined" />
)

export const ImportRowOutcomeChip = ({ outcome }: { outcome: ImportRowOutcome }) => (
  <Chip label={importRowOutcomeLabels[outcome]} color={rowOutcomeColors[outcome]} variant="outlined" />
)

export const ActiveChip = ({ active }: { active: boolean }) => (
  <Chip label={active ? 'Aktif' : 'Pasif'} color={active ? 'success' : 'default'} variant="outlined" />
)
