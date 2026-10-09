import Visibility from '@mui/icons-material/Visibility'
import VisibilityOff from '@mui/icons-material/VisibilityOff'
import {
  Checkbox,
  FormControl,
  FormControlLabel,
  FormHelperText,
  IconButton,
  InputAdornment,
  MenuItem,
  TextField,
  type TextFieldProps,
} from '@mui/material'
import { useState, type ReactNode } from 'react'
import { Controller, type Control, type FieldPath, type FieldValues } from 'react-hook-form'

/**
 * React Hook Form'a bağlı MUI form alanları. Hata mesajı alanın altında gösterilir; sunucudan gelen
 * alan hataları da (applyServerErrors) aynı yere yazılır.
 */

type FieldProps<T extends FieldValues> = Omit<TextFieldProps, 'name' | 'value' | 'onChange' | 'onBlur' | 'error'> & {
  name: FieldPath<T>
  control: Control<T>
}

export function FormTextField<T extends FieldValues>({ name, control, helperText, ...props }: FieldProps<T>) {
  return (
    <Controller
      name={name}
      control={control}
      render={({ field: { ref, value, ...field }, fieldState }) => (
        <TextField
          {...props}
          {...field}
          value={value ?? ''}
          inputRef={ref}
          error={!!fieldState.error}
          helperText={fieldState.error?.message ?? helperText}
        />
      )}
    />
  )
}

export interface SelectOption {
  value: string | number
  label: string
}

export function FormSelect<T extends FieldValues>({
  options,
  emptyLabel,
  ...props
}: FieldProps<T> & { options: SelectOption[]; emptyLabel?: string }) {
  return (
    <FormTextField {...props} select>
      {emptyLabel !== undefined && (
        <MenuItem value="">
          <em>{emptyLabel}</em>
        </MenuItem>
      )}
      {options.map((option) => (
        <MenuItem key={option.value} value={String(option.value)}>
          {option.label}
        </MenuItem>
      ))}
    </FormTextField>
  )
}

export function FormDateField<T extends FieldValues>({ min, max, ...props }: FieldProps<T> & { min?: string; max?: string }) {
  return <FormTextField {...props} type="date" slotProps={{ inputLabel: { shrink: true }, htmlInput: { min, max } }} />
}

export function PasswordField<T extends FieldValues>(props: FieldProps<T>) {
  const [visible, setVisible] = useState(false)
  return (
    <FormTextField
      {...props}
      type={visible ? 'text' : 'password'}
      slotProps={{
        input: {
          endAdornment: (
            <InputAdornment position="end">
              <IconButton
                aria-label={visible ? 'Şifreyi gizle' : 'Şifreyi göster'}
                onClick={() => setVisible((v) => !v)}
                onMouseDown={(event) => event.preventDefault()}
                edge="end"
                size="small"
              >
                {visible ? <VisibilityOff fontSize="small" /> : <Visibility fontSize="small" />}
              </IconButton>
            </InputAdornment>
          ),
        },
      }}
    />
  )
}

export function FormCheckbox<T extends FieldValues>({
  name,
  control,
  label,
}: {
  name: FieldPath<T>
  control: Control<T>
  label: ReactNode
}) {
  return (
    <Controller
      name={name}
      control={control}
      render={({ field: { ref, value, onChange, ...field }, fieldState }) => (
        <FormControl error={!!fieldState.error}>
          <FormControlLabel
            control={
              <Checkbox {...field} checked={!!value} onChange={(event) => onChange(event.target.checked)} slotProps={{ input: { ref } }} />
            }
            label={label}
          />
          {fieldState.error && <FormHelperText sx={{ mt: -0.5 }}>{fieldState.error.message}</FormHelperText>}
        </FormControl>
      )}
    />
  )
}
