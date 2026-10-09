import KeyOutlined from '@mui/icons-material/KeyOutlined'
import LogoutOutlined from '@mui/icons-material/LogoutOutlined'
import MenuIcon from '@mui/icons-material/Menu'
import SchoolIcon from '@mui/icons-material/School'
import {
  AppBar,
  Avatar,
  Box,
  ButtonBase,
  Divider,
  Drawer,
  IconButton,
  LinearProgress,
  Link,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  Menu,
  MenuItem,
  Toolbar,
  Typography,
  useMediaQuery,
} from '@mui/material'
import { useTheme } from '@mui/material/styles'
import { useState } from 'react'
import { Link as RouterLink, Outlet, useLocation, useNavigate, useNavigation } from 'react-router'
import { useAuth, useCurrentUser } from '../auth/AuthContext'
import { academicTitleLabels, roleLabels } from '../lib/labels'
import { navItemsFor } from './navigation'

const DRAWER_WIDTH = 256

/** Unvan sözcükleri (Prof. Dr., Öğr. Üyesi...) atlanarak ad ve soyadın baş harfleri: "Dr. Öğr. Üyesi Ayşe Yılmaz" → "AY" */
const TITLE_WORDS = new Set(Object.values(academicTitleLabels).flatMap((title) => title.split(' ')))
function initialsOf(fullName: string) {
  const words = fullName.split(/\s+/).filter((word) => word && !TITLE_WORDS.has(word))
  const picked = words.length > 1 ? [words[0], words[words.length - 1]] : words
  return picked.map((word) => word[0]?.toLocaleUpperCase('tr-TR')).join('')
}

/** Giriş yapmış kullanıcıların ekran düzeni: üst çubuk, rol bazlı sol menü ve içerik. */
export function AppLayout() {
  const user = useCurrentUser()
  const { logout } = useAuth()
  const theme = useTheme()
  const desktop = useMediaQuery(theme.breakpoints.up('md'))
  const location = useLocation()
  const navigate = useNavigate()
  const navigation = useNavigation()
  const [mobileOpen, setMobileOpen] = useState(false)
  const [menuAnchor, setMenuAnchor] = useState<HTMLElement | null>(null)

  const items = navItemsFor(user)
  const roles = user.roles.map((role) => roleLabels[role] ?? role).join(', ')
  const initials = initialsOf(user.fullName)

  const handleLogout = async () => {
    setMenuAnchor(null)
    // Yönlendirmeyi RequireAuth yapar (oturum kapanınca giriş sayfasına, dönüş adresi olmadan)
    await logout()
  }

  const drawer = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Toolbar />
      <List component="nav" aria-label="Ana menü" sx={{ px: 1, py: 2, flexGrow: 1 }}>
        {items.map((item) => {
          const selected = location.pathname === item.to || location.pathname.startsWith(`${item.to}/`)
          return (
            <ListItemButton
              key={item.to}
              component={RouterLink}
              to={item.to}
              selected={selected}
              aria-current={selected ? 'page' : undefined}
              onClick={() => setMobileOpen(false)}
              sx={{ borderRadius: 1, mb: 0.5 }}
            >
              <ListItemIcon sx={{ minWidth: 40 }}>
                <item.icon color={selected ? 'primary' : undefined} />
              </ListItemIcon>
              <ListItemText primary={item.label} slotProps={{ primary: { sx: { fontWeight: selected ? 600 : 400, fontSize: 14 } } }} />
            </ListItemButton>
          )
        })}
      </List>
      <Box sx={{ p: 2 }}>
        <Link component={RouterLink} to="/kvkk" variant="caption" color="text.secondary">
          KVKK aydınlatma metni
        </Link>
      </Box>
    </Box>
  )

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <Link
        href="#icerik"
        sx={{
          position: 'absolute',
          left: -9999,
          zIndex: (t) => t.zIndex.tooltip,
          '&:focus': { left: 16, top: 8, p: 1, bgcolor: 'background.paper' },
        }}
      >
        İçeriğe geç
      </Link>

      <AppBar position="fixed" color="inherit" elevation={0} sx={{ zIndex: (t) => t.zIndex.drawer + 1, borderBottom: 1, borderColor: 'divider' }}>
        <Toolbar>
          {!desktop && (
            <IconButton edge="start" aria-label="Menüyü aç" onClick={() => setMobileOpen(true)} sx={{ mr: 1 }}>
              <MenuIcon />
            </IconButton>
          )}
          <SchoolIcon color="primary" sx={{ mr: 1 }} />
          <Typography variant="subtitle1" component={RouterLink} to="/" sx={{ fontWeight: 700, color: 'text.primary', textDecoration: 'none', flexGrow: 1 }} noWrap>
            Öğrenci Danışman Sistemi
          </Typography>
          <ButtonBase
            onClick={(event) => setMenuAnchor(event.currentTarget)}
            aria-label="Hesap menüsü"
            aria-haspopup="menu"
            sx={{ borderRadius: 2, px: 1, py: 0.5, gap: 1 }}
          >
            {desktop && (
              <Box sx={{ textAlign: 'right' }}>
                <Typography variant="body2" sx={{ fontWeight: 600, lineHeight: 1.2 }}>
                  {user.fullName}
                </Typography>
                <Typography variant="caption" color="text.secondary">
                  {roles}
                </Typography>
              </Box>
            )}
            <Avatar sx={{ width: 34, height: 34, bgcolor: 'primary.main', fontSize: 14 }}>{initials}</Avatar>
          </ButtonBase>
          <Menu
            anchorEl={menuAnchor}
            open={!!menuAnchor}
            onClose={() => setMenuAnchor(null)}
            anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
            transformOrigin={{ vertical: 'top', horizontal: 'right' }}
          >
            <Box sx={{ px: 2, py: 1 }}>
              <Typography variant="body2" sx={{ fontWeight: 600 }}>
                {user.fullName}
              </Typography>
              <Typography variant="caption" color="text.secondary" component="div">
                {user.email}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                {roles}
              </Typography>
            </Box>
            <Divider />
            <MenuItem
              onClick={() => {
                setMenuAnchor(null)
                navigate('/sifre-degistir')
              }}
            >
              <ListItemIcon>
                <KeyOutlined fontSize="small" />
              </ListItemIcon>
              Şifremi değiştir
            </MenuItem>
            <MenuItem onClick={handleLogout}>
              <ListItemIcon>
                <LogoutOutlined fontSize="small" />
              </ListItemIcon>
              Çıkış yap
            </MenuItem>
          </Menu>
        </Toolbar>
        {navigation.state === 'loading' && <LinearProgress sx={{ position: 'absolute', bottom: 0, left: 0, right: 0, height: 2 }} />}
      </AppBar>

      <Box component="aside" sx={{ width: { md: DRAWER_WIDTH }, flexShrink: { md: 0 } }}>
        {desktop ? (
          <Drawer variant="permanent" sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box' } }} open>
            {drawer}
          </Drawer>
        ) : (
          <Drawer
            variant="temporary"
            open={mobileOpen}
            onClose={() => setMobileOpen(false)}
            ModalProps={{ keepMounted: true }}
            sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box' } }}
          >
            {drawer}
          </Drawer>
        )}
      </Box>

      <Box component="main" id="icerik" tabIndex={-1} sx={{ flexGrow: 1, minWidth: 0, p: { xs: 2, sm: 3 }, outline: 'none' }}>
        <Toolbar />
        <Box sx={{ maxWidth: 1400, mx: 'auto' }}>
          <Outlet />
        </Box>
      </Box>
    </Box>
  )
}
