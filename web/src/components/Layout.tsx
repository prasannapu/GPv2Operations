import { useState, type ReactNode } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import AppBar from '@mui/material/AppBar'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Divider from '@mui/material/Divider'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import Snackbar from '@mui/material/Snackbar'
import Toolbar from '@mui/material/Toolbar'
import Typography from '@mui/material/Typography'
import useMediaQuery from '@mui/material/useMediaQuery'
import { alpha, useTheme } from '@mui/material/styles'
import MenuRoundedIcon from '@mui/icons-material/MenuRounded'
import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined'
import ManageSearchOutlinedIcon from '@mui/icons-material/ManageSearchOutlined'
import QueryStatsOutlinedIcon from '@mui/icons-material/QueryStatsOutlined'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import CrisisAlertOutlinedIcon from '@mui/icons-material/CrisisAlertOutlined'
import BoltRoundedIcon from '@mui/icons-material/BoltRounded'
import CircleRoundedIcon from '@mui/icons-material/CircleRounded'
import LockOutlinedIcon from '@mui/icons-material/LockOutlined'
import LogoutRoundedIcon from '@mui/icons-material/LogoutRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import AutoAwesomeRoundedIcon from '@mui/icons-material/AutoAwesomeRounded'
import type { SvgIconComponent } from '@mui/icons-material'
import { tokens } from '../theme'
import Stack from './Flex'

const drawerWidth = 272

interface NavItem {
  to: string
  label: string
  icon: SvgIconComponent
}

const navItems: NavItem[] = [
  { to: '/dashboard', label: 'Dashboard', icon: DashboardOutlinedIcon },
  { to: '/copilot', label: 'Copilot Chat', icon: AutoAwesomeRoundedIcon },
  { to: '/explorer', label: 'Incident Explorer', icon: ManageSearchOutlinedIcon },
  { to: '/operations', label: 'Operations Intelligence', icon: QueryStatsOutlinedIcon },
  { to: '/automation', label: 'Automation Discovery', icon: AutoAwesomeOutlinedIcon },
  { to: '/p1', label: 'P1 Command Center', icon: CrisisAlertOutlinedIcon },
]

const pageTitles = [
  ...navItems,
  { to: '/modules', label: 'Module Detail', icon: DashboardOutlinedIcon },
]

function Brand() {
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" sx={{ px: 2.5, py: 2.5 }}>
      <Box
        sx={{
          width: 42,
          height: 42,
          borderRadius: 2.5,
          display: 'grid',
          placeItems: 'center',
          background: `linear-gradient(135deg, ${tokens.primary}, ${tokens.accent})`,
          boxShadow: `0 10px 24px -10px ${tokens.primary}`,
        }}
      >
        <BoltRoundedIcon sx={{ color: '#fff' }} />
      </Box>
      <Box>
        <Typography sx={{ fontWeight: 800, lineHeight: 1.1, fontSize: '0.98rem', color: '#F8FAFC' }}>
          GPv2 Operations
        </Typography>
        <Typography sx={{ fontSize: '0.7rem', color: '#F8FAFC', fontWeight: 700, letterSpacing: 0.5 }}>
          Incident Resolution Accelerator
        </Typography>
      </Box>
    </Stack>
  )
}

function NavList({ onNavigate }: { onNavigate?: () => void }) {
  return (
    <Stack spacing={0.5} sx={{ px: 1.5, mt: 1 }}>
      {navItems.map((item) => {
        const Icon = item.icon
        return (
          <NavLink key={item.to} to={item.to} onClick={onNavigate} style={{ textDecoration: 'none' }}>
            {({ isActive }) => (
              <Box
                sx={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: 1.5,
                  px: 1.5,
                  py: 1.15,
                  borderRadius: 2,
                   color: isActive ? '#FFFFFF' : 'rgba(226, 232, 240, 0.72)',
                   background: isActive ? '#2563EB' : 'transparent',
                   border: '1px solid transparent',
                   transition: 'all .18s ease',
                   '&:hover': { background: isActive ? '#2563EB' : 'rgba(148, 163, 184, 0.1)', color: '#FFFFFF' },
                 }}
               >
                 <Icon sx={{ fontSize: 20, color: isActive ? '#FFFFFF' : 'inherit' }} />
                <Typography sx={{ fontWeight: 600, fontSize: '0.86rem' }}>{item.label}</Typography>
              </Box>
            )}
          </NavLink>
        )
      })}
    </Stack>
  )
}

function SidebarFooter() {
  return (
    <Box sx={{ mt: 'auto', p: 2.5 }}>
      <Divider sx={{ mb: 2, borderColor: 'rgba(148, 163, 184, 0.18)' }} />
      <Stack direction="row" spacing={1} alignItems="center">
        <CircleRoundedIcon sx={{ fontSize: 10, color: tokens.success }} />
        <Typography variant="caption" sx={{ color: 'rgba(226, 232, 240, 0.72)' }}>
          Operations view online
        </Typography>
      </Stack>
      <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mt: 0.7 }}>
        <LockOutlinedIcon sx={{ fontSize: 13, color: 'rgba(148, 163, 184, 0.8)' }} />
        <Typography variant="caption" sx={{ color: 'rgba(148, 163, 184, 0.8)' }}>
          Aggregated data only
        </Typography>
      </Stack>
    </Box>
  )
}

export function Layout({
  children,
  onLogout,
  onStartInvestigation,
  hasUnsavedInvestigation,
}: {
  children: ReactNode
  onLogout: () => Promise<void>
  onStartInvestigation: (issue?: string) => void
  hasUnsavedInvestigation: boolean
}) {
  const theme = useTheme()
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'))
  const [mobileOpen, setMobileOpen] = useState(false)
  const [logoutError, setLogoutError] = useState('')
  const location = useLocation()

  const current = pageTitles.find((item) =>
    item.to === '/' ? location.pathname === '/' : location.pathname === item.to || location.pathname.startsWith(`${item.to}/`),
  )

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Brand />
      <Divider />
      <NavList onNavigate={() => setMobileOpen(false)} />
      <SidebarFooter />
    </Box>
  )

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      {isDesktop ? (
        <Drawer
          variant="permanent"
          sx={{
            width: drawerWidth,
            flexShrink: 0,
            [`& .MuiDrawer-paper`]: { width: drawerWidth, boxSizing: 'border-box', bgcolor: '#0F172A', color: '#F8FAFC', borderRight: 'none' },
          }}
        >
          {drawerContent}
        </Drawer>
      ) : (
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{ [`& .MuiDrawer-paper`]: { width: drawerWidth, boxSizing: 'border-box', bgcolor: '#0F172A', color: '#F8FAFC', borderRight: 'none' } }}
        >
          {drawerContent}
        </Drawer>
      )}

      <Box sx={{ flexGrow: 1, display: 'flex', flexDirection: 'column', minWidth: 0 }}>
        <AppBar position="sticky" elevation={0} sx={{ bgcolor: alpha(tokens.bg1, 0.96), borderBottom: `1px solid ${tokens.border}` }}>
          <Toolbar sx={{ gap: { xs: 0.75, md: 2 }, minHeight: { xs: 64, md: 72 }, px: { xs: 1, sm: 2 } }}>
            {!isDesktop && (
              <IconButton onClick={() => setMobileOpen(true)} edge="start" aria-label="Open navigation">
                <MenuRoundedIcon />
              </IconButton>
            )}
            <Box sx={{ minWidth: 0 }}>
              <Typography sx={{ fontWeight: 700, fontSize: '1rem' }}>
                {current?.label ?? 'Operations Intelligence'}
              </Typography>
              <Typography variant="caption" sx={{ color: 'text.secondary', display: { xs: 'none', md: 'block' } }}>
                Reduce investigation effort, accelerate incident resolution, and identify automation opportunities.
              </Typography>
            </Box>

            <Stack direction="row" spacing={{ xs: 0.5, md: 1 }} alignItems="center" sx={{ ml: 'auto', flexShrink: 0 }}>
              <Button
                component={NavLink}
                to="/copilot"
                size="small"
                variant="outlined"
                aria-label="Open Copilot Chat"
                title="Open Copilot Chat"
                sx={{
                  minWidth: { xs: 40, sm: 'auto' },
                  height: 40,
                  px: { xs: 1, sm: 1.5 },
                  whiteSpace: 'nowrap',
                  color: tokens.primary,
                  borderColor: tokens.borderStrong,
                  '&:hover': { borderColor: tokens.primary, bgcolor: alpha(tokens.primary, 0.06) },
                }}
              >
                <AutoAwesomeRoundedIcon sx={{ display: { xs: 'block', sm: 'none' }, fontSize: 20 }} />
                <Box
                  component="span"
                  sx={{
                    display: { xs: 'none', sm: 'inline-flex' },
                    alignItems: 'center',
                    gap: 0.75,
                  }}
                >
                  <AutoAwesomeRoundedIcon sx={{ fontSize: 18 }} />
                  Ask Copilot
                </Box>
              </Button>
              <Button
                size="small"
                variant="contained"
                startIcon={<SearchRoundedIcon />}
                onClick={() => onStartInvestigation()}
                sx={{ whiteSpace: 'nowrap' }}
              >
                <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>Start Investigation</Box>
                <Box component="span" sx={{ display: { xs: 'inline', sm: 'none' } }}>Investigate</Box>
              </Button>
              <Button
                size="small"
                variant="outlined"
                aria-label="Sign out"
                startIcon={<LogoutRoundedIcon />}
                onClick={() => {
                  if (hasUnsavedInvestigation
                    && !window.confirm('Signing out will discard the current in-memory investigation progress. Continue?')) return
                  void onLogout().catch((error: unknown) => {
                    setLogoutError(error instanceof Error ? error.message : 'Could not sign out. Please try again.')
                  })
                }}
                sx={{
                  minWidth: { xs: 40, sm: 'auto' },
                  px: { xs: 1, sm: 1.5 },
                  whiteSpace: 'nowrap',
                  color: tokens.textPrimary,
                  borderColor: tokens.borderStrong,
                  '&:hover': { borderColor: tokens.primary, bgcolor: alpha(tokens.primary, 0.06) },
                  '& .MuiButton-startIcon': { color: tokens.primary },
                }}
              >
                <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>Sign out</Box>
              </Button>
            </Stack>
          </Toolbar>
        </AppBar>

        <Box component="main" sx={{ flexGrow: 1, p: { xs: 2, sm: 3, lg: 3.5 }, maxWidth: 1720, width: '100%', mx: 'auto' }}>
          {children}
        </Box>
      </Box>
      <Snackbar open={Boolean(logoutError)} autoHideDuration={6000} onClose={() => setLogoutError('')}>
        <Alert severity="error" onClose={() => setLogoutError('')}>{logoutError}</Alert>
      </Snackbar>
    </Box>
  )
}

export default Layout
