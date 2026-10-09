import AddIcon from '@mui/icons-material/Add'
import DeleteOutline from '@mui/icons-material/DeleteOutlineOutlined'
import { Alert, Box, Button, Grid, IconButton, Paper, Stack, Tooltip, Typography } from '@mui/material'
import { useFieldArray, useFormContext } from 'react-hook-form'
import { GuardianRelationshipValues } from '../../../api/types.gen'
import { FormCheckbox, FormSelect, FormTextField } from '../../../components/form'
import { guardianRelationshipLabels } from '../../../lib/labels'
import { emptyGuardian, MAX_GUARDIANS, type StudentSections } from './schema'

const relationshipOptions = GuardianRelationshipValues.map((value) => ({ value, label: guardianRelationshipLabels[value] }))

/** İletişim (telefon, adres) ve veli / yakın bilgileri (1-4 kişi). */
export function ContactInfoSection() {
  const {
    control,
    formState: { errors },
  } = useFormContext<StudentSections>()
  const guardians = useFieldArray({ control, name: 'contact.guardians' })
  const guardiansError = errors.contact?.guardians?.message ?? errors.contact?.guardians?.root?.message

  return (
    <Stack spacing={3}>
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6 }}>
          <FormTextField
            control={control}
            name="contact.phone"
            label="Cep telefonu"
            type="tel"
            autoComplete="tel"
            required
            placeholder="0532 123 45 67"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6 }} />
        <Grid size={{ xs: 12, sm: 4 }}>
          <FormTextField control={control} name="contact.address.city" label="İl" autoComplete="address-level1" />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <FormTextField control={control} name="contact.address.district" label="İlçe" autoComplete="address-level2" />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <FormTextField
            control={control}
            name="contact.address.postalCode"
            label="Posta kodu"
            autoComplete="postal-code"
            slotProps={{ htmlInput: { inputMode: 'numeric', maxLength: 5 } }}
          />
        </Grid>
        <Grid size={12}>
          <FormTextField control={control} name="contact.address.addressLine" label="Açık adres" multiline minRows={2} autoComplete="street-address" />
        </Grid>
      </Grid>

      <Box>
        <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>
          Veli / yakın bilgileri
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Acil durumda ulaşılacak en az bir kişi. Anne/baba dışında vasi, kardeş veya eş de olabilir.
        </Typography>
        {guardiansError && (
          <Alert severity="error" sx={{ mb: 2 }}>
            {guardiansError}
          </Alert>
        )}
        <Stack spacing={2}>
          {guardians.fields.map((field, index) => (
            <Paper key={field.id} variant="outlined" sx={{ p: 2 }}>
              <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1.5 }}>
                <Typography variant="subtitle2">{index + 1}. kişi</Typography>
                <Tooltip title={guardians.fields.length <= 1 ? 'En az bir kişi gerekli' : 'Bu kişiyi kaldır'}>
                  <span>
                    <IconButton
                      aria-label={`${index + 1}. kişiyi kaldır`}
                      size="small"
                      onClick={() => guardians.remove(index)}
                      disabled={guardians.fields.length <= 1}
                    >
                      <DeleteOutline fontSize="small" />
                    </IconButton>
                  </span>
                </Tooltip>
              </Stack>
              <Grid container spacing={2}>
                <Grid size={{ xs: 12, sm: 4 }}>
                  <FormSelect control={control} name={`contact.guardians.${index}.relationship`} label="Yakınlık" options={relationshipOptions} required />
                </Grid>
                <Grid size={{ xs: 12, sm: 8 }}>
                  <FormTextField control={control} name={`contact.guardians.${index}.fullName`} label="Ad soyad" required />
                </Grid>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <FormTextField control={control} name={`contact.guardians.${index}.phone`} label="Telefon" type="tel" required />
                </Grid>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <FormTextField control={control} name={`contact.guardians.${index}.email`} label="E-posta" type="email" />
                </Grid>
                <Grid size={12}>
                  <FormCheckbox control={control} name={`contact.guardians.${index}.isEmergencyContact`} label="Acil durumda ilk aranacak kişi" />
                </Grid>
              </Grid>
            </Paper>
          ))}
        </Stack>
        <Button
          startIcon={<AddIcon />}
          onClick={() => guardians.append(emptyGuardian())}
          disabled={guardians.fields.length >= MAX_GUARDIANS}
          sx={{ mt: 2 }}
        >
          Veli / yakın ekle
        </Button>
      </Box>
    </Stack>
  )
}
