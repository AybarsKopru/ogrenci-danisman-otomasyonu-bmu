import { Autocomplete, Box, TextField, Typography } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { advisorsApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { AdvisorListItemDto } from '../../api/types.gen'
import { useDebouncedValue } from '../../lib/hooks'

interface Props {
  value: AdvisorListItemDto | null
  onChange: (advisor: AdvisorListItemDto | null) => void
  label?: string
  /** Listede gösterilmeyecek danışman (ör. öğrencinin şu anki danışmanı) */
  excludeId?: string
  error?: string
  helperText?: string
  autoFocus?: boolean
}

/** Danışman seçimi: ada, soyada veya e-postaya göre sunucuda arar; her danışmanın bölümü ve öğrenci sayısı görünür. */
export function AdvisorAutocomplete({ value, onChange, label = 'Danışman', excludeId, error, helperText, autoFocus }: Props) {
  const [input, setInput] = useState('')
  const search = useDebouncedValue(input.trim(), 300)
  const filter = { search: search || undefined, pageSize: 20 }
  const advisors = useQuery({ queryKey: queryKeys.advisors.list(filter), queryFn: () => advisorsApi.list(filter) })
  const options = (advisors.data?.items ?? []).filter((advisor) => advisor.id !== excludeId)

  return (
    <Autocomplete
      options={options}
      value={value}
      onChange={(_, advisor) => onChange(advisor)}
      inputValue={input}
      onInputChange={(_, text) => setInput(text)}
      filterOptions={(list) => list}
      getOptionLabel={(advisor) => advisor.fullName}
      isOptionEqualToValue={(a, b) => a.id === b.id}
      getOptionDisabled={(advisor) => !advisor.isActive}
      loading={advisors.isFetching}
      noOptionsText="Danışman bulunamadı"
      loadingText="Yükleniyor…"
      renderOption={(props, advisor) => {
        const { key, ...rest } = props
        return (
          <Box component="li" key={key} {...rest}>
            <Box>
              <Typography variant="body2">{advisor.fullName}</Typography>
              <Typography variant="caption" color="text.secondary">
                {advisor.department.name} · {advisor.activeStudentCount} öğrenci{advisor.isActive ? '' : ' · hesap pasif'}
              </Typography>
            </Box>
          </Box>
        )
      }}
      renderInput={(params) => (
        <TextField {...params} label={label} error={!!error} helperText={error ?? helperText} autoFocus={autoFocus} />
      )}
    />
  )
}
