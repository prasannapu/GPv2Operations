import { useState, type FormEvent } from 'react'
import { Link as RouterLink, useLocation, useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import IconButton from '@mui/material/IconButton'
import InputAdornment from '@mui/material/InputAdornment'
import Paper from '@mui/material/Paper'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import CheckCircleOutlineRoundedIcon from '@mui/icons-material/CheckCircleOutlineRounded'
import FactCheckOutlinedIcon from '@mui/icons-material/FactCheckOutlined'
import VisibilityOffOutlinedIcon from '@mui/icons-material/VisibilityOffOutlined'
import VisibilityOutlinedIcon from '@mui/icons-material/VisibilityOutlined'
import KeyOutlinedIcon from '@mui/icons-material/KeyOutlined'
import LockOutlinedIcon from '@mui/icons-material/LockOutlined'
import OutlinedFlagRoundedIcon from '@mui/icons-material/OutlinedFlagRounded'
import QueryStatsOutlinedIcon from '@mui/icons-material/QueryStatsOutlined'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import { ApiError, authApi, type AuthenticatedUser } from '../api/client'
import Stack from '../components/Flex'
import { supabase } from '../auth/supabaseClient'

const lifecycleSteps = [
  { title: 'Investigate', icon: SearchRoundedIcon },
  { title: 'Validate', icon: FactCheckOutlinedIcon },
  { title: 'Escalate', icon: OutlinedFlagRoundedIcon },
  { title: 'Resolve', icon: CheckCircleOutlineRoundedIcon },
  { title: 'Improve', icon: AutoAwesomeOutlinedIcon },
]

export default function LoginPage({ onLogin }: { onLogin: (user: AuthenticatedUser) => void }) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [error, setError] = useState('')
  const [showHelp, setShowHelp] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const location = useLocation()
  const navigate = useNavigate()
  const passwordSetupSuccess =
    (location.state as { passwordSetupSuccess?: boolean } | null)?.passwordSetupSuccess === true

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    setSubmitting(true)
    let providerSessionEstablished = false
    try {
      const { data, error: supabaseError } = await supabase.auth.signInWithPassword({
        email: username.trim(),
        password,
      })
      if (supabaseError || !data.session) {
        setError('The email or password is incorrect.')
        return
      }

      providerSessionEstablished = true
      const user = await authApi.exchangeSupabaseSession(data.session.access_token)
      onLogin(user)
      const from = (location.state as { from?: { pathname?: string } } | null)?.from?.pathname
      navigate(from?.startsWith('/') && from !== '/login' ? from : '/dashboard', { replace: true })
    } catch (loginError) {
      let cleanupSucceeded = true
      if (providerSessionEstablished) {
        try {
          const { error: signOutError } = await supabase.auth.signOut({ scope: 'local' })
          cleanupSucceeded = !signOutError
        } catch {
          cleanupSucceeded = false
        }
      }

      const message = loginError instanceof ApiError && loginError.status === 401
        ? 'The email or password is incorrect.'
        : loginError instanceof ApiError && loginError.status === 503
          ? 'The sign-in service is temporarily unavailable. Please try again.'
          : 'Could not establish your application session. Please try again.'
      setError(cleanupSucceeded
        ? message
        : `${message} The temporary sign-in session could not be cleared; reload the page before retrying.`)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Box
      sx={{
        minHeight: '100svh',
        height: 'auto',
        display: 'grid',
        gridTemplateColumns: '1fr',
        color: '#172B4D',
        background: '#F8FAFC',
        position: 'relative',
        overflowX: 'hidden',
        overflowY: 'auto',
        '@media (min-width: 700px)': {
          height: '100dvh',
          gridTemplateColumns: 'minmax(0, 1fr) minmax(320px, 0.8fr)',
          gridTemplateRows: 'minmax(0, 1fr)',
          overflowY: 'hidden',
        },
        '&:after': {
          content: '""',
          position: 'absolute',
          width: 380,
          height: 380,
          borderRadius: '50%',
          left: '8%',
          top: '-260px',
          pointerEvents: 'none',
          background: 'rgba(37,99,235,0.055)',
          filter: 'blur(90px)',
        },
      }}
    >
      <Box
        component="section"
        aria-label="Operations platform overview"
        sx={{
          position: 'relative',
          zIndex: 1,
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'center',
          minWidth: 0,
          minHeight: 0,
          px: { xs: 3, sm: 2, lg: 7, xl: 9 },
          py: { xs: 3, sm: 'clamp(8px, 1.6vh, 18px)', lg: 'clamp(12px, 2.5vh, 30px)' },
          '@media (max-height: 600px)': {
            justifyContent: 'flex-start',
            overflowY: 'auto',
          },
        }}
      >
        <Stack sx={{
          width: '100%',
          maxWidth: 760,
          mx: 'auto',
          minHeight: 0,
          gap: { xs: 2, sm: 2.25, lg: 2.5 },
          '@media (max-height: 700px)': { gap: 1.25 },
        }}>
          <Stack direction="row" spacing={1.5} alignItems="center">
            <Box sx={{
              width: 44, height: 44, display: 'grid', placeItems: 'center', borderRadius: 2,
              color: '#2563EB', bgcolor: '#EFF6FF', border: '1px solid #DBEAFE',
            }}>
              <QueryStatsOutlinedIcon />
            </Box>
            <Box
              sx={{
                px: 1.25,
                py: 0.45,
                borderRadius: 999,
                bgcolor: '#EFF6FF',
                border: '1px solid #DBEAFE',
              }}
            >
              <Typography sx={{ color: '#2563EB', fontSize: '0.65rem', fontWeight: 800, letterSpacing: '0.12em' }}>
                GPV2 OPERATIONS
              </Typography>
            </Box>
          </Stack>

          <Box>
            <Typography
              component="h1"
              sx={{
                maxWidth: 650,
                fontSize: { xs: '2rem', sm: '2.5rem', xl: '3rem' },
                fontWeight: 750,
                lineHeight: 1.12,
                letterSpacing: '-0.04em',
                color: '#0F172A',
                '@media (max-height: 760px)': {
                  fontSize: { xs: '1.8rem', sm: '2.15rem' },
                  lineHeight: 1.08,
                },
              }}
            >
              GPv2 Operations Intelligence
            </Typography>
            <Typography
              sx={{
                mt: 1.25,
                maxWidth: 590,
                fontSize: '0.875rem',
                lineHeight: 1.55,
                color: '#52637A',
                '@media (max-height: 700px)': { mt: 0.75, fontSize: '0.88rem', lineHeight: 1.35 },
              }}
            >
              Investigate faster. Resolve smarter.
            </Typography>
          </Box>

          <Box>
            <Typography sx={{ mb: 1, color: '#334155', fontSize: '0.86rem', fontWeight: 650 }}>
              Supporting incident investigation through:
            </Typography>
            <Box
              component="ul"
              sx={{
                display: 'grid',
                gridTemplateColumns: { xs: '1fr 1fr', sm: 'repeat(2, minmax(0, 1fr))' },
                columnGap: 2,
                rowGap: 0.65,
                m: 0,
                pl: 2.25,
                color: '#52637A',
                fontSize: '0.82rem',
                lineHeight: 1.4,
                '& li::marker': { color: '#2563EB' },
              }}
            >
              <li>Incident intelligence</li>
              <li>Knowledge-driven troubleshooting</li>
              <li>Guided investigation playbooks</li>
              <li>Faster resolution and escalation</li>
            </Box>
          </Box>

          <LifecycleFlow />

          <Typography variant="caption" sx={{ color: '#7B8AA0', fontSize: '0.75rem', lineHeight: 1.5 }}>
            Built from support investigation patterns and operational intelligence.
          </Typography>
        </Stack>
      </Box>

      <Box
        component="section"
        aria-label="Sign in"
        sx={{
          position: 'relative',
          zIndex: 1,
          display: 'grid',
          placeItems: 'center',
          py: { xs: 3, sm: 'clamp(8px, 1.4vh, 14px)', md: 'clamp(10px, 2vh, 24px)' },
          px: { xs: 2.5, sm: 1.5, md: 4, lg: 6 },
          bgcolor: { xs: 'transparent', md: '#F1F5F9' },
          borderLeft: { md: '1px solid #E2E8F0' },
          backgroundImage: 'linear-gradient(145deg, rgba(255,255,255,0.72), rgba(226,232,240,0.48))',
          '@media (max-height: 480px)': { py: 0.5 },
        }}
      >
        <Paper
          elevation={0}
          sx={{
            width: '100%',
            maxWidth: 386,
            p: { xs: 2.5, sm: 'clamp(18px, 2.6vh, 26px)' },
            color: '#E2E8F0',
            bgcolor: 'rgba(15,23,42,0.96)',
            background: 'linear-gradient(145deg, rgba(30,41,59,0.98), rgba(15,23,42,0.98))',
            border: '1px solid rgba(148,163,184,0.22)',
            borderRadius: 3,
            boxShadow: '0 28px 80px rgba(0,0,0,0.3)',
            backdropFilter: 'blur(24px)',
            '@media (max-height: 480px)': { p: 1 },
          }}
        >
          <Stack spacing={{ xs: 1.5, sm: 'clamp(8px, 1.1vh, 12px)' }} sx={{
            '@media (max-height: 480px)': { gap: '4px !important' },
          }}>
            <Box>
              <Box sx={{
                width: 42, height: 42, display: 'grid', placeItems: 'center', borderRadius: 1.75, mb: 2,
                color: '#BFDBFE', bgcolor: 'rgba(37,99,235,0.18)', border: '1px solid rgba(96,165,250,0.26)',
                '@media (max-height: 480px)': { width: 28, height: 28, mb: 0.5 },
              }}>
                <LockOutlinedIcon fontSize="small" />
              </Box>
              <Typography variant="h5" sx={{ mb: 0.75, color: '#F8FAFC', fontWeight: 740, letterSpacing: '-0.02em' }}>
                Welcome to GPv2
              </Typography>
              <Typography variant="body2" sx={{ color: '#A8B5C9', '@media (max-height: 480px)': { display: 'none' } }}>
                Sign in to access your operations workspace.
              </Typography>
            </Box>

            {error && <Alert severity="error" sx={{
              bgcolor: 'rgba(127,29,29,0.28)', color: '#FECACA',
              border: '1px solid rgba(248,113,113,0.3)',
              '& .MuiAlert-icon': { color: '#FCA5A5' },
            }}>{error}</Alert>}
            {passwordSetupSuccess && (
              <Alert severity="success">
                Your password has been set. You can now sign in.
              </Alert>
            )}

            <Box component="form" onSubmit={(event) => void handleSubmit(event)}>
              <Stack spacing={1.5}>
                <TextField
                  autoFocus
                  required
                  fullWidth
                  autoComplete="username"
                  label="Email"
                  placeholder="name@company.com"
                  value={username}
                  onChange={(event) => setUsername(event.target.value)}
                  slotProps={{ inputLabel: { shrink: true },
                    input: {
                      startAdornment: <InputAdornment position="start"><Typography variant="body2" sx={{ color: '#CBD5E1' }}>@</Typography></InputAdornment>,
                    },
                  }}
                  sx={darkFieldSx}
                />
                <TextField
                  required
                  fullWidth
                  autoComplete="current-password"
                  label="Password"
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  slotProps={{
                    inputLabel: { shrink: true },
                    input: {
                      startAdornment: <InputAdornment position="start"><KeyOutlinedIcon sx={{ fontSize: 18, color: '#CBD5E1' }} /></InputAdornment>,
                      endAdornment: (
                        <InputAdornment position="end">
                          <IconButton
                            aria-label={showPassword ? 'Hide password' : 'Show password'}
                            onClick={() => setShowPassword((visible) => !visible)}
                            edge="end"
                            size="small"
                            sx={{ color: '#CBD5E1' }}
                          >
                            {showPassword ? <VisibilityOffOutlinedIcon /> : <VisibilityOutlinedIcon />}
                          </IconButton>
                        </InputAdornment>
                      ),
                    },
                  }}
                  sx={darkFieldSx}
                />
                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={submitting}
                  endIcon={!submitting && <ArrowForwardRoundedIcon />}
                  sx={{
                    minHeight: 46,
                    bgcolor: '#2563EB',
                    color: '#fff',
                    fontWeight: 700,
                    '&:hover': { bgcolor: '#1D4ED8' },
                    '&.Mui-disabled': { color: '#94A3B8', bgcolor: '#334155' },
                  }}
                >
                  {submitting ? <CircularProgress size={22} color="inherit" /> : 'Sign In'}
                </Button>
              </Stack>
            </Box>

            <Button
              component={RouterLink}
              to="/forgot-password"
              state={location.state}
              size="small"
              variant="text"
              sx={{
                alignSelf: 'center',
                color: '#93C5FD',
                textTransform: 'none',
                textDecoration: 'underline',
                '&:hover': { bgcolor: 'rgba(147,197,253,0.08)', textDecoration: 'underline' },
              }}
            >
              Forgot Password?
            </Button>

            <Typography variant="caption" sx={{ color: '#A8B5C9', textAlign: 'center' }}>
              Use your Praval work account to continue.
            </Typography>

            <Box sx={{ textAlign: 'center' }}>
              <Button
                type="button"
                size="small"
                variant="text"
                aria-expanded={showHelp}
                onClick={() => setShowHelp((visible) => !visible)}
                sx={{
                  minHeight: 30,
                  color: '#93C5FD',
                  textTransform: 'none',
                  textDecoration: 'underline',
                  '&:hover': { bgcolor: 'rgba(147,197,253,0.08)', textDecoration: 'underline' },
                }}
              >
                Need help?
              </Button>
              {showHelp && (
                <Typography role="status" variant="caption" sx={{ display: 'block', mt: 0.5, color: '#CBD5E1' }}>
                  For sign-in assistance, contact your GPv2 administrator.
                </Typography>
              )}
            </Box>

          </Stack>
        </Paper>
      </Box>
    </Box>
  )
}

function LifecycleFlow() {
  return (
    <Box
      component="section"
      aria-label="Support lifecycle"
      sx={{
        width: '100%',
        maxWidth: 700,
        mt: { xs: 0.5, sm: 1, lg: 1.5 },
        '@keyframes lifecycleArrowProgress': {
          '0%, 100%': { transform: 'translateX(0)' },
          '50%': { transform: 'translateX(4px)' },
        },
      }}
    >
      <Box
        component="ol"
        sx={{
          m: 0,
          p: 0,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          listStyle: 'none',
          gap: 0.25,
          '&:hover .lifecycle-connector': {
            animation: 'lifecycleArrowProgress 700ms ease-in-out both',
          },
          '&:hover li:nth-of-type(2) .lifecycle-connector': { animationDelay: '100ms' },
          '&:hover li:nth-of-type(3) .lifecycle-connector': { animationDelay: '200ms' },
          '&:hover li:nth-of-type(4) .lifecycle-connector': { animationDelay: '300ms' },
          '@media (prefers-reduced-motion: reduce)': {
            '&:hover .lifecycle-connector': { animation: 'none' },
          },
        }}
      >
        {lifecycleSteps.map(({ title, icon: Icon }, index) => (
          <Box
            component="li"
            key={title}
            sx={{
              display: 'flex',
              alignItems: 'center',
              minWidth: 0,
              flex: 1,
              justifyContent: 'center',
            }}
          >
            <Stack
              alignItems="center"
              spacing={0.5}
              sx={{
                minWidth: 0,
                color: '#475569',
                '@media (max-width: 800px)': { spacing: 0.5 },
              }}
            >
              <Box
                sx={{
                  width: 34,
                  height: 34,
                  display: 'grid',
                  placeItems: 'center',
                  borderRadius: '50%',
                  color: '#2563EB',
                  bgcolor: '#EFF6FF',
                  border: '1px solid #DBEAFE',
                }}
              >
                <Icon sx={{ fontSize: 17 }} />
              </Box>
              <Typography
                sx={{
                  color: '#475569',
                  fontSize: { xs: '0.63rem', sm: '0.72rem' },
                  fontWeight: 600,
                  whiteSpace: 'nowrap',
                }}
              >
                {title}
              </Typography>
            </Stack>
            {index < lifecycleSteps.length - 1 && (
              <Typography
                component="span"
                aria-hidden="true"
                className="lifecycle-connector"
                sx={{
                  flexShrink: 0,
                  mx: { xs: -0.5, sm: 0 },
                  color: '#2563EB',
                  fontSize: { xs: '1.15rem', sm: '1.35rem' },
                  fontWeight: 700,
                  lineHeight: 1,
                  transition: 'transform 180ms ease',
                }}
              >
                →
              </Typography>
            )}
          </Box>
        ))}
      </Box>
    </Box>
  )
}

const darkFieldSx = {
  '& .MuiInputLabel-root': { color: '#CBD5E1' },
  '& .MuiInputLabel-root.Mui-focused': { color: '#93C5FD' },
  '& .MuiInputLabel-root.MuiInputLabel-shrink': {
    px: 0.5,
    bgcolor: '#1E293B',
  },
  '& .MuiOutlinedInput-root': {
    minHeight: 48,
    color: '#F1F5F9',
    bgcolor: 'rgba(15,23,42,0.52)',
    '& fieldset': { borderColor: 'rgba(148,163,184,0.28)' },
    '&:hover fieldset': { borderColor: 'rgba(148,163,184,0.52)' },
    '&.Mui-focused fieldset': { borderColor: '#3B82F6' },
  },
  '& input::placeholder': { color: '#718198', opacity: 1 },
}
