import type {
  AutomationDiscovery,
  CopilotChatResponse,
  CopilotChatStreamEvent,
  CopilotChatTurn,
  KnowledgeArticleDetails,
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
    if (response.status === 401 && !['/api/auth/login', '/api/auth/session', '/api/auth/csrf'].includes(path)) {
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
  exchangeSupabaseSession: async (accessToken: string) => {
    const user = await request<AuthenticatedUser>('/api/auth/session', {
      method: 'POST',
      headers: { Authorization: `Bearer ${accessToken}` },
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
  getTriageQuickSelect: () => request<OperationsQuickSelect[]>('/api/operations/triage/quick-select'),
  getTriageSuggestions: () => request<string[]>('/api/operations/triage/suggestions'),
  triage: (description: string, moduleKey?: string) =>
    request<OperationsTriageResult>('/api/operations/triage', {
      method: 'POST',
      body: JSON.stringify({ description, moduleKey }),
    }),
  getKnowledgeArticle: (number: string, version?: string, signal?: AbortSignal) =>
    request<KnowledgeArticleDetails>(
      `/api/knowledge/articles/${encodeURIComponent(number)}${buildQuery({ version })}`,
      { signal },
    ),
  startKnowledgeInvestigation: (number: string, version: string, signal?: AbortSignal) =>
    request<OperationsTriageResult>(
      `/api/knowledge/articles/${encodeURIComponent(number)}/investigation${buildQuery({ version })}`,
      { method: 'POST', signal },
    ),
  askCopilot: (message: string, history: CopilotChatTurn[]) =>
    request<CopilotChatResponse>('/api/copilot/ask', {
      method: 'POST',
      body: JSON.stringify({ message, history }),
    }),
  streamCopilot: async (
    message: string,
    history: CopilotChatTurn[],
    onEvent: (event: CopilotChatStreamEvent) => void,
    signal?: AbortSignal,
  ) => {
    const path = '/api/copilot/stream'
    const headers = new Headers({ 'Content-Type': 'application/json' })
    headers.set('X-CSRF-TOKEN', await getCsrfToken())
    const response = await fetch(`${API_BASE}${path}`, {
      method: 'POST',
      headers,
      credentials: 'include',
      body: JSON.stringify({ message, history }),
      signal,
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
      if (response.status === 401) window.dispatchEvent(new Event('auth-expired'))
      throw new ApiError(detail, response.status)
    }

    if (!response.body) throw new ApiError('The Copilot stream was unavailable.', response.status)
    const reader = response.body.getReader()
    const decoder = new TextDecoder()
    let pending = ''
    let receivedCompletion = false

    while (true) {
      const { done, value } = await reader.read()
      pending += decoder.decode(value, { stream: !done })
      let newline = pending.indexOf('\n')
      while (newline >= 0) {
        const line = pending.slice(0, newline).trim()
        pending = pending.slice(newline + 1)
        if (line) {
          const event = JSON.parse(line) as CopilotChatStreamEvent
          if (event.type === 'error') throw new ApiError(event.error ?? 'The Copilot response was interrupted.', 502)
          if (event.type === 'done') receivedCompletion = true
          onEvent(event)
        }
        newline = pending.indexOf('\n')
      }
      if (done) break
    }

    if (pending.trim()) {
      const event = JSON.parse(pending) as CopilotChatStreamEvent
      if (event.type === 'error') throw new ApiError(event.error ?? 'The Copilot response was interrupted.', 502)
      if (event.type === 'done') receivedCompletion = true
      onEvent(event)
    }
    if (!receivedCompletion) throw new ApiError('The Copilot response ended before it was complete. Please try again.', 502)
  },
}
