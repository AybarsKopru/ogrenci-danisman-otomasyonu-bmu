import { Alert, Box, Button, Stack, TextField } from '@mui/material'
import type { ReactNode } from 'react'
import { FormProvider, useFormContext, type FieldValues, type UseFormReturn } from 'react-hook-form'
import { FormTextField } from '../../../components/form'
import { MutationErrorAlert } from '../../../components/MutationErrorAlert'
import { SectionCard } from '../../../components/SectionCard'
import type { DepartmentRef } from '../../../api/types.gen'
import { ContactInfoSection } from './ContactInfoSection'
import { PersonalInfoSection } from './PersonalInfoSection'
import { SchoolInfoSection } from './SchoolInfoSection'

interface Props<T extends FieldValues> {
  form: UseFormReturn<T>
  mode: 'create' | 'edit'
  /** Düzenlemede e-posta değiştirilemez, yalnızca gösterilir */
  email?: string
  currentDepartment?: DepartmentRef
  error: unknown
  unmapped: string[]
  saving: boolean
  onSubmit: () => void
  onCancel: () => void
  onReload?: () => void
  notice?: ReactNode
}

/** Öğrenci İşleri'nin öğrenci ekleme ve düzenleme formu (tüm alanlar). */
export function StudentForm<T extends FieldValues>({
  form,
  mode,
  email,
  currentDepartment,
  error,
  unmapped,
  saving,
  onSubmit,
  onCancel,
  onReload,
  notice,
}: Props<T>) {
  return (
    <FormProvider {...form}>
      <Box
        component="form"
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
      >
        <Stack spacing={2}>
          {notice}
          <SectionCard title="Hesap">
            {mode === 'create' ? (
              <Stack spacing={1.5}>
                <EmailField />
                <Alert severity="info">Kayıt açılınca öğrenciye şifresini kendisinin belirleyeceği bir bağlantı e-postalanır.</Alert>
              </Stack>
            ) : (
              <TextField label="E-posta" value={email ?? ''} disabled helperText="Giriş e-postası bu ekrandan değiştirilemez." />
            )}
          </SectionCard>
          <SectionCard title="Kimlik bilgileri">
            <PersonalInfoSection />
          </SectionCard>
          <SectionCard title="Okul bilgileri">
            <SchoolInfoSection currentDepartment={currentDepartment} />
          </SectionCard>
          <SectionCard title="İletişim ve veli bilgileri">
            <ContactInfoSection />
          </SectionCard>
          <MutationErrorAlert error={error} unmapped={unmapped} onReload={onReload} />
          <Stack direction="row" spacing={1} sx={{ justifyContent: 'flex-end' }}>
            <Button onClick={onCancel} disabled={saving}>
              Vazgeç
            </Button>
            <Button type="submit" variant="contained" loading={saving}>
              {mode === 'create' ? 'Öğrenciyi ekle' : 'Değişiklikleri kaydet'}
            </Button>
          </Stack>
        </Stack>
      </Box>
    </FormProvider>
  )
}

function EmailField() {
  const { control } = useFormContext<{ email: string }>()
  return (
    <FormTextField
      control={control}
      name="email"
      label="E-posta"
      type="email"
      required
      helperText="Öğrencinin giriş için kullanacağı adres (tercihen okul e-postası)."
    />
  )
}
