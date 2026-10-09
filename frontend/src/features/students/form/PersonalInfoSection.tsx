import { Grid } from '@mui/material'
import { useFormContext } from 'react-hook-form'
import { GenderValues } from '../../../api/types.gen'
import { FormDateField, FormSelect, FormTextField } from '../../../components/form'
import { addYears, todayIso } from '../../../lib/format'
import { genderLabels } from '../../../lib/labels'
import type { StudentSections } from './schema'

const genderOptions = GenderValues.map((value) => ({ value, label: genderLabels[value] }))

/** Kimlik bilgileri: ad, soyad, TC kimlik no, doğum tarihi/yeri, cinsiyet, uyruk. */
export function PersonalInfoSection() {
  const { control } = useFormContext<StudentSections>()
  const today = todayIso()

  return (
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormTextField control={control} name="personal.firstName" label="Ad" autoComplete="given-name" required />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormTextField control={control} name="personal.lastName" label="Soyad" autoComplete="family-name" required />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormTextField
          control={control}
          name="personal.nationalId"
          label="TC kimlik no"
          required
          autoComplete="off"
          slotProps={{ htmlInput: { inputMode: 'numeric', maxLength: 11 } }}
          helperText="11 haneli; yabancı uyruklular için 99 ile başlayan yabancı kimlik numarası"
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormDateField
          control={control}
          name="personal.birthDate"
          label="Doğum tarihi"
          required
          min={addYears(today, -100)}
          max={addYears(today, -15)}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <FormTextField control={control} name="personal.birthPlace" label="Doğum yeri" />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <FormSelect control={control} name="personal.gender" label="Cinsiyet" options={genderOptions} required />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <FormTextField
          control={control}
          name="personal.nationality"
          label="Uyruk"
          required
          helperText="Ülke kodu (ör. TR)"
          slotProps={{ htmlInput: { maxLength: 2, style: { textTransform: 'uppercase' } } }}
        />
      </Grid>
    </Grid>
  )
}
