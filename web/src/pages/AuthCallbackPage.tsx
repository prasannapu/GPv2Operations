import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import Paper from '@mui/material/Paper'
import Typography from '@mui/material/Typography'
import {
  authorizePasswordSetup,
  clearPasswordSetupAuthorization,
} from '../auth/passwordSetupFlow'
import { supabase } from '../auth/supabaseClient'

type PasswordLinkType = 'invite' | 'recovery'

function isPasswordLinkType(type: string | null): type is PasswordLinkType {
  return type === 'invite' || type === 'recovery'
}

function getCallbackParameters() {
  const query = new URLSearchParams(window.location.search)
  const fragment = new URLSearchParams(window.location.hash.replace(/^#/, ''))

  return {
    query,
    fragment,
    tokenHash: query.get('token_hash') ?? fragment.get('token_hash'),
    type: query.get('type') ?? fragment.get('type'),
    hasAuthorizationCode: Boolean(query.get('code') ?? fragment.get('code')),
    hasSessionTokens: Boolean(
      query.get('access_token') ??
      query.get('refresh_token') ??
      fragment.get('access_token') ??
      fragment.get('refresh_token'),
    ),
    hasProviderError: ['error', 'error_description'].some(
      (key) => query.has(key) || fragment.has(key),
    ),
  }
}

function clearCallbackUrl() {
  window.history.replaceState(window.history.state, document.title, window.location.pathname)
}

export default function AuthCallbackPage() {
  const navigate = useNavigate()
  const processed = useRef(false)
  const [error, setError] = useState('')

  useEffect(() => {
    if (processed.current) return
    processed.current = true

    async function processCallback() {
      try {
        clearPasswordSetupAuthorization()
        const callback = getCallbackParameters()

        if (callback.hasProviderError) {
          clearCallbackUrl()
          setError('This invitation or recovery link is invalid or has expired. Request a new email link.')
          return
        }

        if (callback.tokenHash) {
          if (!isPasswordLinkType(callback.type)) {
            clearCallbackUrl()
            setError('This invitation or recovery link is invalid. Request a new email link.')
            return
          }

          clearCallbackUrl()
          const { data, error: verificationError } = await supabase.auth.verifyOtp({
            token_hash: callback.tokenHash,
            type: callback.type,
          })

          if (verificationError || !data.session?.user.id) {
            setError('This invitation or recovery link is invalid or has expired. Request a new email link.')
            return
          }

          authorizePasswordSetup()
          navigate('/auth/set-password', { replace: true })
          return
        }

        if (callback.type && !isPasswordLinkType(callback.type)) {
          clearCallbackUrl()
          setError('This link is not an invitation or password recovery link.')
          return
        }
        if (callback.hasSessionTokens && !isPasswordLinkType(callback.type)) {
          clearCallbackUrl()
          setError('This link is not an invitation or password recovery link.')
          return
        }

        // detectSessionInUrl handles a PKCE code during client initialization.
        const { data, error: sessionError } = await supabase.auth.getSession()
        clearCallbackUrl()

        if (sessionError || !data.session?.user.id) {
          setError(callback.hasAuthorizationCode
            ? 'This invitation or recovery link is invalid or has expired. Request a new email link.'
            : 'No active Supabase session was found. Open the latest invitation or recovery email link.')
          return
        }

        authorizePasswordSetup()
        navigate('/auth/set-password', { replace: true })
      } catch {
        clearPasswordSetupAuthorization()
        clearCallbackUrl()
        setError('This invitation or recovery link could not be verified. Request a new email link.')
      }
    }

    void processCallback()
  }, [navigate])

  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', p: 3, bgcolor: '#F8FAFC' }}>
      <Paper elevation={0} sx={{ width: '100%', maxWidth: 440, p: 4, border: '1px solid #E2E8F0', borderRadius: 3 }}>
        <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 2 }}>
          <Typography variant="h5" component="h1" sx={{ fontWeight: 700, textAlign: 'center' }}>
            Verify your link
          </Typography>
          {error ? (
            <>
              <Alert severity="error" sx={{ width: '100%' }}>{error}</Alert>
              <Button variant="contained" onClick={() => navigate('/login', { replace: true })}>
                Return to sign in
              </Button>
            </>
          ) : (
            <>
              <CircularProgress aria-label="Verifying invitation or recovery link" />
              <Typography color="text.secondary" sx={{ textAlign: 'center' }}>
                Checking your invitation or recovery link…
              </Typography>
            </>
          )}
        </Box>
      </Paper>
    </Box>
  )
}
