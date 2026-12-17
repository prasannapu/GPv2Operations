import { useState, type FormEvent } from 'react'
import { Link as RouterLink, useLocation } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import LockResetOutlinedIcon from '@mui/icons-material/LockResetOutlined'
import Paper from '@mui/material/Paper'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import Stack from '../components/Flex'
import { supabase } from '../auth/supabaseClient'

const passwordResetRedirectTo = 'http://localhost:5199/auth/callback'
const genericSuccessMessage = 'If this email is registered, you will receive a password reset link.'

export default function ForgotPasswordPage() {
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [status, setStatus] = useState<'idle' | 'submitting' | 'sent' | 'error'>('idle')

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setStatus('submitting')

    try {
      const { error } = await supabase.auth.resetPasswordForEmail(email.trim(), {
        redirectTo: passwordResetRedirectTo,
      })
      setStatus(error ? 'error' : 'sent')
    } catch {
      setStatus('error')
    }
  }

  const submitting = status === 'submitting'

  return (
    <Box sx={{ minHeight: '100svh', display: 'grid', placeItems: 'center', p: { xs: 2, sm: 3 }, bgcolor: '#F8FAFC' }}>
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
              <LockResetOutlinedIcon fontSize="small" />
            </Box>
            <Typography variant="h5" component="h1" sx={{ color: '#F8FAFC', fontWeight: 740 }}>
              Reset your password
            </Typography>
            <Typography variant="body2" sx={{ mt: 0.75, color: '#A8B5C9' }}>
              Enter your work email and we’ll send a reset link if an account is registered.
            </Typography>
          </Box>

          {status === 'sent' && (
            <Alert severity="success">{genericSuccessMessage}</Alert>
          )}
          {status === 'error' && (
            <Alert severity="error">
              We couldn’t process the reset request. Please try again later.
            </Alert>
          )}

          {status !== 'sent' && (
            <Box component="form" onSubmit={(event) => void handleSubmit(event)}>
              <Stack spacing={1.5}>
                <TextField
                  required
                  fullWidth
                  type="email"
                  label="Email"
                  placeholder="name@company.com"
                  autoComplete="email"
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                  disabled={submitting}
                  sx={darkFieldSx}
                />
                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={submitting}
                  sx={{
                    minHeight: 46,
                    bgcolor: '#2563EB',
                    color: '#fff',
                    fontWeight: 700,
                    '&:hover': { bgcolor: '#1D4ED8' },
                    '&.Mui-disabled': { color: '#94A3B8', bgcolor: '#334155' },
                  }}
                >
                  {submitting ? <CircularProgress size={22} color="inherit" /> : 'Reset Password'}
                </Button>
              </Stack>
            </Box>
          )}

          <Button
            component={RouterLink}
            to="/login"
            state={location.state}
            variant="text"
            sx={{
              alignSelf: 'center',
              color: '#93C5FD',
              textTransform: 'none',
              textDecoration: 'underline',
              '&:hover': { bgcolor: 'rgba(147,197,253,0.08)', textDecoration: 'underline' },
            }}
          >
            Back to sign in
          </Button>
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
