import { useSearchParams } from 'react-router'

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** E-posta bağlantısındaki kullanıcı kimliği ve tek kullanımlık token (?userId=...&token=...). */
export function useEmailLinkParams() {
  const [params] = useSearchParams()
  const userId = params.get('userId') ?? ''
  const token = params.get('token') ?? ''
  return { userId, token, valid: GUID.test(userId) && token.length > 0 }
}
