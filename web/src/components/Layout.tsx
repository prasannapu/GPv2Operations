import { useState, type ReactNode } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import AppBar from '@mui/material/AppBar'
import Alert from '@mui/material/Alert'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Collapse from '@mui/material/Collapse'
import Divider from '@mui/material/Divider'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Snackbar from '@mui/material/Snackbar'
import Toolbar from '@mui/material/Toolbar'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import useMediaQuery from '@mui/material/useMediaQuery'
import { alpha, useTheme } from '@mui/material/styles'
import AutoAwesomeRoundedIcon from '@mui/icons-material/AutoAwesomeRounded'
import BoltRoundedIcon from '@mui/icons-material/BoltRounded'
import CircleRoundedIcon from '@mui/icons-material/CircleRounded'
import CrisisAlertOutlinedIcon from '@mui/icons-material/CrisisAlertOutlined'
import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined'
import ExpandLessRoundedIcon from '@mui/icons-material/ExpandLessRounded'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import HeadsetMicRoundedIcon from '@mui/icons-material/HeadsetMicRounded'
import LogoutRoundedIcon from '@mui/icons-material/LogoutRounded'
import ManageSearchOutlinedIcon from '@mui/icons-material/ManageSearchOutlined'
import MenuRoundedIcon from '@mui/icons-material/MenuRounded'
import PersonOutlineRoundedIcon from '@mui/icons-material/PersonOutlineRounded'
import QueryStatsOutlinedIcon from '@mui/icons-material/QueryStatsOutlined'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import type { SvgIconComponent } from '@mui/icons-material'
import { tokens } from '../theme'
import Stack from './Flex'

const drawerWidth = 248

interface NavItem {
  to: string
  label: string
  icon: SvgIconComponent
}

const insightItems: NavItem[] = [
  { to: '/dashboard', label: 'Dashboard', icon: DashboardOutlinedIcon },
  { to: '/operations', label: 'Operations Intelligence', icon: QueryStatsOutlinedIcon },
  { to: '/automation', label: 'Automation Discovery', icon: AutoAwesomeOutlinedIcon },
  { to: '/p1', label: 'P1 Command Center', icon: CrisisAlertOutlinedIcon },
]

const pageItems: NavItem[] = [
  { to: '/copilot', label: 'Ask Copilot', icon: AutoAwesomeRoundedIcon },
  { to: '/explorer', label: 'Incident Explorer', icon: SearchRoundedIcon },
  ...insightItems,
  { to: '/modules', label: 'Module Detail', icon: DashboardOutlinedIcon },
]

function Brand() {
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" sx={{ px: 2, py: 2.25 }}>
      <Box
        sx={{
          width: 40,
          height: 40,
          flexShrink: 0,
          borderRadius: 2.5,
          display: 'grid',
          placeItems: 'center',
          background: `linear-gradient(135deg, ${tokens.primary}, ${tokens.accent})`,
          boxShadow: `0 10px 24px -10px ${tokens.primary}`,
        }}
      >
        <BoltRoundedIcon sx={{ color: '#fff' }} />
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <Typography sx={{ fontWeight: 800, lineHeight: 1.15, fontSize: '0.94rem', color: '#F8FAFC' }}>
          GPv2 Operations
        </Typography>
        <Typography sx={{ fontSize: '0.68rem', color: 'rgba(226, 232, 240, 0.72)', fontWeight: 600, mt: 0.25 }}>
          Resolution Navigator
        </Typography>
      </Box>
    </Stack>
  )
}

function NavigationLink({
  item,
  selected,
  onNavigate,
}: {
  item: NavItem
  selected: boolean
  onNavigate?: () => void
}) {
  const Icon = item.icon
  return (
    <NavLink
      to={item.to}
      onClick={onNavigate}
      style={{ textDecoration: 'none' }}
      aria-current={selected ? 'page' : undefined}
    >
      <Box
        sx={{
          display: 'flex',
          alignItems: 'center',
          gap: 1.25,
          minHeight: 42,
          px: 1.25,
          py: 0.9,
          borderRadius: 1.75,
          color: selected ? '#FFFFFF' : 'rgba(226, 232, 240, 0.76)',
          bgcolor: selected ? tokens.primary : 'transparent',
          border: '1px solid transparent',
          transition: 'background-color .15s ease, color .15s ease',
          '&:hover': {
            bgcolor: selected ? tokens.primary : 'rgba(148, 163, 184, 0.11)',
            color: '#FFFFFF',
          },
        }}
      >
        <Icon sx={{ fontSize: 20, flexShrink: 0 }} />
        <Typography sx={{ fontWeight: selected ? 700 : 550, fontSize: '0.86rem', lineHeight: 1.25 }}>
          {item.label}
        </Typography>
      </Box>
    </NavLink>
  )
}

function InvestigationLink({
  selected,
  onClick,
}: {
  selected: boolean
  onClick: () => void
}) {
  return (
    <Box
      component="button"
      type="button"
      onClick={onClick}
      aria-current={selected ? 'page' : undefined}
      sx={{
        display: 'flex',
        alignItems: 'center',
        gap: 1.25,
        width: '100%',
        minHeight: 42,
        px: 1.25,
        py: 0.9,
        border: '1px solid transparent',
        borderRadius: 1.75,
        color: selected ? '#FFFFFF' : 'rgba(226, 232, 240, 0.76)',
        bgcolor: selected ? tokens.primary : 'transparent',
        textAlign: 'left',
        font: 'inherit',
        cursor: 'pointer',
        transition: 'background-color .15s ease, color .15s ease',
        '&:hover': {
          bgcolor: selected ? tokens.primary : 'rgba(148, 163, 184, 0.11)',
          color: '#FFFFFF',
        },
      }}
    >
      <ManageSearchOutlinedIcon sx={{ fontSize: 20, flexShrink: 0 }} />
      <Typography component="span" sx={{ fontWeight: selected ? 700 : 550, fontSize: '0.86rem', lineHeight: 1.25 }}>
        Investigations
      </Typography>
    </Box>
  )
}

function SidebarNavigation({
  pathname,
  onNavigate,
  onStartInvestigation,
}: {
  pathname: string
  onNavigate?: () => void
  onStartInvestigation: () => void
}) {
  const insightsActive = insightItems.some((item) =>
    pathname === item.to || pathname.startsWith(`${item.to}/`),
  )
  const [manualInsightsOpen, setManualInsightsOpen] = useState<{ pathname: string; open: boolean } | null>(null)
  const insightsOpen = manualInsightsOpen?.pathname === pathname
    ? manualInsightsOpen.open
    : insightsActive

  return (
    <Stack spacing={0.45} sx={{ px: 1.25, mt: 1.5 }}>
      <NavigationLink
        item={pageItems[0]}
        selected={pathname === '/copilot'}
        onNavigate={onNavigate}
      />
      <InvestigationLink
        selected={pathname.startsWith('/investigation/')}
        onClick={() => {
          onStartInvestigation()
          onNavigate?.()
        }}
      />
      <NavigationLink
        item={pageItems[1]}
        selected={pathname === '/explorer'}
        onNavigate={onNavigate}
      />

      <Button
        fullWidth
        aria-expanded={insightsOpen}
        aria-controls="insights-navigation"
        onClick={() => setManualInsightsOpen({ pathname, open: !insightsOpen })}
        startIcon={<QueryStatsOutlinedIcon />}
        endIcon={insightsOpen ? <ExpandLessRoundedIcon /> : <ExpandMoreRoundedIcon />}
        sx={{
          justifyContent: 'flex-start',
          minHeight: 42,
          px: 1.25,
          color: insightsActive ? '#FFFFFF' : 'rgba(226, 232, 240, 0.76)',
          '& .MuiButton-startIcon': { mr: 1.25 },
          '& .MuiButton-endIcon': { ml: 'auto' },
          '&:hover': { bgcolor: 'rgba(148, 163, 184, 0.11)', color: '#FFFFFF' },
        }}
      >
        Insights
      </Button>
      <Collapse in={insightsOpen} timeout="auto" unmountOnExit>
        <Stack id="insights-navigation" spacing={0.4} sx={{ pl: 1.25, pt: 0.25 }}>
          {insightItems.map((item) => (
            <NavigationLink
              key={item.to}
              item={item}
              selected={pathname === item.to || pathname.startsWith(`${item.to}/`)}
              onNavigate={onNavigate}
            />
          ))}
        </Stack>
      </Collapse>
    </Stack>
  )
}

function SidebarFooter() {
  return (
    <Box sx={{ mt: 'auto', p: 2 }}>
      <Divider sx={{ mb: 1.75, borderColor: 'rgba(148, 163, 184, 0.18)' }} />
      <Stack direction="row" spacing={1.1} alignItems="center">
        <HeadsetMicRoundedIcon sx={{ fontSize: 19, color: 'rgba(191, 219, 254, 0.9)' }} />
        <Box>
          <Typography sx={{ color: '#F8FAFC', fontSize: '0.8rem', fontWeight: 650 }}>
            Support workspace
          </Typography>
          <Stack direction="row" spacing={0.6} alignItems="center" sx={{ mt: 0.25 }}>
            <CircleRoundedIcon sx={{ fontSize: 8, color: tokens.success }} />
            <Typography variant="caption" sx={{ color: 'rgba(226, 232, 240, 0.68)' }}>
              Session active
            </Typography>
          </Stack>
        </Box>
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
  const [profileAnchor, setProfileAnchor] = useState<HTMLElement | null>(null)
  const location = useLocation()
  const pathname = location.pathname

  const current = pageItems.find((item) =>
    item.to === '/modules'
      ? pathname.startsWith('/modules/')
      : pathname === item.to || pathname.startsWith(`${item.to}/`),
  )
  const pageTitle = pathname.startsWith('/investigation/')
    ? 'Investigations'
    : pathname.startsWith('/modules/')
      ? 'Module Detail'
      : pathname.startsWith('/knowledge/articles/')
        ? 'Original KB'
      : current?.label ?? 'Ask Copilot'

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%', bgcolor: '#0B1424', color: '#F8FAFC' }}>
      <Brand />
      <Divider sx={{ borderColor: 'rgba(148, 163, 184, 0.18)' }} />
      <SidebarNavigation
        pathname={pathname}
        onNavigate={() => setMobileOpen(false)}
        onStartInvestigation={() => onStartInvestigation()}
      />
      <SidebarFooter />
    </Box>
  )

  function signOut() {
    setProfileAnchor(null)
    if (hasUnsavedInvestigation
      && !window.confirm('Signing out will discard the current in-memory investigation progress. Continue?')) return
    void onLogout().catch((error: unknown) => {
      setLogoutError(error instanceof Error ? error.message : 'Could not sign out. Please try again.')
    })
  }

  const drawerSx = {
    width: drawerWidth,
    flexShrink: 0,
    '& .MuiDrawer-paper': {
      width: drawerWidth,
      boxSizing: 'border-box',
      bgcolor: '#0B1424',
      color: '#F8FAFC',
      borderRight: 'none',
    },
  }

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', minWidth: 0, bgcolor: '#F4F7FB' }}>
      {isDesktop ? (
        <Drawer variant="permanent" sx={drawerSx}>
          {drawerContent}
        </Drawer>
      ) : (
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={drawerSx}
        >
          {drawerContent}
        </Drawer>
      )}

      <Box sx={{ flexGrow: 1, display: 'flex', flexDirection: 'column', minWidth: 0 }}>
        <AppBar
          position="sticky"
          elevation={0}
          sx={{
            color: tokens.textPrimary,
            bgcolor: alpha(tokens.bg1, 0.96),
            borderBottom: `1px solid ${tokens.border}`,
            backdropFilter: 'blur(8px)',
          }}
        >
          <Toolbar sx={{ gap: { xs: 0.75, md: 2 }, minHeight: { xs: 60, md: 68 }, px: { xs: 1, sm: 2.5 } }}>
            {!isDesktop && (
              <IconButton onClick={() => setMobileOpen(true)} edge="start" aria-label="Open navigation">
                <MenuRoundedIcon />
              </IconButton>
            )}
            <Box sx={{ minWidth: 0 }}>
              <Typography sx={{ fontWeight: 750, fontSize: '0.97rem', lineHeight: 1.3 }}>
                Support workspace
              </Typography>
              <Typography variant="caption" color="text.secondary" sx={{ display: { xs: 'none', sm: 'block' } }}>
                {pageTitle}
              </Typography>
            </Box>

            <Stack direction="row" spacing={{ xs: 0.5, sm: 1 }} alignItems="center" sx={{ ml: 'auto', flexShrink: 0 }}>
              <Tooltip title="Start a new guided investigation">
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={<SearchRoundedIcon />}
                  onClick={() => onStartInvestigation()}
                  sx={{
                    whiteSpace: 'nowrap',
                    borderColor: tokens.borderStrong,
                    color: tokens.primary,
                    px: { xs: 1, sm: 1.5 },
                    '&:hover': { borderColor: tokens.primary, bgcolor: alpha(tokens.primary, 0.05) },
                    '& .MuiButton-startIcon': { mr: { xs: 0, sm: 0.75 } },
                  }}
                >
                  <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>Start Investigation</Box>
                  <Box component="span" sx={{ display: { xs: 'inline', sm: 'none' } }}>Start</Box>
                </Button>
              </Tooltip>
              <Tooltip title="Account options">
                <IconButton
                  aria-label="Open account options"
                  aria-haspopup="menu"
                  onClick={(event) => setProfileAnchor(event.currentTarget)}
                  sx={{ p: 0.4 }}
                >
                  <Avatar sx={{ width: 34, height: 34, bgcolor: alpha(tokens.primary, 0.1), color: tokens.primary }}>
                    <PersonOutlineRoundedIcon fontSize="small" />
                  </Avatar>
                </IconButton>
              </Tooltip>
              <Menu
                anchorEl={profileAnchor}
                open={Boolean(profileAnchor)}
                onClose={() => setProfileAnchor(null)}
                anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
                transformOrigin={{ vertical: 'top', horizontal: 'right' }}
              >
                <MenuItem onClick={signOut}>
                  <LogoutRoundedIcon fontSize="small" sx={{ mr: 1 }} />
                  Sign out
                </MenuItem>
              </Menu>
            </Stack>
          </Toolbar>
        </AppBar>

        <Box
          component="main"
          sx={{
            flexGrow: 1,
            minWidth: 0,
            width: '100%',
            p: { xs: 1.25, sm: 2, lg: 2.5 },
          }}
        >
          <Box sx={{ width: '100%', maxWidth: 1720, minWidth: 0, mx: 'auto' }}>
            {children}
          </Box>
        </Box>
      </Box>
      <Snackbar open={Boolean(logoutError)} autoHideDuration={6000} onClose={() => setLogoutError('')}>
        <Alert severity="error" onClose={() => setLogoutError('')}>{logoutError}</Alert>
      </Snackbar>
    </Box>
  )
}

export default Layout
