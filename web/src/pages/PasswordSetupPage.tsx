import { useEffect, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import LockOutlinedIcon from '@mui/icons-material/LockOutlined'
import Paper from '@mui/material/Paper'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import Stack from '../components/Flex'
import {
  clearPasswordSetupAuthorization,
  hasPasswordSetupAuthorization,
} from '../auth/passwordSetupFlow'
import { supabase } from '../auth/supabaseClient'

type PageState = 'checking' | 'invalid' | 'ready' | 'updating' | 'signing-out' | 'sign-out-failed'

function isExpiredSessionError(status: number | undefined): boolean {
  return status === 401
}

export default function PasswordSetupPage() {
  const navigate = useNavigate()
  const [pageState, setPageState] = useState<PageState>('checking')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true

    async function verifySession() {
      try {
        if (!hasPasswordSetupAuthorization()) {
          setPageState('invalid')
          setError('Open the invitation or password recovery link to continue.')
          return
        }

        const { data, error: sessionError } = await supabase.auth.getSession()
        if (!active) return

        if (sessionError || !data.session?.user.id) {
          clearPasswordSetupAuthorization()
          setPageState('invalid')
          setError('Your invitation or recovery session has expired. Request a new email link.')
          return
        }

        setPageState('ready')
      } catch {
        if (!active) return
        clearPasswordSetupAuthorization()
        setPageState('invalid')
        setError('Your invitation or recovery session could not be verified. Request a new email link.')
      }
    }

    void verifySession()
    return () => {
      active = false
    }
  }, [])

  async function finishSetupSession() {
    setPageState('signing-out')
    try {
      const { error: signOutError } = await supabase.auth.signOut({ scope: 'local' })
      if (signOutError) {
        setPageState('sign-out-failed')
        setError('Your password was updated, but the temporary session could not be closed. Try signing out again.')
        return
      }

      clearPasswordSetupAuthorization()
      setPageState('ready')
      navigate('/login', {
        replace: true,
        state: { passwordSetupSuccess: true },
      })
    } catch {
      setPageState('sign-out-failed')
      setError('Your password was updated, but the temporary session could not be closed. Try signing out again.')
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')

    if (newPassword.length === 0 || confirmPassword.length === 0) {
      setError('Enter and confirm your new password.')
      return
    }
    if (newPassword.length < 12) {
      setError('Your password must be at least 12 characters.')
      return
    }
    if (newPassword !== confirmPassword) {
      setError('The passwords do not match.')
      return
    }

    setPageState('updating')
    try {
      const { data, error: updateError } = await supabase.auth.updateUser({ password: newPassword })
      if (updateError || !data.user?.id) {
        setNewPassword('')
        setConfirmPassword('')
        if (isExpiredSessionError(updateError?.status)) {
          clearPasswordSetupAuthorization()
          setPageState('invalid')
          setError('Your invitation or recovery session has expired. Request a new email link.')
        } else {
          setPageState('ready')
          setError('Your password could not be updated. Check the password requirements and try again.')
        }
        return
      }

      setNewPassword('')
      setConfirmPassword('')
      await finishSetupSession()
    } catch {
      setPageState('ready')
      setError('Your password could not be updated. Check your connection and try again.')
    }
  }

  const busy = pageState === 'checking' || pageState === 'updating' || pageState === 'signing-out'
  const canSubmit = pageState === 'ready' && !busy

  return (
    <Box
      sx={{
        minHeight: '100svh',
        display: 'grid',
        placeItems: 'center',
        p: { xs: 2, sm: 3 },
        bgcolor: '#F8FAFC',
      }}
    >
      <Paper
        elevation={0}
        sx={{
          width: '100%',
          maxWidth: 420,
          p: { xs: 3, sm: 4 },
          color: '#E2E8F0',
          bgcolor: 'rgba(15,23,42,0.98)',
          background: 'linear-gradient(145deg, rgba(30,41,59,0.98), rgba(15,23,42,0.98))',
          border: '1px solid rgba(148,163,184,0.22)',
          borderRadius: 3,
          boxShadow: '0 28px 80px rgba(0,0,0,0.22)',
        }}
      >
        <Stack spacing={2}>
          <Box>
            <Box
              sx={{
                width: 42,
                height: 42,
                display: 'grid',
                placeItems: 'center',
                borderRadius: 1.75,
                mb: 2,
                color: '#BFDBFE',
                bgcolor: 'rgba(37,99,235,0.18)',
                border: '1px solid rgba(96,165,250,0.26)',
              }}
            >
              <LockOutlinedIcon fontSize="small" />
            </Box>
            <Typography variant="h5" component="h1" sx={{ color: '#F8FAFC', fontWeight: 740 }}>
              Set your password
            </Typography>
            <Typography variant="body2" sx={{ mt: 0.75, color: '#A8B5C9' }}>
              Choose a new password for your GPv2 account.
            </Typography>
          </Box>

          {error && (
            <Alert
              severity={pageState === 'invalid' || pageState === 'sign-out-failed' ? 'error' : 'warning'}
              sx={{
                bgcolor: 'rgba(127,29,29,0.28)',
                color: '#FECACA',
                border: '1px solid rgba(248,113,113,0.3)',
                '& .MuiAlert-icon': { color: '#FCA5A5' },
              }}
            >
              {error}
            </Alert>
          )}

          {pageState === 'checking' ? (
            <Box sx={{ display: 'flex', justifyContent: 'center', py: 2 }}>
              <CircularProgress aria-label="Checking password setup session" />
            </Box>
          ) : pageState === 'invalid' ? (
            <Button variant="contained" onClick={() => navigate('/login', { replace: true })}>
              Return to sign in
            </Button>
          ) : pageState === 'sign-out-failed' ? (
            <>
              <Alert severity="success">Your password was updated.</Alert>
              <Button
                variant="contained"
                disabled={busy}
                onClick={() => void finishSetupSession()}
                sx={{ minHeight: 46, bgcolor: '#2563EB', '&:hover': { bgcolor: '#1D4ED8' } }}
              >
                {busy ? <CircularProgress size={22} color="inherit" /> : 'Sign out and continue'}
              </Button>
            </>
          ) : (
            <Box component="form" onSubmit={(event) => void handleSubmit(event)}>
              <Stack spacing={1.5}>
                <TextField
                  required
                  fullWidth
                  label="New Password"
                  type="password"
                  autoComplete="new-password"
                  value={newPassword}
                  onChange={(event) => setNewPassword(event.target.value)}
                  disabled={!canSubmit}
                  sx={darkFieldSx}
                />
                <TextField
                  required
                  fullWidth
                  label="Confirm Password"
                  type="password"
                  autoComplete="new-password"
                  value={confirmPassword}
                  onChange={(event) => setConfirmPassword(event.target.value)}
                  disabled={!canSubmit}
                  sx={darkFieldSx}
                />
                <Typography variant="caption" sx={{ color: '#A8B5C9' }}>
                  Use at least 12 characters.
                </Typography>
                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={!canSubmit}
                  endIcon={!busy && <ArrowForwardRoundedIcon />}
                  sx={{
                    minHeight: 46,
                    bgcolor: '#2563EB',
                    color: '#fff',
                    fontWeight: 700,
                    '&:hover': { bgcolor: '#1D4ED8' },
                    '&.Mui-disabled': { color: '#94A3B8', bgcolor: '#334155' },
                  }}
                >
                  {pageState === 'updating' ? <CircularProgress size={22} color="inherit" /> : 'Set Password'}
                </Button>
              </Stack>
            </Box>
          )}
        </Stack>
      </Paper>
    </Box>
  )
}

const darkFieldSx = {
  '& .MuiInputLabel-root': { color: '#CBD5E1' },
  '& .MuiInputLabel-root.Mui-focused': { color: '#93C5FD' },
  '& .MuiInputLabel-root.MuiInputLabel-shrink': { px: 0.5, bgcolor: '#1E293B' },
  '& .MuiOutlinedInput-root': {
    minHeight: 48,
    color: '#F1F5F9',
    bgcolor: 'rgba(15,23,42,0.52)',
    '& fieldset': { borderColor: 'rgba(148,163,184,0.28)' },
    '&:hover fieldset': { borderColor: 'rgba(148,163,184,0.52)' },
    '&.Mui-focused fieldset': { borderColor: '#3B82F6' },
  },
}
