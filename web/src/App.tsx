import { useEffect, useState } from 'react'
import { Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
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
import AuthCallbackPage from './pages/AuthCallbackPage'
import PasswordSetupPage from './pages/PasswordSetupPage'
import ForgotPasswordPage from './pages/ForgotPasswordPage'
import InvestigationWorkspace from './pages/InvestigationWorkspace'
import CopilotChatPage from './pages/CopilotChatPage'
import KnowledgeArticlePage from './pages/KnowledgeArticlePage'
import { ApiError, authApi, type AuthenticatedUser } from './api/client'
import { supabase } from './auth/supabaseClient'
import { createInvestigationSession, hasInvestigationProgress } from './investigation/session'
import type { InvestigationSession } from './investigation/session'
import type { KnowledgeArticleDetails } from './api/types'

function AuthenticatedApp({ onLogout }: { onLogout: () => Promise<void> }) {
  const navigate = useNavigate()
  const [investigationSession, setInvestigationSession] = useState<InvestigationSession>(() => createInvestigationSession())

  function startInvestigation(issue = '') {
    if (hasInvestigationProgress(investigationSession)
      && !window.confirm('Starting a new investigation will replace the current in-memory progress. Continue?')) return
    setInvestigationSession(createInvestigationSession(issue))
    navigate('/investigation/new')
  }

  function startKnowledgeInvestigation(article: KnowledgeArticleDetails) {
    if (hasInvestigationProgress(investigationSession)
      && !window.confirm('Starting a new investigation will replace the current in-memory progress. Continue?')) return
    const investigationTitle = article.guidedInvestigationTitle || article.title
    setInvestigationSession(createInvestigationSession(investigationTitle))
    navigate(`/investigation/kb/${encodeURIComponent(article.number)}/${encodeURIComponent(article.version)}`)
  }

  const investigationWorkspace = (
    <InvestigationWorkspace
      session={investigationSession}
      setSession={setInvestigationSession}
      onStartNew={() => startInvestigation()}
      onBackToCopilot={() => navigate('/copilot')}
    />
  )

  return (
    <Routes>
      <Route
        path="/investigation/kb/:number/:version"
        element={investigationWorkspace}
      />
      <Route
        path="/investigation/:playbookId"
        element={investigationWorkspace}
      />
      <Route
        path="*"
        element={(
          <Layout
            onLogout={onLogout}
            onStartInvestigation={startInvestigation}
            hasUnsavedInvestigation={hasInvestigationProgress(investigationSession)}
          >
            <Routes>
              <Route path="/" element={<Navigate to="/copilot" replace />} />
              <Route path="/dashboard" element={<DashboardPage onStartInvestigation={startInvestigation} />} />
              <Route
                path="/copilot"
                element={<CopilotChatPage onStartInvestigation={startKnowledgeInvestigation} />}
              />
              <Route
                path="/knowledge/articles/:number"
                element={<KnowledgeArticlePage />}
              />
              <Route path="/explorer" element={<ExplorerPage />} />
              <Route path="/triage" element={<Navigate to="/copilot" replace />} />
              <Route path="/threadline" element={<Navigate to="/copilot" replace />} />
              <Route path="/operations" element={<OperationsIntelligencePage />} />
              <Route path="/automation" element={<AutomationPage />} />
              <Route path="/p1" element={<P1CommandCenterPage />} />
              <Route path="/playbooks" element={<Navigate to="/copilot" replace />} />
              <Route path="/knowledge" element={<Navigate to="/copilot" replace />} />
              <Route path="/knowledge-hub" element={<Navigate to="/copilot" replace />} />
              <Route path="/modules/:moduleKey" element={<ModuleDetailPage onStartInvestigation={startInvestigation} />} />
              <Route path="*" element={<Navigate to="/copilot" replace />} />
            </Routes>
          </Layout>
        )}
      />
    </Routes>
  )
}

export default function App() {
  const location = useLocation()
  const isPublicAuthRoute =
    location.pathname === '/auth/callback' ||
    location.pathname === '/auth/set-password' ||
    location.pathname === '/forgot-password'
  const [user, setUser] = useState<AuthenticatedUser | null>(null)
  const [status, setStatus] = useState<'loading' | 'authenticated' | 'anonymous' | 'error'>('loading')
  const [error, setError] = useState('')

  useEffect(() => {
    if (isPublicAuthRoute) return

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
  }, [isPublicAuthRoute])

  async function logout() {
    let apiLogoutError: unknown
    try {
      await authApi.logout()
    } catch (logoutError) {
      if (!(logoutError instanceof ApiError && logoutError.status === 401)) {
        apiLogoutError = logoutError
      }
    }

    let supabaseLogoutFailed = false
    try {
      const { error: signOutError } = await supabase.auth.signOut({ scope: 'local' })
      supabaseLogoutFailed = Boolean(signOutError)
    } catch {
      supabaseLogoutFailed = true
    }

    if (apiLogoutError) {
      throw apiLogoutError
    }

    setUser(null)
    setStatus('anonymous')
    if (supabaseLogoutFailed) {
      throw new Error('The application session ended, but the Supabase session could not be cleared.')
    }
  }

  if (location.pathname === '/auth/callback') {
    return <AuthCallbackPage />
  }
  if (location.pathname === '/auth/set-password') {
    return <PasswordSetupPage />
  }
  if (location.pathname === '/forgot-password') {
    return <ForgotPasswordPage />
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
        element={user && !(location.state as { passwordSetupSuccess?: boolean } | null)?.passwordSetupSuccess
          ? <Navigate to="/copilot" replace />
          : <LoginPage onLogin={(authenticatedUser) => {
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
