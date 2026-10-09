import { Grid } from '@mui/material'
import { useEffect, useMemo } from 'react'
import { useFormContext, useWatch } from 'react-hook-form'
import type { DepartmentRef } from '../../../api/types.gen'
import { FormDateField, FormSelect, FormTextField, type SelectOption } from '../../../components/form'
import { addYears, todayIso } from '../../../lib/format'
import { classYearOptions } from '../../../lib/labels'
import { useFaculties } from '../../organization/useFaculties'
import type { StudentSections } from './schema'

/**
 * Okul bilgileri: öğrenci no, fakülte → bölüm, sınıf, kayıt tarihi. Fakülte değişince bölüm listesi o fakülteyle sınırlanır.
 * currentDepartment: düzenlenen kaydın bölümü sonradan kapatılmışsa listede yine görünsün.
 */
export function SchoolInfoSection({ currentDepartment }: { currentDepartment?: DepartmentRef }) {
  const { control, setValue, getValues } = useFormContext<StudentSections>()
  const faculties = useFaculties()
  const facultyId = useWatch({ control, name: 'school.facultyId' })

  const facultyOptions = useMemo<SelectOption[]>(() => {
    const options = (faculties.data ?? []).map((faculty) => ({ value: faculty.id, label: faculty.name }))
    if (currentDepartment && !options.some((option) => option.value === currentDepartment.facultyId)) {
      options.push({ value: currentDepartment.facultyId, label: `${currentDepartment.facultyName} (kayda kapalı)` })
    }
    return options
  }, [faculties.data, currentDepartment])

  const departmentOptions = useMemo<SelectOption[]>(() => {
    const faculty = faculties.data?.find((f) => f.id === facultyId)
    const options = (faculty?.departments ?? []).map((department) => ({ value: department.id, label: `${department.name} (${department.code})` }))
    if (currentDepartment && currentDepartment.facultyId === facultyId && !options.some((option) => option.value === currentDepartment.id)) {
      options.push({ value: currentDepartment.id, label: `${currentDepartment.name} (kayda kapalı)` })
    }
    return options
  }, [faculties.data, facultyId, currentDepartment])

  // Fakülte değişince başka fakülteye ait bölüm seçili kalmasın
  useEffect(() => {
    const departmentId = getValues('school.departmentId')
    if (departmentId && faculties.data && !departmentOptions.some((option) => option.value === departmentId)) {
      setValue('school.departmentId', '', { shouldDirty: true })
    }
  }, [departmentOptions, faculties.data, getValues, setValue])

  const today = todayIso()

  return (
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormTextField control={control} name="school.studentNumber" label="Öğrenci no" required autoComplete="off" />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormDateField control={control} name="school.enrollmentDate" label="Kayıt tarihi" required min="1950-01-01" max={addYears(today, 1)} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormSelect
          control={control}
          name="school.facultyId"
          label="Fakülte"
          options={facultyOptions}
          required
          disabled={faculties.isPending}
          helperText={faculties.isError ? 'Fakülte listesi yüklenemedi; sayfayı yenileyin.' : undefined}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormSelect
          control={control}
          name="school.departmentId"
          label="Bölüm"
          options={departmentOptions}
          required
          disabled={!facultyId}
          helperText={!facultyId ? 'Önce fakülte seçin.' : undefined}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <FormSelect control={control} name="school.classYear" label="Sınıf" options={classYearOptions} required />
      </Grid>
    </Grid>
  )
}
