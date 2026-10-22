import AccountTreeOutlined from '@mui/icons-material/AccountTreeOutlined'
import BadgeOutlined from '@mui/icons-material/BadgeOutlined'
import CloudSyncOutlined from '@mui/icons-material/CloudSyncOutlined'
import DashboardOutlined from '@mui/icons-material/DashboardOutlined'
import DeleteOutlineOutlined from '@mui/icons-material/DeleteOutlineOutlined'
import HistoryOutlined from '@mui/icons-material/HistoryOutlined'
import ManageAccountsOutlined from '@mui/icons-material/ManageAccountsOutlined'
import PersonOutlined from '@mui/icons-material/PersonOutlined'
import SchoolOutlined from '@mui/icons-material/SchoolOutlined'
import SupervisorAccountOutlined from '@mui/icons-material/SupervisorAccountOutlined'
import type { SvgIconComponent } from '@mui/icons-material'
import type { UserInfo } from '../api/types.gen'
import { hasAnyRole, STAFF_ROLES, STUDENT_VIEWER_ROLES } from '../auth/roles'
import { Roles } from '../lib/labels'

export interface NavItem {
  to: string
  label: string
  icon: SvgIconComponent
}

interface NavDefinition extends Omit<NavItem, 'label'> {
  label: string | ((user: UserInfo) => string)
  roles: readonly string[]
}

/**
 * Rol bazlı menü. Menüde görünmemek güvenlik sağlamaz: her sayfa ve her API isteği ayrıca rol kontrolünden geçer.
 */
const definitions: NavDefinition[] = [
  { to: '/panel', label: 'Panel', icon: DashboardOutlined, roles: [Roles.Admin] },
  {
    to: '/ogrenciler',
    label: (user) => (hasAnyRole(user, STAFF_ROLES) ? 'Öğrenciler' : 'Öğrencilerim'),
    icon: SchoolOutlined,
    roles: STUDENT_VIEWER_ROLES,
  },
  { to: '/danismanlar', label: 'Danışmanlar', icon: SupervisorAccountOutlined, roles: STAFF_ROLES },
  { to: '/aktarimlar', label: 'Okul sisteminden aktarım', icon: CloudSyncOutlined, roles: STAFF_ROLES },
  { to: '/kullanicilar', label: 'Kullanıcılar', icon: ManageAccountsOutlined, roles: [Roles.Admin] },
  { to: '/fakulteler', label: 'Fakülte ve bölümler', icon: AccountTreeOutlined, roles: [Roles.Admin] },
  { to: '/loglar', label: 'Log kayıtları', icon: HistoryOutlined, roles: [Roles.Admin] },
  { to: '/cop-kutusu', label: 'Çöp kutusu', icon: DeleteOutlineOutlined, roles: [Roles.Admin] },
  { to: '/profilim', label: 'Profilim', icon: BadgeOutlined, roles: [Roles.Advisor] },
  { to: '/bilgilerim', label: 'Bilgilerim', icon: PersonOutlined, roles: [Roles.Student] },
]

export function navItemsFor(user: UserInfo): NavItem[] {
  return definitions
    .filter((item) => hasAnyRole(user, item.roles))
    .map(({ to, icon, label }) => ({ to, icon, label: typeof label === 'function' ? label(user) : label }))
}
