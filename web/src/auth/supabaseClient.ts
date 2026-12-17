import { createClient } from '@supabase/supabase-js'

const configuredSupabaseUrl = import.meta.env.VITE_SUPABASE_URL
const supabasePublishableKey = import.meta.env.VITE_SUPABASE_PUBLISHABLE_KEY

if (!configuredSupabaseUrl || !supabasePublishableKey) {
  throw new Error(
    'VITE_SUPABASE_URL and VITE_SUPABASE_PUBLISHABLE_KEY must be configured.',
  )
}

const supabaseUrl = configuredSupabaseUrl
  .trim()
  .replace(/\/+$/, '')
  .replace(/\/rest\/v1$/i, '')

if (!supabaseUrl) {
  throw new Error('VITE_SUPABASE_URL must be a Supabase project base URL.')
}

export const supabase = createClient(supabaseUrl, supabasePublishableKey, {
  auth: {
    persistSession: true,
    autoRefreshToken: true,
    detectSessionInUrl: true,
  },
})
