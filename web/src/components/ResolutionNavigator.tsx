import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Accordion from '@mui/material/Accordion'
import AccordionDetails from '@mui/material/AccordionDetails'
import AccordionSummary from '@mui/material/AccordionSummary'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import Checkbox from '@mui/material/Checkbox'
import CircularProgress from '@mui/material/CircularProgress'
import Divider from '@mui/material/Divider'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import LinearProgress from '@mui/material/LinearProgress'
import Paper from '@mui/material/Paper'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import CloseRoundedIcon from '@mui/icons-material/CloseRounded'
import BoltRoundedIcon from '@mui/icons-material/BoltRounded'
import ArrowDownwardRoundedIcon from '@mui/icons-material/ArrowDownwardRounded'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import AddRoundedIcon from '@mui/icons-material/AddRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import BuildRoundedIcon from '@mui/icons-material/BuildRounded'
import PhotoOutlinedIcon from '@mui/icons-material/PhotoOutlined'
import CrisisAlertOutlinedIcon from '@mui/icons-material/CrisisAlertOutlined'
import ManageSearchOutlinedIcon from '@mui/icons-material/ManageSearchOutlined'
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import { alpha } from '@mui/material/styles'
import { api } from '../api/client'
import type { OperationsIntelligence, OperationsTriageResult } from '../api/types'
import { tokens } from '../theme'
import Stack from './Flex'
import AutomationImpactMetrics from './AutomationImpactMetrics'

interface ResolutionNavigatorProps {
  open: boolean
  initialIssue: string
  onClose: () => void
}

const investigationGroups = [
  {
    name: 'Service Tickets',
    issues: [
      { label: 'Missing Tickets', query: 'historical tickets missing after migration' },
      { label: 'Remote Hands', query: 'Remote Hands ticket incorrectly requests approval because Approve Additional Charge permission did not sync to InSite after migration' },
      { label: 'Facility Access', query: 'facility access site disabled in Add Site dropdown' },
    ],
  },
  {
    name: 'User Management',
    issues: [
      { label: 'User Missing', query: 'user missing after migration' },
      { label: 'Permission Sync', query: 'GUM permission not synced to legacy system' },
      { label: 'Migration', query: 'user migration eligibility mismatch after migration' },
    ],
  },
  {
    name: 'Sites & Locations',
    issues: [
      { label: 'Missing Site', query: 'site disabled in Add Site dropdown' },
      { label: 'Location Visibility', query: 'Customer Care stuck loading sites because locations are missing' },
    ],
  },
  {
    name: 'Cross Connect',
    issues: [
      { label: 'Missing Ports', query: 'cross connect missing ports' },
      { label: 'Inventory Visibility', query: 'cross connect inventory locations not visible' },
    ],
    note: 'No dedicated Cross Connect playbook is available yet; searches still return the closest investigation guidance.',
  },
  {
    name: 'Login & Access',
    issues: [
      { label: 'Portal Access', query: 'Portal Access checkboxes disabled' },
      { label: 'Unable to Log In', query: 'unable to log in to GPv2' },
      { label: 'Account Authorization', query: 'Account Switcher missing an authorized account' },
    ],
  },
]

const successfulPlaybooks = [
  { title: 'Site disabled in Add Site & Locations', query: 'site disabled in Add Site dropdown' },
  { title: 'Historical Service Tickets missing after account migration', query: 'historical tickets missing after migration' },
  { title: 'GUM-to-legacy permission export mismatch', query: 'GUM permission not synced to legacy system' },
]

export default function ResolutionNavigator({ open, initialIssue, onClose }: ResolutionNavigatorProps) {
  const navigate = useNavigate()
  const issueInputRef = useRef<HTMLInputElement>(null)
  const [issue, setIssue] = useState(initialIssue)
  const [result, setResult] = useState<OperationsTriageResult | null>(null)
  const [recentInvestigations, setRecentInvestigations] = useState<string[]>([])
  const [intelligence, setIntelligence] = useState<OperationsIntelligence | null>(null)
  const [patternsError, setPatternsError] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [completedSteps, setCompletedSteps] = useState<number[]>([])
  const bestAction = result?.investigationPath.find((step) => step.phase === 'Priority check')
    ?? result?.investigationPath.find((step) => step.phase === 'Validation')
    ?? result?.investigationPath[0]

  useEffect(() => {
    if (!open || result) return
    let active = true
    void api.getIntelligence().then(
      (data) => {
        if (active) {
          setIntelligence(data)
          setPatternsError('')
        }
      },
      (requestError: unknown) => {
        if (active) setPatternsError(requestError instanceof Error ? requestError.message : 'Could not load investigation patterns.')
      },
    )
    return () => { active = false }
  }, [open, result])

  function startNewInvestigation() {
    setIssue('')
    setResult(null)
    setCompletedSteps([])
    setError('')
  }

  async function investigate(text: string) {
    const description = text.trim()
    if (description.length < 3) {
      setError('Describe the issue in at least 3 characters.')
      return
    }
    setIssue(description)
    setLoading(true)
    setResult(null)
    setCompletedSteps([])
    setError('')
    try {
      setResult(await api.triage(description))
      setRecentInvestigations((current) => [
        description,
        ...current.filter((entry) => entry.toLowerCase() !== description.toLowerCase()),
      ].slice(0, 5))
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'Could not build the investigation path.')
    } finally {
      setLoading(false)
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void investigate(issue)
  }

  function openSection(path: string) {
    onClose()
    navigate(path)
  }

  const content = (
    <Box sx={{ width: { xs: '100vw', sm: '80vw', md: '45vw', xl: '50vw' }, maxWidth: '100vw', height: '100%', display: 'flex', flexDirection: 'column' }}>
      <Box sx={{ px: { xs: 2, sm: 3 }, py: 2, background: `linear-gradient(115deg, ${alpha(tokens.primary, 0.1)}, ${alpha(tokens.accent, 0.06)})` }}>
        <Stack direction="row" justifyContent="space-between" alignItems="flex-start">
          <Stack direction="row" spacing={1.25} alignItems="center">
            <Box sx={{ width: 40, height: 40, display: 'grid', placeItems: 'center', borderRadius: 2, color: '#fff', background: `linear-gradient(135deg, ${tokens.primary}, ${tokens.accent})` }}>
              <BoltRoundedIcon />
            </Box>
            <Box>
              <Typography variant="overline" sx={{ color: tokens.accent }}>GPv2 operational control room</Typography>
              <Typography variant="h6" sx={{ fontWeight: 800, lineHeight: 1.2 }}>GPv2 Resolution Navigator</Typography>
            </Box>
          </Stack>
          <Stack direction="row" spacing={0.5} alignItems="center">
            <Button
              size="small"
              variant="outlined"
              aria-label="New Investigation"
              title="New Investigation"
              startIcon={<AddRoundedIcon />}
              onClick={startNewInvestigation}
              disabled={loading}
              sx={{
                minWidth: { xs: 36, sm: 'auto' },
                minHeight: 36,
                px: { xs: 1, sm: 1.5 },
                whiteSpace: 'nowrap',
                '& .MuiButton-startIcon': {
                  ml: { xs: 0, sm: -0.5 },
                  mr: { xs: 0, sm: 1 },
                },
              }}
            >
              <Box component="span" sx={{ display: { xs: 'none', sm: 'inline' } }}>
                New Investigation
              </Box>
            </Button>
            <IconButton aria-label="Close Resolution Navigator" onClick={onClose}><CloseRoundedIcon /></IconButton>
          </Stack>
        </Stack>
        <Typography variant="body2" sx={{ color: 'text.secondary', mt: 1.25 }}>
          Search naturally by incident description, symptoms, common issue name, or exact error message. No module selection required.
        </Typography>
        <Box component="form" onSubmit={submit} sx={{ mt: 1.5 }}>
          <Stack direction="row" spacing={1}>
            <TextField
              fullWidth
              size="small"
              value={issue}
              onChange={(event) => setIssue(event.target.value)}
              placeholder="Describe symptoms, enter a short description, or paste an error message"
              aria-label="Issue to investigate"
              inputRef={issueInputRef}
              slotProps={{ htmlInput: { maxLength: 2000 } }}
              disabled={loading}
            />
            <Button type="submit" variant="contained" disabled={loading || issue.trim().length < 3} startIcon={loading ? <CircularProgress size={16} color="inherit" /> : <SearchRoundedIcon />}>
              {loading ? 'Mapping' : 'Start Investigation'}
            </Button>
          </Stack>
        </Box>
      </Box>

      <Divider />
      <Box sx={{ p: { xs: 2, sm: 3 }, overflowY: 'auto', flex: 1 }}>
        {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}
        {!result && !loading && (
          <Stack spacing={2.25}>
            <Stack direction="row" justifyContent="space-between" alignItems="flex-end">
              <Box>
                <Typography variant="overline" sx={{ color: tokens.accent }}>Operations command center</Typography>
                <Typography variant="h6" sx={{ fontWeight: 800, lineHeight: 1.2 }}>Investigation workspace</Typography>
              </Box>
              <Chip size="small" variant="outlined" label="KB playbooks ready" />
            </Stack>

            <Box>
              <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mb: 1 }}>
                <HistoryRoundedIcon fontSize="small" color="action" />
                <Typography variant="subtitle2" sx={{ fontWeight: 800 }}>Recent Investigations</Typography>
              </Stack>
              {recentInvestigations.length > 0 ? (
                <Stack direction="row" spacing={0.75} flexWrap="wrap" useFlexGap>
                  {recentInvestigations.map((entry) => (
                    <Button key={entry} size="small" variant="outlined" onClick={() => void investigate(entry)}>
                      {entry}
                    </Button>
                  ))}
                </Stack>
              ) : (
                <Typography variant="body2" color="text.secondary">Your recent searches will appear here after your first investigation.</Typography>
              )}
            </Box>

            <Box>
              <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
                <Typography variant="subtitle2" sx={{ fontWeight: 800 }}>Investigation Categories</Typography>
                <Typography variant="caption" color="text.secondary">Choose an issue to open its playbook</Typography>
              </Stack>
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1 }}>
                {investigationGroups.map((group) => (
                  <Paper key={group.name} variant="outlined" sx={{ p: 1.25, minWidth: 0 }}>
                    <Typography variant="subtitle2" sx={{ fontWeight: 800, mb: 0.75 }}>{group.name}</Typography>
                    <Stack spacing={0.25}>
                      {group.issues.map((commonIssue) => (
                        <Button
                          key={commonIssue.label}
                          size="small"
                          color="inherit"
                          endIcon={<ArrowForwardRoundedIcon sx={{ fontSize: 16 }} />}
                          onClick={() => void investigate(commonIssue.query)}
                          sx={{ justifyContent: 'space-between', textAlign: 'left', px: 0.75, py: 0.6, textTransform: 'none', lineHeight: 1.3 }}
                        >
                          {commonIssue.label}
                        </Button>
                      ))}
                    </Stack>
                    {group.note && <Typography variant="caption" color="text.secondary">{group.note}</Typography>}
                  </Paper>
                ))}
              </Box>
            </Box>

            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1.5 }}>
              <Paper variant="outlined" sx={{ p: 1.5 }}>
                <Typography variant="subtitle2" sx={{ fontWeight: 800, mb: 1 }}>Most Common Investigation Patterns</Typography>
                {patternsError && <Alert severity="warning" sx={{ mb: 1 }}>{patternsError}</Alert>}
                {!intelligence && !patternsError && <Typography variant="body2" color="text.secondary">Loading aggregated investigation patterns…</Typography>}
                {intelligence?.topRepeatedInvestigations.slice(0, 3).map((pattern) => (
                  <Button
                    key={pattern.key}
                    fullWidth
                    size="small"
                    color="inherit"
                    onClick={() => void investigate(pattern.title)}
                    sx={{ justifyContent: 'space-between', textAlign: 'left', textTransform: 'none', mb: 0.35 }}
                  >
                    <Box sx={{ minWidth: 0 }}>
                      <Typography variant="body2" noWrap>{pattern.title}</Typography>
                      <Typography variant="caption" color="text.secondary">{pattern.module}</Typography>
                    </Box>
                    <ArrowForwardRoundedIcon fontSize="small" />
                  </Button>
                ))}
                {intelligence?.topRepeatedInvestigations.length === 0 && (
                  <Typography variant="body2" color="text.secondary">No aggregated patterns are available yet.</Typography>
                )}
              </Paper>

              <Paper variant="outlined" sx={{ p: 1.5 }}>
                <Typography variant="subtitle2" sx={{ fontWeight: 800, mb: 0.4 }}>Most Successful Playbooks</Typography>
                <Typography variant="caption" color="text.secondary" component="div" sx={{ mb: 0.75 }}>
                  Outcome rates are not tracked yet; these are available KB-backed playbooks.
                </Typography>
                {successfulPlaybooks.map((playbook) => (
                  <Button
                    key={playbook.title}
                    fullWidth
                    size="small"
                    color="inherit"
                    onClick={() => void investigate(playbook.query)}
                    sx={{ justifyContent: 'space-between', textAlign: 'left', textTransform: 'none', mb: 0.35 }}
                  >
                    {playbook.title}
                    <ArrowForwardRoundedIcon fontSize="small" />
                  </Button>
                ))}
              </Paper>
            </Box>

            <Paper variant="outlined" sx={{ p: 1.5, bgcolor: alpha(tokens.primary, 0.025) }}>
              <Typography variant="subtitle2" sx={{ fontWeight: 800, mb: 1 }}>Quick Actions</Typography>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
                <Button
                  variant="contained"
                  startIcon={<BoltRoundedIcon />}
                  onClick={() => issueInputRef.current?.focus()}
                  sx={{ flex: 1 }}
                >
                  Start Investigation
                </Button>
                <Button
                  variant="outlined"
                  startIcon={<ManageSearchOutlinedIcon />}
                  onClick={() => openSection('/explorer')}
                  sx={{ flex: 1 }}
                >
                  View Similar Patterns
                </Button>
                <Button
                  variant="outlined"
                  color="error"
                  startIcon={<CrisisAlertOutlinedIcon />}
                  onClick={() => openSection('/p1')}
                  sx={{ flex: 1 }}
                >
                  P1 Investigation
                </Button>
              </Stack>
            </Paper>
          </Stack>
        )}
        {loading && <Stack direction="row" spacing={1} alignItems="center"><CircularProgress size={20} /><Typography variant="body2">Finding the next best action…</Typography></Stack>}
        {result && (
          <Stack spacing={2}>
            <Paper variant="outlined" sx={{ p: 1.75, borderColor: alpha(tokens.primary, 0.25), bgcolor: alpha(tokens.primary, 0.025) }}>
              <Stack direction="row" justifyContent="space-between" spacing={1} alignItems="flex-start">
                <Box>
                  <Typography variant="overline" sx={{ color: tokens.accent }}>Issue classification</Typography>
                  <Typography variant="h6" sx={{ fontWeight: 800 }}>{result.issueType}</Typography>
                  <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.4 }}>{result.issueSummary}</Typography>
                </Box>
                <Chip label={`Confidence score: ${result.confidence}`} color={result.confidence === 'High' ? 'success' : result.confidence === 'Moderate' ? 'warning' : 'default'} variant="outlined" />
              </Stack>
              <Stack direction="row" spacing={0.75} flexWrap="wrap" sx={{ mt: 1.25 }}>
                <Chip size="small" label={result.relatedModule} />
                <Chip size="small" label={`${result.investigationDifficulty} path`} variant="outlined" />
              </Stack>
            </Paper>

            <Paper variant="outlined" sx={{ p: 1.5 }}>
              <Typography variant="subtitle2" sx={{ fontWeight: 800, mb: 0.75 }}>Similar Incident Themes</Typography>
              {result.similarIncidentThemes.length === 0
                ? <Typography variant="body2" color="text.secondary">No similar historical themes matched this description.</Typography>
                : (
                  <Stack spacing={0.75}>
                    {result.similarIncidentThemes.slice(0, 4).map((theme) => (
                      <Box key={theme.key}>
                        <Typography variant="body2" sx={{ fontWeight: 650 }}>{theme.title}</Typography>
                        <Typography variant="caption" color="text.secondary">{theme.module}{theme.resolutionCategory ? ` · ${theme.resolutionCategory}` : ''}</Typography>
                      </Box>
                    ))}
                  </Stack>
                )}
            </Paper>

            <Paper variant="outlined" sx={{ p: 1.5 }}>
              <Typography variant="overline" sx={{ color: tokens.accent }}>Issue symptoms</Typography>
              <Stack spacing={0.4} sx={{ mt: 0.35 }}>
                {result.symptoms.map((symptom) => (
                  <Typography key={symptom} variant="body2">{symptom}</Typography>
                ))}
              </Stack>
            </Paper>

            {bestAction && (
              <Paper sx={{ p: 1.75, color: '#fff', background: `linear-gradient(110deg, ${tokens.primary}, ${tokens.accent})` }}>
                <Typography variant="overline" sx={{ color: alpha('#fff', 0.75) }}>Next best action</Typography>
                <Typography variant="subtitle1" sx={{ fontWeight: 800 }}>{bestAction.title}</Typography>
                <Typography variant="body2" sx={{ mt: 0.5 }}>{bestAction.detail}</Typography>
              </Paper>
            )}

            <Box>
              <Typography variant="subtitle1" sx={{ fontWeight: 800, mb: 1 }}>
                {result.issueType.toLowerCase().includes('remote hands') ? 'Most Successful Investigation Path' : 'Investigation Flow'}
              </Typography>
              <Paper variant="outlined" sx={{ p: 1.25, mb: 1.25 }}>
                <Stack direction="row" justifyContent="space-between" sx={{ mb: 0.75 }}>
                  <Typography variant="body2" sx={{ fontWeight: 700 }}>Investigation progress</Typography>
                  <Typography variant="caption" sx={{ color: 'text.secondary' }}>
                    {completedSteps.length} of {result.investigationPath.length} checks complete
                  </Typography>
                </Stack>
                <LinearProgress
                  variant="determinate"
                  value={result.investigationPath.length === 0 ? 0 : completedSteps.length / result.investigationPath.length * 100}
                  aria-label="Investigation progress"
                />
              </Paper>
              <Stack spacing={0.75}>
                {result.investigationPath.map((step, index) => (
                  <Box key={`${step.step}-${step.phase}`}>
                    <Paper variant="outlined" sx={{
                      p: 1.5,
                      borderLeft: `4px solid ${step.phase === 'Escalation' ? tokens.danger : step.phase === 'Resolution' ? tokens.success : tokens.primary}`,
                      borderColor: tokens.border,
                    }}>
                      <Stack direction="row" spacing={1} alignItems="flex-start">
                        <Checkbox
                          checked={completedSteps.includes(step.step)}
                          onChange={() => setCompletedSteps((current) => current.includes(step.step)
                            ? current.filter((stepNumber) => stepNumber !== step.step)
                            : [...current, step.step])}
                          size="small"
                          slotProps={{ input: { 'aria-label': `Mark ${step.title} complete` } }}
                          sx={{ p: 0.25, mt: 0.25 }}
                        />
                        <Box sx={{ minWidth: 0 }}>
                          <Typography variant="overline" sx={{ color: 'text.secondary', lineHeight: 1.2 }}>{step.phase}</Typography>
                          <Typography variant="subtitle2">{step.title}</Typography>
                          <Typography variant="caption" component="div" sx={{ mt: 0.35, color: 'text.secondary' }}>
                            <strong>Purpose:</strong> {step.purpose}
                          </Typography>
                          <Typography variant="caption" component="div" sx={{ mt: 0.35, color: 'text.secondary' }}>
                            <strong>Check:</strong> {step.detail}
                          </Typography>
                          <Typography variant="caption" component="div" sx={{ mt: 0.35, color: 'text.secondary' }}>
                            <strong>Expected:</strong> {step.expectedResult}
                          </Typography>
                          <Typography variant="caption" component="div" sx={{ mt: 0.4, color: tokens.success }}>
                            <strong>✓ Pass → Next:</strong> {step.ifPassed}
                          </Typography>
                          <Typography variant="caption" component="div" sx={{ mt: 0.25, color: tokens.danger }}>
                            <strong>✗ Fail → Next:</strong> {step.ifFailed}
                          </Typography>
                        </Box>
                      </Stack>
                    </Paper>
                    {index < result.investigationPath.length - 1 && <Box sx={{ display: 'flex', justifyContent: 'center', height: 18, color: tokens.textMuted }}><ArrowDownwardRoundedIcon sx={{ fontSize: 18 }} /></Box>}
                  </Box>
                ))}
              </Stack>
            </Box>

            <Paper variant="outlined" sx={{ p: 1.5, bgcolor: tokens.surfaceAlt }}>
              <Typography variant="subtitle2">Escalation team</Typography>
              <Typography variant="body2" sx={{ fontWeight: 750, color: tokens.primary }}>{result.escalationTeam}</Typography>
              <Typography variant="caption" component="div" sx={{ mt: 0.65, color: 'text.secondary' }}>
                <strong>Escalate when:</strong> {result.escalationCondition}
              </Typography>
              <Typography variant="caption" component="div" sx={{ mt: 0.5, color: 'text.secondary' }}>
                <strong>Expected outcome:</strong> {result.expectedOutcome}
              </Typography>
            </Paper>

            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
              <Paper variant="outlined" sx={{ flex: 1, p: 1.5 }}>
                <Typography variant="overline" sx={{ color: 'text.secondary' }}>Common Outcomes</Typography>
                {result.mostCommonOutcomes.length === 0 && result.commonResolutionCategories.length === 0
                  ? <Typography variant="body2">No matching historical outcomes are available.</Typography>
                  : (
                    <Stack spacing={0.5} sx={{ mt: 0.5 }}>
                      {result.mostCommonOutcomes.slice(0, 3).map((item) => (
                        <Typography key={`outcome-${item.label}`} variant="body2">{item.label}</Typography>
                      ))}
                      {result.commonResolutionCategories.slice(0, 3).map((item) => (
                        <Typography key={`category-${item.label}`} variant="caption" color="text.secondary">{item.label}</Typography>
                      ))}
                    </Stack>
                  )}
              </Paper>
              <Paper variant="outlined" sx={{ flex: 1, p: 1.5 }}>
                <Typography variant="overline" sx={{ color: 'text.secondary' }}>Automation Opportunities</Typography>
                {result.relatedAutomationOpportunities.length === 0
                  ? <Typography variant="body2">No recurring automation signal matched this issue yet.</Typography>
                  : (
                    <>
                      {result.relatedAutomationOpportunities.slice(0, 3).map((opportunity) => (
                        <Box key={opportunity.key} sx={{ mt: 0.75 }}>
                          <Typography variant="body2">{opportunity.suggestedOpportunity}</Typography>
                          <AutomationImpactMetrics opportunity={opportunity} />
                        </Box>
                      ))}
                    </>
                  )}
              </Paper>
            </Stack>
            {result.screenshots && result.screenshots.length > 0 && (
              <Accordion disableGutters variant="outlined" sx={{ '&:before': { display: 'none' } }}>
                <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
                  <Stack direction="row" spacing={1} alignItems="center">
                    <PhotoOutlinedIcon fontSize="small" color="action" />
                    <Typography variant="subtitle2">
                      {result.screenshots.length === 1 ? 'View Example' : 'View Examples'}
                    </Typography>
                  </Stack>
                </AccordionSummary>
                <AccordionDetails>
                  <Stack spacing={2}>
                    {result.screenshots.map((screenshot) => (
                      <Box key={`${screenshot.title}-${screenshot.url}`}>
                        <Typography variant="subtitle2" sx={{ mb: 0.75 }}>{screenshot.title}</Typography>
                        <Box
                          component="img"
                          src={screenshot.url}
                          alt={screenshot.altText}
                          loading="lazy"
                          sx={{
                            display: 'block',
                            maxWidth: '100%',
                            maxHeight: 420,
                            width: 'auto',
                            borderRadius: 1,
                            border: '1px solid',
                            borderColor: 'divider',
                          }}
                        />
                      </Box>
                    ))}
                  </Stack>
                </AccordionDetails>
              </Accordion>
            )}
            {result.technicalEvidence.length > 0 && (
              <Box>
                <Accordion disableGutters variant="outlined" sx={{ '&:before': { display: 'none' } }}>
                  <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <BuildRoundedIcon fontSize="small" color="action" />
                      <Typography variant="subtitle2">View Technical Checks</Typography>
                    </Stack>
                  </AccordionSummary>
                  <AccordionDetails>
                    <Stack spacing={1.5}>
                      {result.technicalEvidence.some((item) => item.title.startsWith('Database team check')) && (
                        <Alert severity="info">
                          Database checks are reference guidance for authorized Database team members. Use approved read-only access, replace placeholders carefully, and share only sanitized findings in the incident.
                        </Alert>
                      )}
                      {result.technicalEvidence.map((item) => (
                        <Box key={item.title}>
                          <Typography variant="subtitle2">{item.title}</Typography>
                          {item.format === 'sql' || item.format === 'json'
                            ? (
                              <Box component="pre" sx={{
                                whiteSpace: 'pre-wrap', overflowWrap: 'anywhere', p: 1.25, mt: 0.5,
                                borderRadius: 1, bgcolor: 'action.hover', fontSize: 12, fontFamily: 'monospace',
                              }}>
                                {item.content}
                              </Box>
                            )
                            : (
                              <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.35, whiteSpace: 'pre-wrap' }}>
                                {item.content}
                              </Typography>
                            )}
                        </Box>
                      ))}
                    </Stack>
                  </AccordionDetails>
                </Accordion>
              </Box>
            )}
            <Typography variant="caption" sx={{ color: 'text.secondary' }}>{result.guidanceNotice}</Typography>
          </Stack>
        )}
      </Box>
    </Box>
  )

  return (
    <Drawer
      anchor="right"
      open={open}
      onClose={onClose}
      slotProps={{ paper: { sx: { width: { xs: '100vw', sm: '80vw', md: '45vw', xl: '50vw' }, maxWidth: '100vw' } } }}
    >
      {content}
    </Drawer>
  )
}
