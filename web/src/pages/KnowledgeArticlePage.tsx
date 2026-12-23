import { useEffect, useState } from 'react'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import CircularProgress from '@mui/material/CircularProgress'
import Divider from '@mui/material/Divider'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded'
import { ApiError, api } from '../api/client'
import type { KnowledgeArticleDetails } from '../api/types'
import { tokens } from '../theme'

export default function KnowledgeArticlePage() {
  const { number = '' } = useParams()
  const [searchParams] = useSearchParams()
  const requestedVersion = searchParams.get('version') ?? undefined
  const navigate = useNavigate()
  const requestKey = `${number}|${requestedVersion ?? ''}`
  const [result, setResult] = useState<{
    key: string
    article?: KnowledgeArticleDetails
    error?: string
  } | null>(null)
  const loading = result?.key !== requestKey
  const article = result?.key === requestKey ? result.article ?? null : null
  const error = result?.key === requestKey ? result.error ?? '' : ''

  useEffect(() => {
    const controller = new AbortController()
    void api.getKnowledgeArticle(number, requestedVersion, controller.signal).then(
      (loadedArticle) => setResult({ key: requestKey, article: loadedArticle }),
      (requestError: unknown) => {
        if (controller.signal.aborted) return
        const message = requestError instanceof ApiError
          ? requestError.message
          : requestError instanceof Error
            ? requestError.message
            : 'Could not load this knowledge article.'
        setResult({ key: requestKey, error: message })
      },
    )
    return () => controller.abort()
  }, [number, requestedVersion, requestKey])

  return (
    <Box sx={{ maxWidth: 1000, mx: 'auto', py: { xs: 1, md: 2 } }}>
      <Button
        startIcon={<ArrowBackRoundedIcon />}
        onClick={() => navigate(-1)}
        sx={{ mb: 1.5 }}
      >
        Back
      </Button>

      {loading && (
        <Box sx={{ minHeight: 240, display: 'grid', placeItems: 'center' }}>
          <CircularProgress aria-label="Loading knowledge article" />
        </Box>
      )}
      {!loading && error && <Alert severity="error">{error}</Alert>}
      {!loading && !error && article && (
        <Paper variant="outlined" sx={{ overflow: 'hidden', borderColor: tokens.border }}>
          <Box sx={{ p: { xs: 2, md: 3 } }}>
            <Stack
              direction={{ xs: 'column', sm: 'row' }}
              spacing={2}
              sx={{ justifyContent: 'space-between', alignItems: { sm: 'flex-start' } }}
            >
              <Box sx={{ minWidth: 0 }}>
                <Stack direction="row" spacing={0.75} sx={{ flexWrap: 'wrap', mb: 1 }}>
                  <Chip size="small" variant="outlined" color="primary" label={article.number} />
                  <Chip size="small" variant="outlined" label={`Version ${article.version}`} />
                  {article.workflowStatus && (
                    <Chip
                      size="small"
                      color={article.workflowStatus.toLowerCase() === 'published' ? 'success' : 'warning'}
                      variant="outlined"
                      label={article.workflowStatus}
                    />
                  )}
                  {requestedVersion === undefined && (
                    <Chip
                      size="small"
                      variant="outlined"
                      label="Latest numeric version selected"
                      title="An unversioned reference resolves to the highest numeric version."
                    />
                  )}
                </Stack>
                <Typography variant="h5" sx={{ fontWeight: 800, overflowWrap: 'anywhere' }}>
                  {article.guidedInvestigationTitle || article.title}
                </Typography>
                {article.guidedInvestigationTitle && article.title !== article.guidedInvestigationTitle && (
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Original KB title: {article.title}
                  </Typography>
                )}
              </Box>
            </Stack>

            <Stack direction="row" spacing={2} sx={{ flexWrap: 'wrap', mt: 2 }}>
              <Metadata label="Category" value={article.category} />
              <Metadata label="Author" value={article.author} />
              <Metadata label="Last updated" value={article.lastUpdated} />
            </Stack>
            {article.workflowStatus.toLowerCase() !== 'published' && (
              <Alert severity="warning" sx={{ mt: 1.5 }}>
                This KB is not published. It is not verified guidance and cannot start a guided investigation.
              </Alert>
            )}
            {!article.hasGuidedInvestigation && (
              <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1.5 }}>
                {article.guidedInvestigationUnavailableReason ?? 'No actionable guided playbook is available for this article.'}
              </Typography>
            )}
          </Box>
          <Divider />
          <Box sx={{ p: { xs: 2, md: 3 } }}>
            <Typography variant="h6" sx={{ fontWeight: 750, mb: 1.25 }}>
              KB content · read-only
            </Typography>
            <Paper
              variant="outlined"
              tabIndex={0}
              aria-label={`${article.number} article content`}
              sx={{
                maxHeight: { xs: '62vh', md: '68vh' },
                overflow: 'auto',
                p: { xs: 1.5, md: 2 },
                borderColor: tokens.border,
                whiteSpace: 'pre-wrap',
                overflowWrap: 'anywhere',
                lineHeight: 1.7,
                fontSize: '0.9rem',
              }}
            >
              {article.content || 'No article content is available.'}
            </Paper>
          </Box>
        </Paper>
      )}
    </Box>
  )
}

function Metadata({ label, value }: { label: string; value: string }) {
  return (
    <Box sx={{ minWidth: { xs: '45%', sm: 160 } }}>
      <Typography variant="caption" color="text.secondary">{label}</Typography>
      <Typography variant="body2" sx={{ fontWeight: 650, overflowWrap: 'anywhere' }}>
        {value || 'Not specified'}
      </Typography>
    </Box>
  )
}
