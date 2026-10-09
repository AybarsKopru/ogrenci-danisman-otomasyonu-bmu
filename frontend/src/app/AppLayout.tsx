import KeyOutlined from '@mui/icons-material/KeyOutlined'
import LogoutOutlined from '@mui/icons-material/LogoutOutlined'
import MenuIcon from '@mui/icons-material/Menu'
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
import { IdleTimeout } from '../auth/IdleTimeout'
import { BrandMark } from '../components/BrandMark'
import { academicTitleLabels, roleLabels } from '../lib/labels'
import { navItemsFor } from './navigation'
import { sidebar, slate } from './theme'

const DRAWER_WIDTH = 260

/** Unvan sözcükleri (Prof. Dr., Öğr. Üyesi...) atlanarak ad ve soyadın baş harfleri: "Dr. Öğr. Üyesi Ayşe Yılmaz" → "AY" */
const TITLE_WORDS = new Set(Object.values(academicTitleLabels).flatMap((title) => title.split(' ')))
function initialsOf(fullName: string) {
  const words = fullName.split(/\s+/).filter((word) => word && !TITLE_WORDS.has(word))
  const picked = words.length > 1 ? [words[0], words[words.length - 1]] : words
  return picked.map((word) => word[0]?.toLocaleUpperCase('tr-TR')).join('')
}

/** Giriş yapmış kullanıcıların ekran düzeni: koyu kenar menü (rol bazlı), üst çubuk ve içerik. */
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
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%', bgcolor: sidebar.bg, color: sidebar.text }}>
      <Box sx={{ px: 2.5, height: 64, display: 'flex', alignItems: 'center' }}>
        <Box component={RouterLink} to="/" sx={{ textDecoration: 'none', minWidth: 0 }} aria-label="Ana sayfa">
          <BrandMark inverted />
        </Box>
      </Box>
      <Typography variant="overline" component="div" sx={{ px: 3, pt: 2, pb: 0.5, color: sidebar.muted, textTransform: 'uppercase' }}>
        Menü
      </Typography>
      <List component="nav" aria-label="Ana menü" sx={{ px: 1.5, flexGrow: 1 }}>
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
              sx={{
                borderRadius: 2,
                mb: 0.5,
                py: 1,
                color: sidebar.text,
                '& .MuiListItemIcon-root': { color: sidebar.muted, minWidth: 38 },
                '&:hover': { bgcolor: sidebar.hover, color: '#ffffff' },
                '&.Mui-selected, &.Mui-selected:hover': {
                  bgcolor: sidebar.selectedBg,
                  color: sidebar.selectedText,
                  '& .MuiListItemIcon-root': { color: sidebar.accent },
                },
                '&.Mui-focusVisible': { outline: `2px solid ${sidebar.accent}`, outlineOffset: -2, bgcolor: sidebar.hover },
              }}
            >
              <ListItemIcon>
                <item.icon fontSize="small" />
              </ListItemIcon>
              <ListItemText primary={item.label} slotProps={{ primary: { sx: { fontWeight: selected ? 600 : 500, fontSize: 14 } } }} />
            </ListItemButton>
          )
        })}
      </List>
      <Box sx={{ px: 3, py: 2.5, borderTop: `1px solid ${slate[800]}` }}>
        <Link component={RouterLink} to="/kvkk" variant="caption" sx={{ color: sidebar.muted, '&:hover': { color: '#ffffff' } }}>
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

      <AppBar
        position="fixed"
        color="inherit"
        elevation={0}
        sx={{
          width: { md: `calc(100% - ${DRAWER_WIDTH}px)` },
          ml: { md: `${DRAWER_WIDTH}px` },
          bgcolor: 'rgba(255, 255, 255, 0.92)',
          backdropFilter: 'saturate(180%) blur(8px)',
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <Toolbar sx={{ minHeight: 64 }}>
          {!desktop && (
            <>
              <IconButton edge="start" aria-label="Menüyü aç" onClick={() => setMobileOpen(true)} sx={{ mr: 1 }}>
                <MenuIcon />
              </IconButton>
              <BrandMark size={30} showName={false} />
            </>
          )}
          {desktop && (
            <Typography variant="body2" color="text.secondary">
              Hoş geldiniz,{' '}
              <Box component="span" sx={{ color: 'text.primary', fontWeight: 600 }}>
                {user.fullName}
              </Box>
            </Typography>
          )}
          <Box sx={{ flexGrow: 1 }} />
          <ButtonBase
            onClick={(event) => setMenuAnchor(event.currentTarget)}
            aria-label="Hesap menüsü"
            aria-haspopup="menu"
            sx={{ borderRadius: 2, px: 1, py: 0.5, gap: 1.25, '&:hover': { bgcolor: 'action.hover' } }}
          >
            {desktop && (
              <Box sx={{ textAlign: 'right' }}>
                <Typography variant="body2" sx={{ fontWeight: 600, lineHeight: 1.2, color: 'text.primary' }}>
                  {user.fullName}
                </Typography>
                <Typography variant="caption" color="text.secondary">
                  {roles}
                </Typography>
              </Box>
            )}
            <Avatar sx={{ width: 36, height: 36, bgcolor: 'primary.main', fontSize: 14, fontWeight: 600 }}>{initials}</Avatar>
          </ButtonBase>
          <Menu
            anchorEl={menuAnchor}
            open={!!menuAnchor}
            onClose={() => setMenuAnchor(null)}
            anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
            transformOrigin={{ vertical: 'top', horizontal: 'right' }}
          >
            <Box sx={{ px: 2, py: 1, minWidth: 220 }}>
              <Typography variant="body2" sx={{ fontWeight: 600, color: 'text.primary' }}>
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
          <Drawer
            variant="permanent"
            open
            sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box', border: 'none', bgcolor: sidebar.bg } }}
          >
            {drawer}
          </Drawer>
        ) : (
          <Drawer
            variant="temporary"
            open={mobileOpen}
            onClose={() => setMobileOpen(false)}
            ModalProps={{ keepMounted: true }}
            sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box', border: 'none', bgcolor: sidebar.bg } }}
          >
            {drawer}
          </Drawer>
        )}
      </Box>

      <Box component="main" id="icerik" tabIndex={-1} sx={{ flexGrow: 1, minWidth: 0, p: { xs: 2, sm: 3, lg: 4 }, outline: 'none' }}>
        <Toolbar sx={{ minHeight: 64 }} />
        <Box sx={{ maxWidth: 1440, mx: 'auto' }}>
          <Outlet />
        </Box>
      </Box>
      <IdleTimeout />
    </Box>
  )
}
