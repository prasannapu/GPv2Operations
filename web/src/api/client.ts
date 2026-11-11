import type {
  AutomationDiscovery,
  KnowledgeHub,
  OperationsDashboard,
  OperationsIntelligence,
  OperationsModuleCard,
  OperationsModuleDetail,
  OperationsQuickSelect,
  OperationsThemeExplorer,
  OperationsTriageResult,
  P1CommandCenter,
  ThemeQuery,
} from './types'

const API_BASE = (import.meta.env.VITE_API_BASE as string | undefined) ?? ''

export class ApiError extends Error {
  readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

let csrfToken: string | null = null

async function getCsrfToken(): Promise<string> {
  if (csrfToken) return csrfToken
  const response = await fetch(`${API_BASE}/api/auth/csrf`, { credentials: 'include' })
  if (!response.ok) throw new ApiError(`Could not initialize a secure session (${response.status})`, response.status)
  const body = (await response.json()) as { requestToken: string }
  csrfToken = body.requestToken
  return csrfToken
}

function buildQuery(params: object | undefined): string {
  if (!params) return ''
  const search = new URLSearchParams()
  Object.entries(params as Record<string, unknown>).forEach(([key, value]) => {
    if (value === undefined || value === null || value === '') return
    search.append(key, String(value))
  })
  const qs = search.toString()
  return qs ? `?${qs}` : ''
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const method = (init?.method ?? 'GET').toUpperCase()
  const headers = new Headers(init?.headers)
  if (init?.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }
  if (!['GET', 'HEAD', 'OPTIONS'].includes(method)) {
    headers.set('X-CSRF-TOKEN', await getCsrfToken())
  }

  const response = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers,
    credentials: 'include',
  })
  if (!response.ok) {
    let detail = `Request failed (${response.status})`
    try {
      const body = await response.json() as { title?: string; detail?: string; error?: string }
      detail = body.title ?? body.detail ?? body.error ?? detail
    } catch {
      try {
        detail = await response.text() || detail
      } catch {
        // Keep the status-based message if the response body cannot be read.
      }
    }
    if (response.status === 401 && !['/api/auth/login', '/api/auth/csrf'].includes(path)) {
      window.dispatchEvent(new Event('auth-expired'))
    }
    throw new ApiError(detail, response.status)
  }
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export interface AuthenticatedUser {
  username: string
}

export const authApi = {
  currentUser: () => request<AuthenticatedUser>('/api/auth/me'),
  login: async (username: string, password: string) => {
    const user = await request<AuthenticatedUser>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    })
    csrfToken = null
    await getCsrfToken()
    return user
  },
  logout: async () => {
    await request<void>('/api/auth/logout', { method: 'POST' })
    csrfToken = null
  },
}

export const api = {
  getDashboard: () => request<OperationsDashboard>('/api/operations/dashboard'),
  getModules: () => request<OperationsModuleCard[]>('/api/operations/modules'),
  getModule: (key: string) => request<OperationsModuleDetail>(`/api/operations/modules/${encodeURIComponent(key)}`),
  getThemes: (params: ThemeQuery) =>
    request<OperationsThemeExplorer>(`/api/operations/themes${buildQuery(params)}`),
  getIntelligence: () => request<OperationsIntelligence>('/api/operations/intelligence'),
  getAutomation: () => request<AutomationDiscovery>('/api/operations/automation'),
  getP1: (module?: string) => request<P1CommandCenter>(`/api/operations/p1${buildQuery({ module })}`),
  getKnowledge: () => request<KnowledgeHub>('/api/operations/knowledge'),
  getTriageQuickSelect: () => request<OperationsQuickSelect[]>('/api/operations/triage/quick-select'),
  triage: (description: string, moduleKey?: string) =>
    request<OperationsTriageResult>('/api/operations/triage', {
      method: 'POST',
      body: JSON.stringify({ description, moduleKey }),
    }),
}
