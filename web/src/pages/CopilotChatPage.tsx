import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent, type ReactNode } from 'react'
import { Link as RouterLink, useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import CircularProgress from '@mui/material/CircularProgress'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import Divider from '@mui/material/Divider'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import AddRoundedIcon from '@mui/icons-material/AddRounded'
import AutoAwesomeRoundedIcon from '@mui/icons-material/AutoAwesomeRounded'
import ContentCopyRoundedIcon from '@mui/icons-material/ContentCopyRounded'
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined'
import PlayArrowRoundedIcon from '@mui/icons-material/PlayArrowRounded'
import QueryStatsRoundedIcon from '@mui/icons-material/QueryStatsRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import SendRoundedIcon from '@mui/icons-material/SendRounded'
import StopRoundedIcon from '@mui/icons-material/StopRounded'
import { alpha } from '@mui/material/styles'
import { ApiError, api } from '../api/client'
import type { CopilotChatSource, CopilotChatTurn, KnowledgeArticleDetails } from '../api/types'
import { kbReferenceKey, parseKbReferences, type ParsedKbReference } from '../utils/kbReferences'
import { tokens } from '../theme'

interface ChatKnowledgeReference {
  reference: ParsedKbReference
  article: KnowledgeArticleDetails | null
  source?: CopilotChatSource
  mentioned: boolean
  selectedByDefault: boolean
  lookupFailed: boolean
}

interface ChatMessage extends CopilotChatTurn {
  id: string
  sources?: CopilotChatSource[]
  knowledgeReferences?: ChatKnowledgeReference[]
  knowledgeLookupPending?: boolean
  referenceLookupError?: boolean
  followUps?: string[]
  stopped?: boolean
  verifiedSearchArticle?: KnowledgeArticleDetails
  verifiedSearchSelectedByDefault?: boolean
}

interface CopilotChatPageProps {
  onStartInvestigation: (article: KnowledgeArticleDetails) => void
}

export default function CopilotChatPage({ onStartInvestigation }: CopilotChatPageProps) {
  const navigate = useNavigate()
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [draft, setDraft] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [model, setModel] = useState('')
  const [copyMessage, setCopyMessage] = useState('')
  const [responsePhase, setResponsePhase] = useState<'matching' | 'preparing' | 'streaming' | null>(null)
  const [kbSearchOpen, setKbSearchOpen] = useState(false)
  const [kbSearchNumber, setKbSearchNumber] = useState('')
  const [kbSearchVersion, setKbSearchVersion] = useState('')
  const [kbSearchLoading, setKbSearchLoading] = useState(false)
  const [kbSearchError, setKbSearchError] = useState('')
  const bottomRef = useRef<HTMLDivElement>(null)
  const composerRef = useRef<HTMLTextAreaElement>(null)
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
    let responseText = ''
    try {
      await api.streamCopilot(message, history, (event) => {
        if (controller.signal.aborted) return
        if (event.type === 'metadata') {
          setModel(event.model ?? '')
          setResponsePhase('preparing')
          responseSources = event.sources ?? []
          responseFollowUps = event.followUps ?? []
          setMessages((current) => current.map((item) => item.id === assistantId
            ? { ...item, sources: responseSources, knowledgeLookupPending: true }
            : item))
        } else if (event.type === 'token' && event.text) {
          responseText += event.text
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
      if (!controller.signal.aborted) {
        const { references, failed } = await resolveKnowledgeReferences(
          responseText,
          responseSources,
          controller.signal,
        )
        if (!controller.signal.aborted) {
          setMessages((current) => current.map((item) => item.id === assistantId
            ? {
              ...item,
              sources: responseSources,
              followUps: responseFollowUps,
              knowledgeReferences: references,
              knowledgeLookupPending: false,
              referenceLookupError: failed,
            }
            : item))
        }
      }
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
        setMessages((current) => current.map((item) => item.id === assistantId
          ? { ...item, knowledgeLookupPending: false }
          : item))
      }
    }

  }

  async function copyKbReference(article: KnowledgeArticleDetails) {
    await copyToClipboard(`${article.number} v${article.version}`, 'KB reference')
  }

  async function copyResponse(content: string) {
    await copyToClipboard(content, 'Response')
  }

  async function copyToClipboard(value: string, label: string) {
    try {
      await navigator.clipboard.writeText(value)
      setCopyMessage(`${label} copied.`)
    } catch {
      setCopyMessage(`Could not copy the ${label.toLowerCase()}. Check clipboard permissions and try again.`)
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
    setMessages((current) => current.map((item) => item.id === assistantId
      ? { ...item, knowledgeLookupPending: false }
      : item))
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

  function prepareIncidentSearch() {
    setDraft((current) => current || 'Find recurring incident patterns related to: ')
    requestAnimationFrame(() => composerRef.current?.focus())
  }

  function openKnowledgeSearch() {
    setKbSearchNumber('')
    setKbSearchVersion('')
    setKbSearchError('')
    setKbSearchOpen(true)
  }

  async function searchKnowledgeArticle(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const number = kbSearchNumber.trim().toUpperCase()
    const version = kbSearchVersion.trim()
    if (!/^KB\d{7}$/.test(number)) {
      setKbSearchError('Enter a KB number with the KB prefix followed by seven digits.')
      return
    }
    if (version && !/^\d+(?:\.\d+)*$/.test(version)) {
      setKbSearchError('Enter a numeric version such as 1.0 or 0.01, or leave it blank.')
      return
    }

    setKbSearchLoading(true)
    setKbSearchError('')
    try {
      const article = await api.getKnowledgeArticle(number, version || undefined)
      setMessages((current) => [
        ...current,
        {
          id: createMessageId(),
          role: 'assistant',
          content: `Verified ${article.number} v${article.version} against the configured knowledge source. This lookup is not Copilot grounding evidence.`,
          verifiedSearchArticle: article,
          verifiedSearchSelectedByDefault: !version,
        },
      ])
      setKbSearchOpen(false)
      setKbSearchNumber('')
      setKbSearchVersion('')
    } catch (requestError) {
      if (requestError instanceof ApiError && requestError.status === 404) {
        setKbSearchError(version
          ? `No matching article was found for ${number} v${version}.`
          : `No article was found for ${number} in the configured knowledge source.`)
      } else {
        setKbSearchError(
          requestError instanceof Error
            ? requestError.message
            : 'Could not verify this KB reference. Please try again.',
        )
      }
    } finally {
      setKbSearchLoading(false)
    }
  }

  return (
    <Box sx={{ width: '100%', minWidth: 0, maxWidth: 1120, mx: 'auto', py: { xs: 0.5, md: 1 } }}>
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
              Ask about an incident or find a guided playbook.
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
          <Button
            size="small"
            variant="outlined"
            startIcon={<AddRoundedIcon />}
            aria-label="Start a new conversation"
            onClick={() => resetConversation(true)}
            sx={{ whiteSpace: 'nowrap', px: { xs: 1, sm: 1.5 } }}
          >
            <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>New Conversation</Box>
            <Box component="span" sx={{ display: { xs: 'inline', sm: 'none' } }}>New chat</Box>
          </Button>
        </Stack>
      </Box>

      <Paper
        variant="outlined"
        sx={{
          width: '100%',
          minWidth: 0,
          overflow: 'hidden',
          borderRadius: 2.5,
          borderColor: tokens.border,
          boxShadow: '0 12px 36px rgba(15, 23, 42, 0.07)',
        }}
      >
        <Stack
          spacing={1.5}
          sx={{
            width: '100%',
            minWidth: 0,
            height: {
              xs: 'clamp(320px, calc(100dvh - 320px), 640px)',
              md: 'clamp(380px, calc(100dvh - 340px), 700px)',
            },
            overflowY: 'auto',
            overflowX: 'hidden',
            p: { xs: 1.5, md: 3 },
            bgcolor: '#F8FAFC',
          }}
        >
          {messages.length === 0 ? (
            <WelcomePanel />
          ) : (
            messages.map((message) => (
              <MessageBubble
                key={message.id}
                message={message}
                loadingText={loading && !message.content ? progressMessage : undefined}
                onFollowUp={(prompt) => void sendMessage(prompt)}
                onStartInvestigation={onStartInvestigation}
                onCopyKbReference={(article) => void copyKbReference(article)}
                onCopyResponse={(content) => void copyResponse(content)}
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
          <Stack
            direction="row"
            sx={{ gap: 0.75, flexWrap: 'wrap', mb: 1.25 }}
            aria-label="Copilot quick actions"
          >
            <Tooltip title="Describe the symptom; incident results are aggregated and do not search by individual incident ID.">
              <span>
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={<SearchRoundedIcon />}
                  onClick={prepareIncidentSearch}
                  disabled={loading}
                >
                  Find an Incident
                </Button>
              </span>
            </Tooltip>
            <Button
              size="small"
              variant="outlined"
              startIcon={<MenuBookOutlinedIcon />}
              onClick={openKnowledgeSearch}
              disabled={loading}
            >
              Search by KB Number
            </Button>
            <Button
              size="small"
              variant="outlined"
              startIcon={<QueryStatsRoundedIcon />}
              onClick={() => navigate('/explorer')}
              disabled={loading}
            >
              Explore Recurring Issues
            </Button>
          </Stack>
          <Box sx={{ display: 'flex', alignItems: 'flex-end', gap: 1 }}>
            <TextField
              fullWidth
              multiline
              minRows={1}
              maxRows={5}
              inputRef={composerRef}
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
                endIcon={<SendRoundedIcon />}
                sx={{ minWidth: { xs: 48, sm: 92 }, height: 48, px: { xs: 0, sm: 1.5 }, flexShrink: 0 }}
              >
                <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>Send</Box>
              </Button>
            )}
          </Box>
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.8, textAlign: 'center' }}>
            Answers use the configured Copilot provider and relevant app data. Verify important actions against the linked KB.
          </Typography>
        </Box>
      </Paper>
      <Dialog
        open={kbSearchOpen}
        onClose={() => {
          if (!kbSearchLoading) setKbSearchOpen(false)
        }}
        fullWidth
        maxWidth="xs"
      >
        <Box component="form" onSubmit={(event: FormEvent<HTMLFormElement>) => void searchKnowledgeArticle(event)}>
          <DialogTitle>Search verified KB playbooks</DialogTitle>
          <DialogContent>
            <Stack spacing={1.5} sx={{ pt: 1 }}>
              <TextField
                autoFocus
                fullWidth
                required
                label="KB number"
                placeholder="KB plus seven digits"
                value={kbSearchNumber}
                onChange={(event) => setKbSearchNumber(event.target.value)}
                slotProps={{ htmlInput: { maxLength: 9, 'aria-label': 'KB number' } }}
                disabled={kbSearchLoading}
              />
              <TextField
                fullWidth
                label="Version (optional)"
                placeholder="1.0"
                value={kbSearchVersion}
                onChange={(event) => setKbSearchVersion(event.target.value)}
                slotProps={{ htmlInput: { maxLength: 32, 'aria-label': 'KB version' } }}
                disabled={kbSearchLoading}
              />
              <Typography variant="caption" color="text.secondary">
                Enter a version to match it exactly. Leave it blank to let the configured knowledge source select its default version.
              </Typography>
              {kbSearchError && <Alert severity="error">{kbSearchError}</Alert>}
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 3, pb: 2 }}>
            <Button onClick={() => setKbSearchOpen(false)} disabled={kbSearchLoading}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={kbSearchLoading || !kbSearchNumber.trim()}>
              {kbSearchLoading ? <CircularProgress size={18} color="inherit" /> : 'Verify KB'}
            </Button>
          </DialogActions>
        </Box>
      </Dialog>
      <Snackbar
        open={Boolean(copyMessage)}
        autoHideDuration={3500}
        onClose={() => setCopyMessage('')}
        message={copyMessage}
      />
    </Box>
  )
}

function WelcomePanel() {
  return (
    <Box sx={{ display: 'grid', alignContent: 'center', flexGrow: 1, maxWidth: 680, mx: 'auto', py: 2 }}>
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
          Describe the issue, search for a verified KB playbook, or explore recurring support patterns.
        </Typography>
      </Box>
    </Box>
  )
}

function MessageBubble({
  message,
  loadingText,
  onFollowUp,
  onStartInvestigation,
  onCopyKbReference,
  onCopyResponse,
}: {
  message: ChatMessage
  loadingText?: string
  onFollowUp: (prompt: string) => void
  onStartInvestigation: (article: KnowledgeArticleDetails) => void
  onCopyKbReference: (article: KnowledgeArticleDetails) => void
  onCopyResponse: (content: string) => void
}) {
  const isAssistant = message.role === 'assistant'
  const knowledgeReferences = message.knowledgeReferences ?? []
  const sourceReferences = knowledgeReferences.filter((reference) => reference.source)
  const groundedArticleKeys = new Set(sourceReferences
    .filter((reference) => reference.article)
    .map((reference) => kbReferenceKey(reference.article!.number, reference.article!.version)))
  const mentionedOnly = knowledgeReferences.filter((reference) =>
    reference.mentioned
    && reference.article
    && !groundedArticleKeys.has(kbReferenceKey(reference.article.number, reference.article.version)))

  return (
    <Box sx={{ display: 'flex', width: '100%', minWidth: 0, justifyContent: isAssistant ? 'flex-start' : 'flex-end', gap: 1, alignItems: 'flex-start' }}>
      {isAssistant && (
        <Avatar sx={{ width: 32, height: 32, flexShrink: 0, bgcolor: alpha(tokens.primary, 0.12), color: tokens.primary }}>
          <AutoAwesomeRoundedIcon sx={{ fontSize: 18 }} />
        </Avatar>
      )}
      <Box sx={{
        width: isAssistant ? { xs: 'calc(100% - 40px)', md: '82%' } : { xs: '92%', md: '82%' },
        maxWidth: '100%',
        minWidth: 0,
      }}>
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
              <>
                {isAssistant && (
                  <Typography
                    variant="caption"
                    color="primary.main"
                    sx={{ display: 'block', fontWeight: 750, mb: 0.6 }}
                  >
                    AI-generated response
                  </Typography>
                )}
                <FormattedCopilotResponse
                  content={message.content}
                  references={knowledgeReferences}
                  announce={isAssistant}
                />
              </>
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
          {isAssistant && message.content && (
            <Button
              size="small"
              aria-label="Copy response"
              startIcon={<ContentCopyRoundedIcon />}
              onClick={() => onCopyResponse(message.content)}
              sx={{ mt: 0.75, minHeight: 36 }}
            >
              Copy Response
            </Button>
          )}
          {message.verifiedSearchArticle && (
            <Box sx={{ mt: 1.25, pt: 1, borderTop: `1px solid ${tokens.border}` }}>
              <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mb: 0.75 }}>
                {message.verifiedSearchArticle.workflowStatus.toLowerCase() === 'published'
                  ? 'Verified KB lookup · not used as Copilot grounding'
                  : 'KB record found · not approved for grounding'}
              </Typography>
              <KnowledgeSourceCard
                reference={verifiedArticleReference(
                  message.verifiedSearchArticle,
                  Boolean(message.verifiedSearchSelectedByDefault),
                )}
                pending={false}
                onStartInvestigation={onStartInvestigation}
                onCopy={onCopyKbReference}
              />
            </Box>
          )}
          {message.sources && message.sources.length > 0 && (
            <Box sx={{ mt: 1.5, pt: 1, borderTop: `1px solid ${tokens.border}` }}>
              <Typography variant="caption" color="text.secondary" sx={{ fontWeight: 750 }}>
                Sources
              </Typography>
              {sourceReferences.length > 0 && (
                <Stack spacing={0.75} sx={{ mt: 0.75 }}>
                  {sourceReferences.map((reference) => (
                    <KnowledgeSourceCard
                      key={`${reference.reference.number}-${reference.reference.version ?? 'latest'}`}
                      reference={reference}
                      pending={Boolean(message.knowledgeLookupPending)}
                      onStartInvestigation={onStartInvestigation}
                      onCopy={onCopyKbReference}
                    />
                  ))}
                </Stack>
              )}
              {message.knowledgeLookupPending && (
                <Stack direction="row" spacing={0.75} sx={{ alignItems: 'center', mt: 0.75 }} aria-live="polite">
                  <CircularProgress size={13} />
                  <Typography variant="caption" color="text.secondary">Verifying knowledge article references…</Typography>
                </Stack>
              )}
              {message.referenceLookupError && (
                <Alert severity="warning" sx={{ mt: 0.75, py: 0 }}>
                  Some KB references could not be verified. They are not linked.
                </Alert>
              )}
              {message.sources.filter((source) => source.kind !== 'Knowledge base').length > 0 && (
                <Stack direction="row" sx={{ gap: 0.6, flexWrap: 'wrap', mt: 0.75 }}>
                  {message.sources.filter((source) => source.kind !== 'Knowledge base').map((source) => (
                  <Tooltip key={`${source.reference}-${source.title}`} title={`${source.kind} · ${source.title}`}>
                    <Chip size="small" variant="outlined" label={source.reference} />
                  </Tooltip>
                  ))}
                </Stack>
              )}
            </Box>
          )}
          {mentionedOnly.length > 0 && (
            <Box sx={{ mt: 1 }}>
              <Typography variant="caption" color="text.secondary" sx={{ fontWeight: 700 }}>
                Mentioned in answer · not used as grounding
              </Typography>
              <Stack direction="row" sx={{ gap: 0.6, flexWrap: 'wrap', mt: 0.5 }}>
                {mentionedOnly.map((reference) => (
                  <Link
                    key={kbReferenceKey(reference.article!.number, reference.article!.version)}
                    component={RouterLink}
                    to={articlePath(reference.article!)}
                    underline="hover"
                    sx={{ alignSelf: 'center', fontSize: '0.8rem' }}
                  >
                    {reference.article!.number} v{reference.article!.version}
                  </Link>
                ))}
              </Stack>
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

function KnowledgeSourceCard({
  reference,
  pending,
  label,
  onStartInvestigation,
  onCopy,
}: {
  reference: ChatKnowledgeReference
  pending: boolean
  label?: string
  onStartInvestigation: (article: KnowledgeArticleDetails) => void
  onCopy: (article: KnowledgeArticleDetails) => void
}) {
  const article = reference.article
  if (!article) {
    return (
      <Paper variant="outlined" sx={{ p: 1, borderColor: tokens.border }}>
        <Typography variant="body2" sx={{ fontWeight: 700 }}>{reference.reference.raw}</Typography>
        <Typography variant="caption" color="text.secondary">
          {pending
            ? 'Verifying against available KB articles…'
            : reference.lookupFailed
              ? 'KB verification failed; the configured source could not be checked. Actions are unavailable. Check your session or try again later.'
              : 'No matching KB article/version exists in the configured source; actions are unavailable.'}
        </Typography>
      </Paper>
    )
  }

  const isPublished = article.workflowStatus.trim().toLowerCase() === 'published'
  const statusLabel = !isPublished
    ? 'Unpublished KB record · not approved for guidance'
    : label ?? (reference.source
      ? article.hasGuidedInvestigation
        ? 'Recommended playbook · retrieved KB evidence'
        : 'Retrieved KB evidence'
      : 'Verified KB article')

  return (
    <Paper variant="outlined" sx={{ p: 1, borderColor: tokens.border }}>
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        spacing={0.75}
        sx={{ alignItems: { sm: 'center' }, justifyContent: 'space-between', flexWrap: 'wrap' }}
      >
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="caption" color={isPublished ? 'success.main' : 'warning.main'} sx={{ fontWeight: 750 }}>
            {statusLabel}
          </Typography>
          <Typography variant="body2" sx={{ fontWeight: 750, overflowWrap: 'anywhere' }}>
            <Link component={RouterLink} to={articlePath(article)} underline="hover">
              {article.number} · Version {article.version}
            </Link>
            {article.workflowStatus ? ` · ${article.workflowStatus}` : ''}
          </Typography>
          <Typography variant="body2" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
            {reference.source?.title || article.guidedInvestigationTitle || article.title}
          </Typography>
          {article.guidedInvestigationTitle && article.title !== article.guidedInvestigationTitle && (
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block' }}>
              Original KB title: {article.title}
            </Typography>
          )}
          {reference.selectedByDefault && (
            <Typography variant="caption" color="text.secondary">
              Unversioned reference resolved to the highest numeric version.
            </Typography>
          )}
        </Box>
        <Stack direction="row" sx={{ gap: 0.5, flexWrap: 'wrap', flexShrink: 1, minWidth: 0 }}>
          <Button
            size="small"
            variant="contained"
            disabled={!article.hasGuidedInvestigation}
            onClick={() => onStartInvestigation(article)}
            title={!article.hasGuidedInvestigation
              ? article.guidedInvestigationUnavailableReason ?? 'No guided playbook is available.'
              : undefined}
            startIcon={<PlayArrowRoundedIcon />}
          >
            Start Guided Investigation
          </Button>
          <Button
            size="small"
            variant="outlined"
            component={RouterLink}
            to={articlePath(article)}
          >
            View Original KB
          </Button>
          <Button
            size="small"
            onClick={() => onCopy(article)}
            startIcon={<ContentCopyRoundedIcon />}
          >
            Copy KB Reference
          </Button>
        </Stack>
      </Stack>
      {!article.hasGuidedInvestigation && (
        <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
          {article.guidedInvestigationUnavailableReason ?? 'No guided playbook is available for this article.'}
        </Typography>
      )}
    </Paper>
  )
}

function FormattedCopilotResponse({
  content,
  references,
  announce,
}: {
  content: string,
  references: ChatKnowledgeReference[]
  announce: boolean
}) {
  const blocks = parseResponseBlocks(content)
  return (
    <Box
      aria-live={announce ? 'polite' : undefined}
      sx={{ minWidth: 0, overflowWrap: 'anywhere', display: 'grid', gap: 0.8 }}
    >
      {blocks.map((block, index) => {
        if (block.type === 'heading') {
          return (
            <Typography key={index} component="h3" variant="subtitle1" sx={{ fontWeight: 800, lineHeight: 1.35 }}>
              {renderInlineContent(block.text, references)}
            </Typography>
          )
        }
        if (block.type === 'paragraph') {
          return (
            <Typography key={index} variant="body2" sx={{ whiteSpace: 'pre-wrap', lineHeight: 1.65 }}>
              {renderInlineContent(block.text, references)}
            </Typography>
          )
        }
        return (
          <Box
            key={index}
            component={block.type === 'ordered-list' ? 'ol' : 'ul'}
            sx={{ my: 0, pl: 2.75, display: 'grid', gap: 0.5 }}
          >
            {block.items.map((item, itemIndex) => (
              <Box component="li" key={`${index}-${itemIndex}`} sx={{ pl: 0.25 }}>
                <Typography variant="body2" sx={{ lineHeight: 1.6 }}>
                  {renderInlineContent(item, references)}
                </Typography>
              </Box>
            ))}
          </Box>
        )
      })}
    </Box>
  )
}

type CopilotContentBlock =
  | { type: 'heading'; text: string }
  | { type: 'paragraph'; text: string }
  | { type: 'ordered-list'; items: string[] }
  | { type: 'bullet-list'; items: string[] }

function parseResponseBlocks(content: string): CopilotContentBlock[] {
  const blocks: CopilotContentBlock[] = []
  let paragraphLines: string[] = []
  let listType: 'ordered-list' | 'bullet-list' | null = null
  let listItems: string[] = []

  const flushParagraph = () => {
    if (paragraphLines.length > 0) {
      blocks.push({ type: 'paragraph', text: paragraphLines.join(' ') })
      paragraphLines = []
    }
  }
  const flushList = () => {
    if (listType && listItems.length > 0)
      blocks.push({ type: listType, items: listItems })
    listType = null
    listItems = []
  }

  for (const rawLine of content.split(/\r?\n/)) {
    const line = rawLine.trim()
    if (!line) {
      flushParagraph()
      flushList()
      continue
    }

    const markdownHeading = line.match(/^#{1,3}\s+(.+)$/)
    const boldHeading = line.match(/^\*\*(.+)\*\*$/)
    const heading = markdownHeading?.[1] ?? boldHeading?.[1]
    if (heading) {
      flushParagraph()
      flushList()
      blocks.push({ type: 'heading', text: heading.trim() })
      continue
    }

    const orderedItem = line.match(/^\d+[.)]\s+(.+)$/)
    const bulletItem = line.match(/^[-*]\s+(.+)$/)
    const nextListType = orderedItem
      ? 'ordered-list'
      : bulletItem
        ? 'bullet-list'
        : null
    if (nextListType) {
      flushParagraph()
      if (listType !== nextListType) flushList()
      listType = nextListType
      listItems.push((orderedItem?.[1] ?? bulletItem?.[1] ?? '').trim())
      continue
    }

    flushList()
    paragraphLines.push(line)
  }

  flushParagraph()
  flushList()
  return blocks
}

function renderInlineContent(
  content: string,
  references: ChatKnowledgeReference[],
): ReactNode {
  const normalizedContent = content.replace(/\*\*(.*?)\*\*/g, '$1')
  const parsed = parseKbReferences(normalizedContent)
  if (parsed.length === 0) return normalizedContent

  const byKey = new Map(references.map((reference) => [
    kbReferenceKey(reference.reference.number, reference.reference.version),
    reference,
  ]))
  const nodes: ReactNode[] = []
  let cursor = 0
  for (const mention of parsed) {
    nodes.push(normalizedContent.slice(cursor, mention.start))
    const resolved = byKey.get(kbReferenceKey(mention.number, mention.version))?.article
    if (resolved) {
      nodes.push(
        <Link
          key={`${mention.start}-${mention.raw}`}
          component={RouterLink}
          to={articlePath(resolved)}
          underline="hover"
          sx={{ fontWeight: 700 }}
        >
          {mention.raw}{mention.version ? '' : ` (selected v${resolved.version})`}
        </Link>,
      )
    } else {
      nodes.push(mention.raw)
    }
    cursor = mention.end
  }
  nodes.push(normalizedContent.slice(cursor))
  return nodes
}

async function resolveKnowledgeReferences(
  content: string,
  sources: CopilotChatSource[],
  signal: AbortSignal,
): Promise<{ references: ChatKnowledgeReference[]; failed: boolean }> {
  const requested = new Map<string, {
    reference: ParsedKbReference
    source?: CopilotChatSource
    mentioned: boolean
  }>()

  for (const source of sources) {
    if (source.kind !== 'Knowledge base') continue
    const parsedSource = source.articleNumber
      ? {
        number: source.articleNumber.toUpperCase(),
        version: source.articleVersion ?? undefined,
        raw: source.reference,
        start: 0,
        end: source.reference.length,
      }
      : parseKbReferences(source.reference)[0]
    if (!parsedSource) continue
    const key = kbReferenceKey(parsedSource.number, parsedSource.version)
    requested.set(key, { reference: parsedSource, source, mentioned: false })
  }

  const cleanContent = content.replace(/\*\*(.*?)\*\*/g, '$1')
  for (const mention of parseKbReferences(cleanContent)) {
    const key = kbReferenceKey(mention.number, mention.version)
    const existing = requested.get(key)
    if (existing) existing.mentioned = true
    else requested.set(key, { reference: mention, mentioned: true })
  }

  const requestedReferences = [...requested.values()]
  const exceededReferenceLimit = requestedReferences.length > 20
  const lookups = await Promise.all(requestedReferences.slice(0, 20).map(async (item) => {
    try {
      const article = await api.getKnowledgeArticle(
        item.reference.number,
        item.reference.version,
        signal,
      )
      return { item, article, lookupFailed: false }
    } catch (error) {
      if (signal.aborted) throw error
      if (error instanceof ApiError && error.status === 404)
        return { item, article: null, lookupFailed: false }
      return { item, article: null, lookupFailed: true }
    }
  }))

  return {
    references: lookups.map(({ item, article, lookupFailed }) => ({
      reference: item.reference,
      article,
      source: item.source,
      mentioned: item.mentioned,
      selectedByDefault: item.reference.version === undefined,
      lookupFailed,
    })),
    failed: exceededReferenceLimit || lookups.some((lookup) => lookup.lookupFailed),
  }
}

function articlePath(article: KnowledgeArticleDetails): string {
  return `/knowledge/articles/${encodeURIComponent(article.number)}?version=${encodeURIComponent(article.version)}`
}

function verifiedArticleReference(
  article: KnowledgeArticleDetails,
  selectedByDefault: boolean,
): ChatKnowledgeReference {
  const raw = `${article.number} v${article.version}`
  return {
    reference: {
      number: article.number,
      version: article.version,
      raw,
      start: 0,
      end: raw.length,
    },
    article,
    mentioned: false,
    selectedByDefault,
    lookupFailed: false,
  }
}

function createMessageId(): string {
  return globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random().toString(36).slice(2)}`
}
