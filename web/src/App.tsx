import { useEffect, useState } from 'react'
import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import Typography from '@mui/material/Typography'
import Layout from './components/Layout'
import DashboardPage from './pages/DashboardPage'
import ExplorerPage from './pages/ExplorerPage'
import OperationsIntelligencePage from './pages/OperationsIntelligencePage'
import AutomationPage from './pages/AutomationPage'
import P1CommandCenterPage from './pages/P1CommandCenterPage'
import ModuleDetailPage from './pages/ModuleDetailPage'
import LoginPage from './pages/LoginPage'
import { ApiError, authApi, type AuthenticatedUser } from './api/client'

function AuthenticatedApp({ onLogout }: { onLogout: () => Promise<void> }) {
  const [navigatorOpen, setNavigatorOpen] = useState(false)
  const [investigationIssue, setInvestigationIssue] = useState('')
  const [investigationSession, setInvestigationSession] = useState(0)

  function startInvestigation(issue = '') {
    setInvestigationIssue(issue)
    setInvestigationSession((current) => current + 1)
    setNavigatorOpen(true)
  }

  return (
    <Layout
      onLogout={onLogout}
      onStartInvestigation={startInvestigation}
      investigationIssue={investigationIssue}
      investigationSession={investigationSession}
      navigatorOpen={navigatorOpen}
      onCloseNavigator={() => setNavigatorOpen(false)}
    >
      <Routes>
        <Route path="/" element={<Navigate to="/dashboard" replace />} />
        <Route path="/dashboard" element={<DashboardPage onStartInvestigation={startInvestigation} />} />
        <Route path="/explorer" element={<ExplorerPage />} />
        <Route path="/triage" element={<Navigate to="/dashboard" replace />} />
        <Route path="/threadline" element={<Navigate to="/dashboard" replace />} />
        <Route path="/operations" element={<OperationsIntelligencePage />} />
        <Route path="/automation" element={<AutomationPage />} />
        <Route path="/p1" element={<P1CommandCenterPage />} />
        <Route path="/knowledge" element={<Navigate to="/operations" replace />} />
        <Route path="/knowledge-hub" element={<Navigate to="/operations" replace />} />
        <Route path="/modules/:moduleKey" element={<ModuleDetailPage onStartInvestigation={startInvestigation} />} />
        <Route path="*" element={<Navigate to="/dashboard" replace />} />
      </Routes>
    </Layout>
  )
}

export default function App() {
  const location = useLocation()
  const [user, setUser] = useState<AuthenticatedUser | null>(null)
  const [status, setStatus] = useState<'loading' | 'authenticated' | 'anonymous' | 'error'>('loading')
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    void authApi.currentUser().then(
      (currentUser) => {
        if (!active) return
        setUser(currentUser)
        setStatus('authenticated')
      },
      (requestError: unknown) => {
        if (!active) return
        if (requestError instanceof ApiError && requestError.status === 401) {
          setStatus('anonymous')
          return
        }
        setError(requestError instanceof Error ? requestError.message : 'Could not verify your session.')
        setStatus('error')
      },
    )
    const handleExpiredSession = () => {
      setUser(null)
      setStatus('anonymous')
    }
    window.addEventListener('auth-expired', handleExpiredSession)
    return () => {
      active = false
      window.removeEventListener('auth-expired', handleExpiredSession)
    }
  }, [])

  async function logout() {
    try {
      await authApi.logout()
    } catch (logoutError) {
      if (!(logoutError instanceof ApiError && logoutError.status === 401)) throw logoutError
    }
    setUser(null)
    setStatus('anonymous')
  }

  if (status === 'loading') {
    return <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center' }}><CircularProgress /></Box>
  }
  if (status === 'error') {
    return (
      <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', p: 3 }}>
        <Box sx={{ maxWidth: 480 }}>
          <Alert severity="error">{error}</Alert>
          <Typography sx={{ my: 2 }}>The application could not check your login session.</Typography>
          <Button variant="contained" onClick={() => window.location.reload()}>Retry</Button>
        </Box>
      </Box>
    )
  }

  return (
    <Routes>
      <Route
        path="/login"
        element={user ? <Navigate to="/dashboard" replace /> : <LoginPage onLogin={(authenticatedUser) => {
          setUser(authenticatedUser)
          setStatus('authenticated')
        }} />}
      />
      <Route
        path="*"
        element={user
          ? <AuthenticatedApp onLogout={logout} />
          : <Navigate to="/login" state={{ from: location }} replace />}
      />
    </Routes>
  )
}
