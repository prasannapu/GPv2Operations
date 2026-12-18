import { useEffect, useMemo, useState, type Dispatch, type FormEvent, type ReactNode, type SetStateAction } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Accordion from '@mui/material/Accordion'
import AccordionDetails from '@mui/material/AccordionDetails'
import AccordionSummary from '@mui/material/AccordionSummary'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import CircularProgress from '@mui/material/CircularProgress'
import Divider from '@mui/material/Divider'
import FormControl from '@mui/material/FormControl'
import IconButton from '@mui/material/IconButton'
import LinearProgress from '@mui/material/LinearProgress'
import MenuItem from '@mui/material/MenuItem'
import Paper from '@mui/material/Paper'
import Select from '@mui/material/Select'
import TextField from '@mui/material/TextField'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import BuildRoundedIcon from '@mui/icons-material/BuildRounded'
import CheckCircleOutlineRoundedIcon from '@mui/icons-material/CheckCircleOutlineRounded'
import CheckRoundedIcon from '@mui/icons-material/CheckRounded'
import ContentCopyRoundedIcon from '@mui/icons-material/ContentCopyRounded'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import FactCheckOutlinedIcon from '@mui/icons-material/FactCheckOutlined'
import HubOutlinedIcon from '@mui/icons-material/HubOutlined'
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded'
import { alpha } from '@mui/material/styles'
import { api } from '../api/client'
import type { OperationsInvestigationStep, OperationsTriageResult } from '../api/types'
import { getOutcomeGuidance, getRecommendedStepIndex, getStepCardType, getStepName, getUniqueStepDetails } from '../investigation/guidance'
import type { InvestigationDecision, InvestigationSession, InvestigationMode } from '../investigation/session'
import { tokens } from '../theme'

interface InvestigationWorkspaceProps {
  session: InvestigationSession
  setSession: Dispatch<SetStateAction<InvestigationSession>>
  onStartNew: () => void
  onBackToCopilot: () => void
}

const EMPTY_INVESTIGATION_PATH: OperationsTriageResult['investigationPath'] = []

export default function InvestigationWorkspace({
  session,
  setSession,
  onStartNew,
  onBackToCopilot,
}: InvestigationWorkspaceProps) {
  const { playbookId = 'new', number: knowledgeNumber, version: knowledgeVersion } = useParams()
  const navigate = useNavigate()
  const hasKnowledgeHandoff = Boolean(knowledgeNumber && knowledgeVersion)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [suggestions, setSuggestions] = useState<string[]>([])
  const [copyMessage, setCopyMessage] = useState('')
  const result = session.result
  const path = result?.investigationPath ?? EMPTY_INVESTIGATION_PATH
  const activeIndex = Math.min(session.activeStepIndex, Math.max(0, path.length - 1))
  const activeStep = path[activeIndex]
  const activeOutcome = activeStep ? session.stepOutcomes[activeStep.step] : undefined
  const nextStepIndex = activeStep && activeOutcome
    ? getRecommendedStepIndex(path, activeIndex, activeOutcome)
    : -1
  const matchedPlaybook = result?.relatedPlaybooks[0]
  const escalationTeam = result?.escalationTeam || matchedPlaybook?.escalationTeam || ''
  const commonOutcomes = [...new Set(result?.relatedPlaybooks.flatMap((item) => item.commonOutcomes) ?? [])]
  const technicalValidation = matchedPlaybook?.technicalValidation ?? []
  const mostCommonOutcome = result?.commonResolutionCategories[0]?.label
    ?? result?.mostCommonOutcomes[0]?.label
    ?? commonOutcomes[0]
    ?? ''
  const stepDetails = useMemo(() => getUniqueStepDetails(path), [path])
  const outcomes = Object.values(session.stepOutcomes)
  const verifiedCount = outcomes.filter((outcome) => outcome === 'verified').length
  const issueCount = outcomes.filter((outcome) => outcome === 'issue').length
  const technicalCount = outcomes.filter((outcome) => outcome === 'technical').length
  const pendingCount = Math.max(0, path.length - outcomes.length)
  const progress = path.length === 0 ? 0 : (outcomes.length / path.length) * 100
  const stages = [...new Set(path.map((step) => step.phase).filter(Boolean))]

  useEffect(() => {
    let active = true
    void api.getTriageSuggestions().then(
      (items) => { if (active) setSuggestions(items) },
      () => { if (active) setSuggestions([]) },
    )
    return () => { active = false }
  }, [])

  useEffect(() => {
    if (!knowledgeNumber || !knowledgeVersion) return

    let active = true
    const controller = new AbortController()
    void api.startKnowledgeInvestigation(knowledgeNumber, knowledgeVersion, controller.signal).then(
      (investigation) => {
        if (!active) return
        setSession((current) => ({
          ...current,
          result: investigation,
          stepOutcomes: {},
          activeStepIndex: 0,
          visitedThrough: 0,
          lastDecision: null,
        }))
      },
      (requestError: unknown) => {
        if (!active) return
        setError(requestError instanceof Error
          ? requestError.message
          : 'Could not load the selected KB investigation.')
      },
    ).finally(() => {
      if (active) setLoading(false)
    })
    return () => {
      active = false
      controller.abort()
    }
  }, [knowledgeNumber, knowledgeVersion, setSession])

  useEffect(() => {
    if (!result) return
    const warnBeforeLeaving = (event: BeforeUnloadEvent) => {
      event.preventDefault()
      event.returnValue = ''
    }
    window.addEventListener('beforeunload', warnBeforeLeaving)
    return () => window.removeEventListener('beforeunload', warnBeforeLeaving)
  }, [result])

  async function investigate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const description = session.issue.trim()
    if (description.length < 3) {
      setError('Describe the issue in at least 3 characters.')
      return
    }

    setLoading(true)
    setError('')
    setCopyMessage('')
    setSession((current) => ({
      ...current,
      issue: description,
      result: null,
      stepOutcomes: {},
      activeStepIndex: 0,
      visitedThrough: 0,
      lastDecision: null,
    }))
    try {
      const investigation = await api.triage(description)
      setSession((current) => ({ ...current, result: investigation }))
      const id = investigation.relatedPlaybooks[0]?.key || investigation.moduleKey || 'custom'
      navigate(`/investigation/${encodeURIComponent(id)}`, { replace: true })
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'Could not build the investigation path.')
    } finally {
      setLoading(false)
    }
  }

  function selectStep(index: number) {
    setSession((current) => ({
      ...current,
      activeStepIndex: index,
      visitedThrough: Math.max(current.visitedThrough, index),
    }))
  }

  function recordDecision(index: number, outcome: InvestigationDecision) {
    if (!result) return
    const step = path[index]
    const nextIndex = getRecommendedStepIndex(path, index, outcome)
    setSession((current) => ({
      ...current,
      stepOutcomes: { ...current.stepOutcomes, [step.step]: outcome },
      lastDecision: { stepIndex: index, outcome },
      activeStepIndex: index,
      visitedThrough: nextIndex >= 0
        ? Math.max(current.visitedThrough, nextIndex)
        : current.visitedThrough,
    }))
  }

  function changeMode(mode: InvestigationMode | null) {
    if (!mode) return
    setSession((current) => ({ ...current, mode }))
  }

  function navigateStep(direction: -1 | 1) {
    if (!activeStep) return
    if (direction < 0) {
      selectStep(Math.max(0, activeIndex - 1))
      return
    }
    const activeOutcome = session.stepOutcomes[activeStep.step]
    if (!activeOutcome) return
    const nextIndex = getRecommendedStepIndex(path, activeIndex, activeOutcome)
    if (nextIndex >= 0) selectStep(nextIndex)
  }

  async function copySummary() {
    if (!result) return
    const summary = buildInvestigationSummary(result, session.stepOutcomes, escalationTeam)
    try {
      await navigator.clipboard.writeText(summary)
      setCopyMessage('Investigation summary copied.')
    } catch {
      setCopyMessage('Could not copy the summary. Check clipboard permissions and try again.')
    }
  }

  const lastDecisionMessage = session.lastDecision && result
    ? getOutcomeGuidance(
      path[session.lastDecision.stepIndex],
      session.lastDecision.outcome,
      getRecommendedStepIndex(path, session.lastDecision.stepIndex, session.lastDecision.outcome),
      path,
      escalationTeam,
      result.expectedOutcome || mostCommonOutcome || 'No resolution recommendation was provided.',
    )
    : ''

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: '#F4F7FB', color: tokens.textPrimary }}>
      <Box
        component="header"
        sx={{
          position: 'sticky',
          top: 0,
          zIndex: 10,
          px: { xs: 1.5, md: 3 },
          py: 1.25,
          bgcolor: alpha('#FFFFFF', 0.97),
          borderBottom: `1px solid ${tokens.border}`,
          backdropFilter: 'blur(12px)',
        }}
      >
        <Box sx={{ maxWidth: 1680, mx: 'auto' }}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, minWidth: 0 }}>
            <Tooltip title="Back to Copilot">
              <IconButton aria-label="Back to Copilot" onClick={onBackToCopilot} edge="start">
                <ArrowBackRoundedIcon />
              </IconButton>
            </Tooltip>
            <Box sx={{ minWidth: 0, flex: 1 }}>
              <Typography variant="overline" sx={{ color: tokens.primary, lineHeight: 1.2 }}>
                GPv2 Resolution Navigator
              </Typography>
              <Typography variant="h6" noWrap sx={{ fontWeight: 750, lineHeight: 1.3 }}>
                {result?.issueType || (session.issue.trim() ? 'Investigation workspace' : 'Start an investigation')}
              </Typography>
              <Typography variant="caption" color="text.secondary" noWrap>
                {matchedPlaybook?.title
                  ? `Related playbook: ${matchedPlaybook.title} · ${formatKbReference(matchedPlaybook.key)}`
                  : hasKnowledgeHandoff
                    ? `Selected KB: ${knowledgeNumber} · Version ${knowledgeVersion}`
                    : 'No related KB playbook was returned for this investigation.'}
              </Typography>
            </Box>
            {result && (
              <Button size="small" variant="outlined" onClick={onStartNew} sx={{ flexShrink: 0 }}>
                New
              </Button>
            )}
          </Box>
          {result && (
            <Box sx={{ mt: 1.25, pl: { xs: 0, md: 6.5 } }}>
              <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, mb: 0.5 }}>
                <Typography variant="caption" sx={{ fontWeight: 700 }}>
                  Investigation progress · {outcomes.length} of {path.length} decisions
                </Typography>
                <Chip size="small" color="primary" variant="outlined" label={activeStep?.phase || 'Complete'} />
              </Box>
              <LinearProgress variant="determinate" value={progress} aria-label="Investigation progress" sx={{ height: 5, borderRadius: 4 }} />
            </Box>
          )}
        </Box>
      </Box>

      <Box component="main" sx={{ maxWidth: 1680, mx: 'auto', p: { xs: 1.5, md: 2.5 } }}>
        {!result ? (
          <StartInvestigationPanel
            issue={session.issue}
            suggestions={suggestions}
            loading={loading || (hasKnowledgeHandoff && !result && !error)}
            error={error}
            missingSession={playbookId !== 'new' && !hasKnowledgeHandoff}
            onIssueChange={(issue) => setSession((current) => ({ ...current, issue }))}
            onSubmit={(event) => void investigate(event)}
            onStartNew={onStartNew}
          />
        ) : (
          <>
            <Alert severity="info" sx={{ mb: 1.5 }}>
              Progress is held in this browser session and is not saved to the server. Navigating away keeps it in memory; refreshing, closing the tab, or signing out will lose it.
            </Alert>
            {error && <Alert severity="error" sx={{ mb: 1.5 }}>{error}</Alert>}
            <Box
              sx={{
                display: 'grid',
                gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: '250px minmax(0, 1fr)', xl: '250px minmax(0, 1fr) 300px' },
                gap: 1.5,
                alignItems: 'start',
              }}
            >
              <InvestigationNavigation
                path={path}
                decisions={session.stepOutcomes}
                activeIndex={activeIndex}
                visitedThrough={session.visitedThrough}
                stages={stages}
                onSelect={selectStep}
              />
              <Box sx={{ minWidth: 0 }}>
                <ProgressOverview
                  total={path.length}
                  decided={outcomes.length}
                  verified={verifiedCount}
                  issues={issueCount}
                  technical={technicalCount}
                  pending={pendingCount}
                  currentStage={activeStep?.phase || 'Complete'}
                />
                <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, flexWrap: 'wrap', mt: 1.5, mb: 1 }}>
                  <Typography variant="subtitle1" sx={{ fontWeight: 750 }}>Investigation steps</Typography>
                  <ToggleButtonGroup
                    size="small"
                    exclusive
                    value={session.mode}
                    onChange={(_, mode: InvestigationMode | null) => changeMode(mode)}
                    aria-label="Investigation mode"
                  >
                    <ToggleButton value="guided">Guided</ToggleButton>
                    <ToggleButton value="expert">Expert</ToggleButton>
                  </ToggleButtonGroup>
                </Box>

                {lastDecisionMessage && session.lastDecision && (
                  <Alert
                    severity={session.lastDecision.outcome === 'verified' ? 'success' : session.lastDecision.outcome === 'issue' ? 'warning' : 'info'}
                    sx={{ mb: 1.25 }}
                  >
                    <strong>Last decision · Step {path[session.lastDecision.stepIndex]?.step}:</strong> {lastDecisionMessage}
                  </Alert>
                )}

                {path.length === 0 ? (
                  <Alert severity="info">The triage response did not include investigation steps. No additional steps can be shown for this issue.</Alert>
                ) : session.mode === 'guided' && activeStep ? (
                  <InvestigationStepCard
                    step={activeStep}
                    index={activeIndex}
                    total={path.length}
                    details={stepDetails[activeIndex]}
                    outcome={session.stepOutcomes[activeStep.step]}
                    technicalValidation={technicalValidation}
                    technicalEvidence={result.technicalEvidence}
                    escalationTeam={escalationTeam}
                    escalationCondition={result.escalationCondition}
                    onDecision={(outcome) => recordDecision(activeIndex, outcome)}
                  />
                ) : (
                  <Box sx={{ display: 'grid', gap: 1 }}>
                    {path.map((step, index) => (
                      <Box key={`${step.step}-${step.phase}`} onFocus={() => selectStep(index)}>
                        <InvestigationStepCard
                          step={step}
                          index={index}
                          total={path.length}
                          details={stepDetails[index]}
                          outcome={session.stepOutcomes[step.step]}
                          technicalValidation={technicalValidation}
                          technicalEvidence={result.technicalEvidence}
                          escalationTeam={escalationTeam}
                          escalationCondition={result.escalationCondition}
                          compact
                          onDecision={(outcome) => recordDecision(index, outcome)}
                        />
                      </Box>
                    ))}
                  </Box>
                )}

                {session.mode === 'guided' && activeStep && (
                  <Box sx={{ display: 'flex', justifyContent: 'space-between', gap: 1, mt: 1.25 }}>
                    <Button variant="outlined" startIcon={<ArrowBackRoundedIcon />} onClick={() => navigateStep(-1)} disabled={activeIndex === 0}>
                      Previous step
                    </Button>
                    <Button
                      variant="contained"
                      endIcon={<ArrowForwardRoundedIcon />}
                      onClick={() => navigateStep(1)}
                      disabled={!activeOutcome || nextStepIndex < 0}
                    >
                      {nextStepIndex >= 0 ? `Continue to Step ${nextStepIndex + 1}` : activeOutcome ? 'Investigation complete' : 'Choose an outcome'}
                    </Button>
                  </Box>
                )}
                {session.mode === 'guided' && activeStep && !session.stepOutcomes[activeStep.step] && (
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5, textAlign: 'right' }}>
                    Record a decision above to enable the next step.
                  </Typography>
                )}
                {session.mode === 'guided' && activeStep && session.stepOutcomes[activeStep.step] && nextStepIndex >= 0 && (
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5, textAlign: 'right' }}>
                    Review the decision guidance above, then continue when ready.
                  </Typography>
                )}

                <InvestigationSummary
                  result={result}
                  decisions={session.stepOutcomes}
                  escalationTeam={escalationTeam}
                  copiedMessage={copyMessage}
                  onCopy={() => void copySummary()}
                />
              </Box>
              <Box sx={{ gridColumn: { xs: '1 / -1', md: '1 / -1', xl: 'auto' }, minWidth: 0 }}>
                <ContextPanel result={result} playbook={matchedPlaybook} escalationTeam={escalationTeam} mostCommonOutcome={mostCommonOutcome} />
              </Box>
            </Box>
          </>
        )}
      </Box>
    </Box>
  )
}

function StartInvestigationPanel({
  issue,
  suggestions,
  loading,
  error,
  missingSession,
  onIssueChange,
  onSubmit,
  onStartNew,
}: {
  issue: string
  suggestions: string[]
  loading: boolean
  error: string
  missingSession: boolean
  onIssueChange: (issue: string) => void
  onSubmit: (event: FormEvent<HTMLFormElement>) => void
  onStartNew: () => void
}) {
  return (
    <Paper variant="outlined" sx={{ maxWidth: 820, mx: 'auto', mt: { xs: 2, md: 6 }, p: { xs: 2, md: 4 } }}>
      <Typography variant="overline" color="primary">Guided investigation</Typography>
      <Typography variant="h4" sx={{ fontSize: { xs: '1.65rem', md: '2rem' }, fontWeight: 750, mb: 1 }}>
        Describe the incident
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2.5 }}>
        The existing investigation engine will match the issue to relevant playbook guidance and provide the steps, checks, and escalation context available for it.
      </Typography>
      {missingSession && (
        <Alert
          severity="info"
          action={<Button color="inherit" size="small" onClick={onStartNew}>Start new</Button>}
          sx={{ mb: 2 }}
        >
          No active investigation is loaded for this playbook URL in this browser session.
        </Alert>
      )}
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      <Box component="form" onSubmit={onSubmit}>
        <TextField
          autoFocus
          fullWidth
          multiline
          minRows={3}
          maxRows={7}
          label="Issue or symptom"
          placeholder="Describe the reported behavior, affected workflow, and any error message."
          value={issue}
          onChange={(event) => onIssueChange(event.target.value)}
          slotProps={{ htmlInput: { maxLength: 2000 } }}
          sx={{ mb: 1.5 }}
        />
        <Button type="submit" variant="contained" size="large" disabled={loading || issue.trim().length < 3} startIcon={loading ? <CircularProgress size={18} color="inherit" /> : <SearchRoundedIcon />}>
          {loading ? 'Building investigation…' : 'Build Investigation'}
        </Button>
      </Box>
      {suggestions.length > 0 && (
        <Box sx={{ mt: 3 }}>
          <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>Common issue examples</Typography>
          <Box sx={{ display: 'flex', gap: 0.75, flexWrap: 'wrap' }}>
            {suggestions.map((suggestion) => (
              <Chip key={suggestion} label={suggestion} variant="outlined" onClick={() => onIssueChange(suggestion)} />
            ))}
          </Box>
        </Box>
      )}
    </Paper>
  )
}

function ProgressOverview({
  total,
  decided,
  verified,
  issues,
  technical,
  pending,
  currentStage,
}: {
  total: number
  decided: number
  verified: number
  issues: number
  technical: number
  pending: number
  currentStage: string
}) {
  return (
    <Paper variant="outlined" sx={{ p: 1.5 }}>
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, flexWrap: 'wrap', mb: 1.2 }}>
        <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Investigation Progress</Typography>
        <Chip size="small" icon={<FactCheckOutlinedIcon />} label={`Stage: ${currentStage}`} variant="outlined" />
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 1 }}>
        <ProgressMetric label="Decisions" value={`${decided} / ${total}`} />
        <ProgressMetric label="Pending" value={pending} />
        <ProgressMetric label="Verified" value={verified} />
        <ProgressMetric label="Issues found" value={issues} />
        <ProgressMetric label="Technical validation" value={technical} />
      </Box>
    </Paper>
  )
}

function ProgressMetric({ label, value }: { label: string; value: string | number }) {
  return (
    <Box sx={{ minWidth: 0, p: 0.9, borderRadius: 1, bgcolor: '#F8FAFC', border: `1px solid ${tokens.border}` }}>
      <Typography variant="caption" color="text.secondary">{label}</Typography>
      <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>{value}</Typography>
    </Box>
  )
}

function InvestigationNavigation({
  path,
  decisions,
  activeIndex,
  visitedThrough,
  stages,
  onSelect,
}: {
  path: OperationsInvestigationStep[]
  decisions: InvestigationSession['stepOutcomes']
  activeIndex: number
  visitedThrough: number
  stages: string[]
  onSelect: (index: number) => void
}) {
  return (
    <Paper component="nav" aria-label="Investigation navigation" variant="outlined" sx={{ p: 1.5, position: { md: 'sticky' }, top: { md: 154 }, maxHeight: { md: 'calc(100vh - 174px)' }, overflow: 'auto' }}>
      <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Investigation stages</Typography>
      <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.5, my: 1 }}>
        {stages.map((stage, index) => (
          <Chip key={`${stage}-${index}`} size="small" label={stage} variant={path[activeIndex]?.phase === stage ? 'filled' : 'outlined'} color={path[activeIndex]?.phase === stage ? 'primary' : 'default'} />
        ))}
      </Box>
      <Divider sx={{ my: 1 }} />
      <Box sx={{ display: { xs: 'none', md: 'grid' }, gap: 0.5 }}>
        {path.map((step, index) => {
          const outcome = decisions[step.step]
          const classification = getStepCardType(step.phase, step.title, step.detail)
          const status = outcome ? decisionLabel(outcome) : index === activeIndex ? 'Current' : index <= visitedThrough ? 'Visited' : 'Pending'
          const disabled = index > visitedThrough
          return (
            <Button
              key={`${step.step}-${step.phase}`}
              variant={index === activeIndex ? 'contained' : 'text'}
              color="inherit"
              disabled={disabled}
              onClick={() => onSelect(index)}
              aria-current={index === activeIndex ? 'step' : undefined}
              sx={{
                justifyContent: 'flex-start',
                textAlign: 'left',
                minWidth: 0,
                px: 1,
                py: 0.9,
                bgcolor: index === activeIndex ? tokens.primary : 'transparent',
                color: index === activeIndex ? '#fff' : 'text.primary',
                '&:hover': { bgcolor: index === activeIndex ? tokens.primary : alpha(tokens.primary, 0.06) },
                '&.Mui-disabled': { color: 'text.disabled' },
              }}
            >
              <Box sx={{ minWidth: 0, width: '100%' }}>
                <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 0.5 }}>
                  <Typography variant="caption" sx={{ opacity: 0.8 }}>STEP {index + 1}</Typography>
                  {outcome === 'verified'
                    ? <CheckCircleOutlineRoundedIcon sx={{ fontSize: 16 }} />
                    : outcome === 'technical' || classification.label === 'Technical Check'
                      ? <BuildRoundedIcon sx={{ fontSize: 16, color: outcome ? undefined : tokens.warning }} />
                      : outcome === 'issue'
                        ? <WarningAmberRoundedIcon sx={{ fontSize: 16 }} />
                        : null}
                </Box>
                <Typography
                  variant="body2"
                  sx={{
                    fontWeight: 650,
                    display: '-webkit-box',
                    WebkitBoxOrient: 'vertical',
                    WebkitLineClamp: 2,
                    overflow: 'hidden',
                    overflowWrap: 'anywhere',
                  }}
                >
                  {getStepName(step.title, step.detail)}
                </Typography>
                <Typography variant="caption" noWrap sx={{ opacity: 0.75 }}>{status}{classification.label === 'Technical Check' ? ' · Technical' : ''}</Typography>
              </Box>
            </Button>
          )
        })}
      </Box>
      <FormControl fullWidth size="small" sx={{ display: { xs: 'block', md: 'none' }, mt: 1 }}>
        <Select
          value={activeIndex}
          onChange={(event) => onSelect(Number(event.target.value))}
          inputProps={{ 'aria-label': 'Select investigation step' }}
        >
          {path.map((step, index) => (
            <MenuItem key={`${step.step}-${step.phase}`} value={index} disabled={index > visitedThrough}>
              Step {index + 1} · {getStepName(step.title, step.detail)}
            </MenuItem>
          ))}
        </Select>
      </FormControl>
    </Paper>
  )
}

function InvestigationStepCard({
  step,
  index,
  total,
  details,
  outcome,
  technicalValidation,
  technicalEvidence,
  escalationTeam,
  escalationCondition,
  compact = false,
  onDecision,
}: {
  step: OperationsInvestigationStep
  index: number
  total: number
  details: ReturnType<typeof getUniqueStepDetails>[number]
  outcome?: InvestigationDecision
  technicalValidation: string[]
  technicalEvidence: OperationsTriageResult['technicalEvidence']
  escalationTeam: string
  escalationCondition: string
  compact?: boolean
  onDecision: (outcome: InvestigationDecision) => void
}) {
  const classification = getStepCardType(step.phase, step.title, step.detail)
  const errorGuidance = step.ifFailed.trim()
  const verifiedGuidance = step.ifPassed.trim()
  const availableTechnicalChecks = technicalValidation.filter((item) => item.trim())
  const availableTechnicalEvidence = technicalEvidence.filter((item) => item.content.trim())
  return (
    <Paper
      component="article"
      aria-label={`Step ${index + 1}: ${getStepName(step.title, step.detail)}`}
      variant="outlined"
      sx={{
        p: { xs: 1.5, md: 2 },
        borderTop: `3px solid ${classification.color}`,
        borderColor: outcome === 'verified' ? alpha(tokens.success, 0.55) : outcome === 'issue' ? alpha(tokens.warning, 0.65) : outcome === 'technical' ? alpha(tokens.primary, 0.55) : tokens.border,
        boxShadow: compact ? 'none' : tokens.shadowSm,
      }}
    >
      <Box sx={{ display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: 1, mb: 1.25 }}>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="overline" sx={{ color: classification.color, lineHeight: 1.2 }}>
            STEP {index + 1} OF {total} · {step.phase || classification.label}
          </Typography>
          <Typography variant={compact ? 'subtitle1' : 'h5'} sx={{ fontWeight: 750, overflowWrap: 'anywhere' }}>
            {getStepName(step.title, step.detail)}
          </Typography>
        </Box>
        <Chip size="small" label={outcome ? decisionLabel(outcome) : classification.label} color={decisionColor(outcome)} variant={outcome ? 'filled' : 'outlined'} sx={{ flexShrink: 0 }} />
      </Box>

      <GuidanceField label="Check or action" text={step.detail.trim() || step.title} />
      {step.purpose.trim() && step.purpose.trim() !== step.detail.trim() && (
        <GuidanceField label="How to verify" text={step.purpose.trim()} />
      )}
      {step.expectedResult.trim() && (
        <GuidanceField label="Expected result" text={step.expectedResult.trim()} />
      )}

      {(details.why.length + details.causes.length + details.evidence.length + details.escalation.length + details.operational.length + details.technical.length > 0) && (
        <Accordion disableGutters elevation={0} sx={{ mt: 0.75, '&:before': { display: 'none' }, borderTop: `1px solid ${tokens.border}` }}>
          <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />} sx={{ px: 0, minHeight: 40 }}>
            <Typography variant="body2" sx={{ fontWeight: 700 }}>Additional investigation notes</Typography>
          </AccordionSummary>
          <AccordionDetails sx={{ px: 0, pt: 0 }}>
            <Box sx={{ display: 'grid', gap: 1 }}>
              <NoteList title="Why this check matters" items={details.why} />
              <NoteList title="Common failure causes" items={details.causes} />
              <NoteList title="Evidence to capture" items={details.evidence} />
              <NoteList title="Escalation guidance" items={details.escalation} />
              <NoteList title="Operational notes" items={details.operational} />
              <NoteList title="Technical context" items={details.technical} />
            </Box>
          </AccordionDetails>
        </Accordion>
      )}

      <Box sx={{ mt: 1.5 }}>
        <Typography variant="subtitle2" sx={{ fontWeight: 750, mb: 0.75 }}>Engineer decision</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>
          Choose what you observed: <strong>Verified</strong> means the expected result is present; <strong>Issue Found</strong> means the check failed or differs; <strong>Needs Technical Validation</strong> means you need technical help to confirm it.
        </Typography>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, minmax(0, 1fr))' }, gap: 0.75 }}>
          <Button
            variant={outcome === 'verified' ? 'contained' : 'outlined'}
            color="success"
            startIcon={<CheckRoundedIcon />}
            onClick={() => onDecision('verified')}
            aria-pressed={outcome === 'verified'}
          >
            Verified
          </Button>
          <Button
            variant={outcome === 'issue' ? 'contained' : 'outlined'}
            color="warning"
            startIcon={<WarningAmberRoundedIcon />}
            onClick={() => onDecision('issue')}
            aria-pressed={outcome === 'issue'}
          >
            Issue Found
          </Button>
          <Button
            variant={outcome === 'technical' ? 'contained' : 'outlined'}
            color="primary"
            startIcon={<BuildRoundedIcon />}
            onClick={() => onDecision('technical')}
            aria-pressed={outcome === 'technical'}
          >
            Needs Technical Validation
          </Button>
        </Box>
      </Box>

      {outcome === 'issue' && (
        <Alert severity="warning" sx={{ mt: 1.25 }}>
          <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Issue guidance</Typography>
          <GuidanceText text={errorGuidance || 'No step-specific corrective action was provided. Use the existing escalation guidance for this investigation.'} />
          {escalationCondition && (
            <Box sx={{ mt: 0.5 }}>
              <Typography variant="caption" sx={{ fontWeight: 750 }}>Escalation guidance</Typography>
              <GuidanceText text={escalationCondition} />
            </Box>
          )}
          {details.escalation.map((item) => (
            <Box key={item} sx={{ mt: 0.5 }}>
              <GuidanceText text={item} />
            </Box>
          ))}
        </Alert>
      )}
      {outcome === 'verified' && verifiedGuidance && (
        <Alert severity="success" sx={{ mt: 1.25 }}>
          <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Verified guidance</Typography>
          <GuidanceText text={verifiedGuidance} />
        </Alert>
      )}
      {outcome === 'technical' && (
        <Alert severity="info" sx={{ mt: 1.25 }}>
          <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Technical validation selected · Step remains open</Typography>
          <Typography variant="body2">
            Review the available checks and evidence below. Record the result, then continue when you are ready.
          </Typography>
          {availableTechnicalChecks.length > 0 && (
            <Box sx={{ mt: 1 }}>
              <Typography variant="caption" sx={{ fontWeight: 750 }}>Playbook technical checks</Typography>
              <Box component="ul" sx={{ my: 0.5, pl: 2.5 }}>
                {availableTechnicalChecks.map((item) => (
                  <Box component="li" key={item}><GuidanceText text={item} /></Box>
                ))}
              </Box>
            </Box>
          )}
          {availableTechnicalEvidence.map((item) => (
            <Box key={item.title} sx={{ mt: 1 }}>
              <Typography variant="caption" sx={{ fontWeight: 750 }}>{item.title}</Typography>
              <GuidanceText text={item.content} />
            </Box>
          ))}
          {availableTechnicalChecks.length === 0 && availableTechnicalEvidence.length === 0 && (
            <Box sx={{ mt: 1 }}>
              <Typography variant="caption" sx={{ fontWeight: 750 }}>No playbook-specific technical checklist was provided. For a useful handoff:</Typography>
              <Box component="ul" sx={{ my: 0.5, pl: 2.5 }}>
                <Box component="li"><Typography variant="body2">Record the check, expected result, what actually happened, affected scope, and timestamp.</Typography></Box>
                <Box component="li"><Typography variant="body2">Attach relevant logs or request/correlation IDs if available.</Typography></Box>
                <Box component="li"><Typography variant="body2">Share the evidence with {escalationTeam || 'the owning support team'}.</Typography></Box>
              </Box>
              {escalationCondition && (
                <Typography variant="body2" sx={{ mt: 0.5 }}>
                  Escalate when: {escalationCondition}
                </Typography>
              )}
            </Box>
          )}
        </Alert>
      )}
    </Paper>
  )
}

function GuidanceField({ label, text }: { label: string; text: string }) {
  return (
    <Box sx={{ py: 0.8, borderTop: `1px solid ${tokens.border}` }}>
      <Typography variant="caption" sx={{ display: 'block', color: 'text.secondary', fontWeight: 750, mb: 0.25 }}>{label}</Typography>
      <GuidanceText text={text} />
    </Box>
  )
}

function GuidanceText({ text, muted = false }: { text: string; muted?: boolean }) {
  const { items, explicitList } = splitGuidanceText(text)
  const color = muted ? 'text.secondary' : undefined
  if (!explicitList && items.length < 2 && text.trim().length < 180) {
    return (
      <Typography variant="body2" color={color} sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
        {text}
      </Typography>
    )
  }

  return (
    <Box component="ul" sx={{ my: 0, pl: 2.5, '& li + li': { mt: 0.5 } }}>
      {items.map((item, index) => (
        <Box component="li" key={`${index}-${item.slice(0, 24)}`}>
          <Typography variant="body2" color={color} sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
            {item}
          </Typography>
        </Box>
      ))}
    </Box>
  )
}

function splitGuidanceText(text: string): { items: string[]; explicitList: boolean } {
  const lines = text.split(/\r?\n/).map((line) => line.trim()).filter(Boolean)
  const explicitList = lines.length > 1 || lines.some((line) => /^(?:[-*•]\s*|\d+[.)]\s+)/.test(line))
  if (explicitList) {
    return {
      explicitList: true,
      items: lines.map((line) => line.replace(/^(?:[-*•]\s*|\d+[.)]\s*)/, '').trim()).filter(Boolean),
    }
  }

  const protectedText = text
    .replace(/\b(?:e\.g|i\.e|vs|etc|approx|Mr|Mrs|Dr|No)\./gi, (abbreviation) => abbreviation.replace(/\./g, '\uE000'))
    .replace(/\s+/g, ' ')
    .trim()
  const items = protectedText
    .split(/(?<=[.!?;])\s+(?=[A-Z0-9])/u)
    .map((item) => item.replace(/\uE000/g, '.').trim())
    .filter(Boolean)
  return { items: items.length > 0 ? items : [text.trim()], explicitList: false }
}

function NoteList({ title, items }: { title: string; items: string[] }) {
  if (items.length === 0) return null
  return (
    <Box>
      <Typography variant="caption" sx={{ fontWeight: 750 }}>{title}</Typography>
      {items.map((item) => <GuidanceText key={item} text={item} muted />)}
    </Box>
  )
}

function ContextPanel({
  result,
  playbook,
  escalationTeam,
  mostCommonOutcome,
}: {
  result: OperationsTriageResult
  playbook: OperationsTriageResult['relatedPlaybooks'][number] | undefined
  escalationTeam: string
  mostCommonOutcome: string
}) {
  const content = (
    <Box sx={{ display: 'grid', gap: 1.5 }}>
      <ContextField label="Affected area" value={result.relatedModule || 'Not identified'} />
      <ContextField label="Suggested escalation team" value={escalationTeam || 'Not identified'} icon={<HubOutlinedIcon fontSize="small" />} />
      <ContextField label="Most common outcome" value={mostCommonOutcome || 'Not available'} />
      <Box>
        <Typography variant="caption" color="text.secondary">Related playbook</Typography>
        <Typography variant="body2" sx={{ fontWeight: 700, mt: 0.25 }}>
          {playbook?.title || 'No related playbook returned'}
        </Typography>
        {playbook && (
          <Typography variant="caption" color="text.secondary">
            {playbook.domain || playbook.kind || 'Playbook'} · {formatKbReference(playbook.key)}
          </Typography>
        )}
      </Box>
      <Divider />
      <Box>
        <Typography variant="caption" color="text.secondary">Investigation notes</Typography>
        <Typography variant="body2" sx={{ mt: 0.35, whiteSpace: 'pre-wrap' }}>
          {result.issueSummary || 'No additional issue summary was provided.'}
        </Typography>
        {result.symptoms.length > 0 && (
          <Box component="ul" sx={{ my: 0.75, pl: 2.5 }}>
            {result.symptoms.map((symptom) => <li key={symptom}><Typography variant="body2">{symptom}</Typography></li>)}
          </Box>
        )}
        {result.guidanceNotice && <Typography variant="caption" color="text.secondary">{result.guidanceNotice}</Typography>}
      </Box>
      <Divider />
      <Box>
        <Typography variant="caption" color="text.secondary">Available resolution guidance</Typography>
        <Typography variant="body2" sx={{ fontWeight: 700, mt: 0.35 }}>
          {result.expectedOutcome || 'No resolution recommendation was provided.'}
        </Typography>
        {result.commonResolutionCategories.map((item) => (
          <Typography key={item.label} variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
            {item.label}
          </Typography>
        ))}
      </Box>
    </Box>
  )

  return (
    <>
      <Accordion defaultExpanded variant="outlined" sx={{ display: { xs: 'block', xl: 'none' }, '&:before': { display: 'none' } }}>
        <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
          <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Investigation context</Typography>
        </AccordionSummary>
        <AccordionDetails>{content}</AccordionDetails>
      </Accordion>
      <Paper variant="outlined" sx={{ display: { xs: 'none', xl: 'block' }, p: 1.75, position: 'sticky', top: 154, maxHeight: 'calc(100vh - 174px)', overflow: 'auto' }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.75, mb: 1.5 }}>
          <MenuBookOutlinedIcon color="primary" fontSize="small" />
          <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Investigation context</Typography>
        </Box>
        {content}
      </Paper>
    </>
  )
}

function ContextField({ label, value, icon }: { label: string; value: string; icon?: ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="text.secondary">{label}</Typography>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5 }}>
        {icon && <Box sx={{ color: tokens.accent, display: 'flex' }}>{icon}</Box>}
        <Typography variant="body2" sx={{ fontWeight: 700, overflowWrap: 'anywhere' }}>{value}</Typography>
      </Box>
    </Box>
  )
}

function InvestigationSummary({
  result,
  decisions,
  escalationTeam,
  copiedMessage,
  onCopy,
}: {
  result: OperationsTriageResult
  decisions: InvestigationSession['stepOutcomes']
  escalationTeam: string
  copiedMessage: string
  onCopy: () => void
}) {
  const counts = Object.values(decisions)
  const verified = counts.filter((value) => value === 'verified').length
  const issues = counts.filter((value) => value === 'issue').length
  const technical = counts.filter((value) => value === 'technical').length
  const pending = result.investigationPath.length - counts.length
  return (
    <Accordion defaultExpanded variant="outlined" sx={{ mt: 1.5, '&:before': { display: 'none' } }}>
      <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
        <Typography variant="subtitle2" sx={{ fontWeight: 750 }}>Investigation summary</Typography>
      </AccordionSummary>
      <AccordionDetails>
        <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 1, flexWrap: 'wrap', mb: 1.25 }}>
          <Typography variant="body2" sx={{ fontWeight: 700 }}>{result.issueType}</Typography>
          <Button size="small" startIcon={<ContentCopyRoundedIcon />} onClick={onCopy}>Copy Investigation Summary</Button>
        </Box>
        <Box sx={{ mb: 1.25 }}>
          <Typography variant="caption" color="text.secondary">Related playbook / KB reference</Typography>
          <Typography variant="body2" sx={{ fontWeight: 650 }}>
            {result.relatedPlaybooks[0]?.title || 'No related playbook returned'}
          </Typography>
          <Typography variant="caption" color="text.secondary">
            {formatKbReference(result.relatedPlaybooks[0]?.key)}
          </Typography>
        </Box>
        {copiedMessage && <Alert severity={copiedMessage.startsWith('Could not') ? 'warning' : 'success'} sx={{ mb: 1 }}>{copiedMessage}</Alert>}
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1 }}>
          <ProgressMetric label="Steps verified" value={verified} />
          <ProgressMetric label="Issues identified" value={issues} />
          <ProgressMetric label="Pending technical validations" value={technical} />
          <ProgressMetric label="Pending decisions" value={pending} />
        </Box>
        <Box sx={{ mt: 1.25 }}>
          <Typography variant="caption" color="text.secondary">Available resolution recommendations</Typography>
          <Typography variant="body2">{result.expectedOutcome || 'No resolution recommendation was provided.'}</Typography>
          {result.commonResolutionCategories.map((item) => (
            <Typography key={item.label} variant="body2" color="text.secondary">{item.label}</Typography>
          ))}
        </Box>
        <Box sx={{ mt: 1 }}>
          <Typography variant="caption" color="text.secondary">Suggested escalation team</Typography>
          <Typography variant="body2">{escalationTeam || 'Not identified'}</Typography>
        </Box>
      </AccordionDetails>
    </Accordion>
  )
}

function buildInvestigationSummary(
  result: OperationsTriageResult,
  decisions: InvestigationSession['stepOutcomes'],
  escalationTeam: string,
): string {
  const decisionLines = result.investigationPath.flatMap((step) => {
    const outcome = decisions[step.step]
    return outcome ? [`- Step ${step.step}: ${step.title} — ${decisionLabel(outcome)}`] : []
  })
  const resolutionGuidance = [result.expectedOutcome, ...result.commonResolutionCategories.map((item) => item.label)]
    .map((item) => item.trim())
    .filter(Boolean)

  return [
    `Investigation: ${result.issueType}`,
    `Affected area: ${result.relatedModule || 'Not identified'}`,
    `Related playbook: ${result.relatedPlaybooks[0]?.title || 'Not identified'}`,
    `KB article/version: ${formatKbReference(result.relatedPlaybooks[0]?.key)}`,
    `Decisions: ${Object.keys(decisions).length} of ${result.investigationPath.length}`,
    'Recorded outcomes:',
    ...(decisionLines.length > 0 ? decisionLines : ['- No decisions recorded']),
    `Resolution guidance: ${resolutionGuidance.length > 0 ? resolutionGuidance.join('; ') : 'Not provided'}`,
    `Suggested escalation team: ${escalationTeam || 'Not identified'}`,
  ].join('\n')
}

function formatKbReference(key?: string): string {
  if (!key) return 'No KB reference returned'
  const match = key.match(/^(KB\d+)-(.+)$/i)
  return match ? `${match[1]} · v${match[2]}` : key
}

function decisionLabel(outcome: InvestigationDecision): string {
  if (outcome === 'verified') return 'Verified'
  if (outcome === 'issue') return 'Issue Found'
  return 'Needs Technical Validation'
}

function decisionColor(outcome?: InvestigationDecision): 'success' | 'warning' | 'info' | 'default' {
  if (outcome === 'verified') return 'success'
  if (outcome === 'issue') return 'warning'
  if (outcome === 'technical') return 'info'
  return 'default'
}
