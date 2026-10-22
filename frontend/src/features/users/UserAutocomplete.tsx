import { Autocomplete, Box, TextField, Typography } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { usersApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import type { UserListItemDto } from '../../api/types.gen'
import { useDebouncedValue } from '../../lib/hooks'
import { roleLabels } from '../../lib/labels'

/** Seçili kullanıcı: listeden seçilince tüm bilgiler, başka sayfadan gelince yalnızca kimlik ve ad bulunur. */
export type UserRef = Pick<UserListItemDto, 'id' | 'fullName'> & Partial<UserListItemDto>

interface Props {
  value: UserRef | null
  onChange: (user: UserRef | null) => void
  label?: string
}

/** Kullanıcı seçimi (yalnızca Admin): ad soyad veya e-postaya göre sunucuda arar. */
export function UserAutocomplete({ value, onChange, label = 'Kullanıcı' }: Props) {
  const [input, setInput] = useState('')
  const search = useDebouncedValue(input.trim(), 300)
  const filter = { search: search || undefined, pageSize: 20 }
  const users = useQuery({ queryKey: queryKeys.users.list(filter), queryFn: () => usersApi.list(filter) })

  return (
    <Autocomplete<UserRef>
      options={users.data?.items ?? []}
      value={value}
      onChange={(_, user) => onChange(user)}
      inputValue={input}
      onInputChange={(_, text) => setInput(text)}
      filterOptions={(list) => list}
      getOptionLabel={(user) => user.fullName}
      isOptionEqualToValue={(a, b) => a.id === b.id}
      loading={users.isFetching}
      noOptionsText="Kullanıcı bulunamadı"
      loadingText="Yükleniyor…"
      renderOption={(props, user) => {
        const { key, ...rest } = props
        return (
          <Box component="li" key={key} {...rest}>
            <Box>
              <Typography variant="body2">{user.fullName}</Typography>
              <Typography variant="caption" color="text.secondary">
                {user.email} · {(user.roles ?? []).map((role) => roleLabels[role] ?? role).join(', ')}
              </Typography>
            </Box>
          </Box>
        )
      }}
      renderInput={(params) => <TextField {...params} label={label} placeholder="Ad veya e-posta" />}
    />
  )
}
