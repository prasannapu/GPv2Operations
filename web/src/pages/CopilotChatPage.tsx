import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import Alert from '@mui/material/Alert'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import CircularProgress from '@mui/material/CircularProgress'
import Divider from '@mui/material/Divider'
import IconButton from '@mui/material/IconButton'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import AddRoundedIcon from '@mui/icons-material/AddRounded'
import AutoAwesomeRoundedIcon from '@mui/icons-material/AutoAwesomeRounded'
import DeleteOutlineRoundedIcon from '@mui/icons-material/DeleteOutlineRounded'
import SendRoundedIcon from '@mui/icons-material/SendRounded'
import StopRoundedIcon from '@mui/icons-material/StopRounded'
import { alpha } from '@mui/material/styles'
import { ApiError, api } from '../api/client'
import type { CopilotChatSource, CopilotChatTurn } from '../api/types'
import { tokens } from '../theme'

interface ChatMessage extends CopilotChatTurn {
  id: string
  sources?: CopilotChatSource[]
  followUps?: string[]
  stopped?: boolean
}

const starterPrompts = [
  'What are the top automation opportunities?',
  'How should I investigate a GPv2 login issue?',
  'Which support areas need the most attention?',
]

export default function CopilotChatPage() {
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [draft, setDraft] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [model, setModel] = useState('')
  const [responsePhase, setResponsePhase] = useState<'matching' | 'preparing' | 'streaming' | null>(null)
  const bottomRef = useRef<HTMLDivElement>(null)
  const activeRequestRef = useRef<AbortController | null>(null)
  const activeAssistantIdRef = useRef<string | null>(null)
  const progressMessage = responsePhase === 'matching'
    ? 'Finding relevant knowledge and preparing your answer…'
    : responsePhase === 'preparing'
      ? 'Preparing your grounded answer. The local model may take several seconds to start; your answer will stream here as it generates.'
      : 'Copilot is writing…'

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [messages, loading])

  useEffect(() => () => {
    const controller = activeRequestRef.current
    activeRequestRef.current = null
    activeAssistantIdRef.current = null
    controller?.abort()
  }, [])

  async function sendMessage(value: string) {
    const message = value.trim()
    if (!message || loading) return

    const history: CopilotChatTurn[] = messages
      .slice(-8)
      .map(({ role, content }) => ({ role, content }))
    const userMessage: ChatMessage = {
      id: createMessageId(),
      role: 'user',
      content: message,
    }
    const assistantId = createMessageId()
    const controller = new AbortController()
    activeRequestRef.current = controller
    activeAssistantIdRef.current = assistantId

    setMessages((current) => [
      ...current,
      userMessage,
      { id: assistantId, role: 'assistant', content: '' },
    ])
    setDraft('')
    setError('')
    setLoading(true)
    setResponsePhase('matching')
    let responseSources: CopilotChatSource[] = []
    let responseFollowUps: string[] = []
    try {
      await api.streamCopilot(message, history, (event) => {
        if (controller.signal.aborted) return
        if (event.type === 'metadata') {
          setModel(event.model ?? '')
          setResponsePhase('preparing')
          responseSources = event.sources ?? []
          responseFollowUps = event.followUps ?? []
          setMessages((current) => current.map((item) => item.id === assistantId
            ? { ...item, sources: responseSources }
            : item))
        } else if (event.type === 'token' && event.text) {
          setResponsePhase('streaming')
          setMessages((current) => current.map((item) => item.id === assistantId
            ? { ...item, content: item.content + event.text }
            : item))
        } else if (event.type === 'done') {
          setMessages((current) => current.map((item) => item.id === assistantId
            ? { ...item, sources: responseSources, followUps: responseFollowUps }
            : item))
        }
      }, controller.signal)
    } catch (requestError) {
      setMessages((current) => current.filter((item) => item.id !== assistantId || Boolean(item.content)))
      if (!controller.signal.aborted) {
        setError(
          requestError instanceof ApiError
            ? requestError.message
            : requestError instanceof Error
              ? requestError.message
              : 'Could not reach GPv2 Copilot. Please try again.',
        )
      }
    } finally {
      if (activeRequestRef.current === controller) {
        activeRequestRef.current = null
        activeAssistantIdRef.current = null
        setLoading(false)
        setResponsePhase(null)
      }
    }
  }

  function stopGenerating() {
    const controller = activeRequestRef.current
    if (!controller) return

    const assistantId = activeAssistantIdRef.current
    activeRequestRef.current = null
    activeAssistantIdRef.current = null
    controller.abort()
    setMessages((current) => current.flatMap((item) => {
      if (item.id !== assistantId) return [item]
      return item.content ? [{ ...item, stopped: true }] : []
    }))
    setLoading(false)
    setResponsePhase(null)
  }

  function resetConversation(clearDraft: boolean) {
    const controller = activeRequestRef.current
    activeRequestRef.current = null
    activeAssistantIdRef.current = null
    controller?.abort()
    setMessages([])
    if (clearDraft) setDraft('')
    setError('')
    setModel('')
    setLoading(false)
    setResponsePhase(null)
  }

  function submitMessage(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void sendMessage(draft)
  }

  function handleInputKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault()
      void sendMessage(draft)
    }
  }

  return (
    <Box sx={{ maxWidth: 1080, mx: 'auto', py: { xs: 1, md: 2 } }}>
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1.5, mb: 2 }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, minWidth: 0 }}>
          <Avatar
            variant="rounded"
            sx={{
              width: 48,
              height: 48,
              color: '#fff',
              background: `linear-gradient(135deg, ${tokens.primary}, #7C3AED)`,
              boxShadow: `0 8px 22px ${alpha(tokens.primary, 0.22)}`,
            }}
          >
            <AutoAwesomeRoundedIcon />
          </Avatar>
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="h5" sx={{ fontWeight: 800, lineHeight: 1.2 }}>
              GPv2 Copilot
            </Typography>
            <Typography variant="body2" color="text.secondary">
              Ask about incidents, operations, and published knowledge.
            </Typography>
          </Box>
        </Box>
        <Stack direction="row" spacing={0.75} sx={{ alignItems: 'center' }}>
          <Chip
            size="small"
            color="success"
            variant="outlined"
            icon={<AutoAwesomeRoundedIcon />}
            label={model ? `Model · ${model}` : 'Copilot ready'}
            sx={{ display: { xs: 'none', sm: 'flex' } }}
          />
          <Tooltip title="Start a new chat">
            <IconButton
              aria-label="Start a new chat"
              onClick={() => resetConversation(true)}
            >
              <AddRoundedIcon />
            </IconButton>
          </Tooltip>
          {messages.length > 0 && (
            <Tooltip title="Clear chat">
              <IconButton
                aria-label="Clear chat"
                onClick={() => resetConversation(false)}
              >
                <DeleteOutlineRoundedIcon />
              </IconButton>
            </Tooltip>
          )}
        </Stack>
      </Box>

      <Paper
        variant="outlined"
        sx={{
          overflow: 'hidden',
          borderColor: tokens.border,
          boxShadow: '0 12px 36px rgba(15, 23, 42, 0.07)',
        }}
      >
        <Stack
          spacing={2}
          sx={{
            minHeight: { xs: 420, md: 500 },
            maxHeight: { xs: 'calc(100vh - 340px)', md: 'calc(100vh - 360px)' },
            overflowY: 'auto',
            p: { xs: 1.5, md: 3 },
            bgcolor: '#F8FAFC',
          }}
        >
          {messages.length === 0 ? (
            <WelcomePanel onSelectPrompt={(prompt) => void sendMessage(prompt)} />
          ) : (
            messages.map((message) => (
              <MessageBubble
                key={message.id}
                message={message}
                loadingText={loading && !message.content ? progressMessage : undefined}
                onFollowUp={(prompt) => void sendMessage(prompt)}
              />
            ))
          )}
          {loading && responsePhase === 'streaming' && (
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.25, color: 'text.secondary' }} aria-live="polite">
              <CircularProgress size={18} />
              <Typography variant="body2">{progressMessage}</Typography>
            </Box>
          )}
          <Box ref={bottomRef} />
        </Stack>

        <Divider />
        <Box component="form" onSubmit={submitMessage} sx={{ p: { xs: 1.25, md: 2 }, bgcolor: '#fff' }}>
          {error && <Alert severity="error" sx={{ mb: 1.25 }}>{error}</Alert>}
          <Box sx={{ display: 'flex', alignItems: 'flex-end', gap: 1 }}>
            <TextField
              fullWidth
              multiline
              minRows={1}
              maxRows={5}
              label="Ask GPv2 Copilot"
              placeholder="Ask a question about an operational issue or KB…"
              value={draft}
              onChange={(event) => setDraft(event.target.value)}
              onKeyDown={handleInputKeyDown}
              slotProps={{ htmlInput: { maxLength: 2000 } }}
              disabled={loading}
            />
            {loading ? (
              <Button
                type="button"
                variant="outlined"
                color="error"
                aria-label="Stop generating response"
                onClick={stopGenerating}
                startIcon={<StopRoundedIcon />}
                sx={{ minWidth: 88, height: 48, flexShrink: 0 }}
              >
                Stop
              </Button>
            ) : (
              <Button
                type="submit"
                variant="contained"
                aria-label="Send message"
                disabled={draft.trim().length < 2}
                sx={{ minWidth: 48, width: 48, height: 48, px: 0, flexShrink: 0 }}
              >
                <SendRoundedIcon />
              </Button>
            )}
          </Box>
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.8, textAlign: 'center' }}>
            Answers use the configured Copilot provider and relevant app data. Verify important actions against the linked KB.
          </Typography>
        </Box>
      </Paper>
    </Box>
  )
}

function WelcomePanel({ onSelectPrompt }: { onSelectPrompt: (prompt: string) => void }) {
  return (
    <Box sx={{ display: 'grid', alignContent: 'center', flexGrow: 1, maxWidth: 720, mx: 'auto', py: 2 }}>
      <Box sx={{ textAlign: 'center', mb: 3 }}>
        <Avatar
          sx={{
            width: 58,
            height: 58,
            mx: 'auto',
            mb: 1.5,
            color: tokens.primary,
            bgcolor: alpha(tokens.primary, 0.1),
          }}
        >
          <AutoAwesomeRoundedIcon />
        </Avatar>
        <Typography variant="h5" sx={{ fontWeight: 800, mb: 0.75 }}>How can I help?</Typography>
        <Typography variant="body2" color="text.secondary">
          I can summarize support patterns and find relevant GPv2 investigation guidance.
        </Typography>
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, minmax(0, 1fr))' }, gap: 1 }}>
        {starterPrompts.map((prompt) => (
          <Button
            key={prompt}
            variant="outlined"
            onClick={() => onSelectPrompt(prompt)}
            sx={{
              justifyContent: 'flex-start',
              alignItems: 'flex-start',
              textAlign: 'left',
              textTransform: 'none',
              minHeight: 78,
              p: 1.25,
              bgcolor: '#fff',
              borderColor: tokens.border,
            }}
          >
            <Typography variant="body2" sx={{ fontWeight: 650 }}>{prompt}</Typography>
          </Button>
        ))}
      </Box>
    </Box>
  )
}

function MessageBubble({
  message,
  loadingText,
  onFollowUp,
}: {
  message: ChatMessage
  loadingText?: string
  onFollowUp: (prompt: string) => void
}) {
  const isAssistant = message.role === 'assistant'
  return (
    <Box sx={{ display: 'flex', justifyContent: isAssistant ? 'flex-start' : 'flex-end', gap: 1, alignItems: 'flex-start' }}>
      {isAssistant && (
        <Avatar sx={{ width: 32, height: 32, bgcolor: alpha(tokens.primary, 0.12), color: tokens.primary }}>
          <AutoAwesomeRoundedIcon sx={{ fontSize: 18 }} />
        </Avatar>
      )}
      <Box sx={{ maxWidth: { xs: '90%', md: '82%' }, minWidth: 0 }}>
        <Paper
          variant="outlined"
          sx={{
            p: { xs: 1.25, md: 1.75 },
            borderColor: isAssistant ? tokens.border : alpha(tokens.primary, 0.2),
            bgcolor: isAssistant ? '#fff' : alpha(tokens.primary, 0.07),
            borderRadius: isAssistant ? '4px 16px 16px 16px' : '16px 4px 16px 16px',
          }}
        >
          {message.content
            ? (
              <Typography
                variant="body2"
                aria-live={isAssistant ? 'polite' : undefined}
                sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere', lineHeight: 1.7 }}
              >
                {message.content.replace(/\*\*(.*?)\*\*/g, '$1')}
              </Typography>
            )
            : (
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }} aria-live="polite">
                <CircularProgress size={14} />
                <Typography variant="caption" color="text.secondary">{loadingText ?? 'Preparing your answer…'}</Typography>
              </Stack>
            )}
          {message.stopped && (
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.75 }}>
              Response stopped
            </Typography>
          )}
          {message.sources && message.sources.length > 0 && (
            <Box sx={{ mt: 1.5, pt: 1, borderTop: `1px solid ${tokens.border}` }}>
              <Typography variant="caption" color="text.secondary" sx={{ fontWeight: 750 }}>
                Sources checked
              </Typography>
              <Stack direction="row" sx={{ gap: 0.6, flexWrap: 'wrap', mt: 0.6 }}>
                {message.sources.map((source) => (
                  <Tooltip key={`${source.reference}-${source.title}`} title={`${source.kind} · ${source.title}`}>
                    <Chip size="small" variant="outlined" label={source.reference} />
                  </Tooltip>
                ))}
              </Stack>
              {message.sources.map((source) => (
                <Typography key={source.title} variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.35 }}>
                  {source.title}
                </Typography>
              ))}
            </Box>
          )}
        </Paper>
        {isAssistant && message.followUps && message.followUps.length > 0 && (
          <Stack direction="row" sx={{ gap: 0.6, flexWrap: 'wrap', mt: 0.75 }}>
            {message.followUps.slice(0, 3).map((prompt) => (
              <Chip
                key={prompt}
                size="small"
                label={prompt}
                variant="outlined"
                clickable
                onClick={() => onFollowUp(prompt)}
              />
            ))}
          </Stack>
        )}
      </Box>
    </Box>
  )
}

function createMessageId(): string {
  return globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random().toString(36).slice(2)}`
}
