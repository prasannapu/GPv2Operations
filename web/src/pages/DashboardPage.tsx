import { useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import LinearProgress from '@mui/material/LinearProgress'
import Typography from '@mui/material/Typography'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import CrisisAlertOutlinedIcon from '@mui/icons-material/CrisisAlertOutlined'
import ManageSearchRoundedIcon from '@mui/icons-material/ManageSearchRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined'
import PlayCircleOutlineRoundedIcon from '@mui/icons-material/PlayCircleOutlineRounded'
import TimelineRoundedIcon from '@mui/icons-material/TimelineRounded'
import GridViewRoundedIcon from '@mui/icons-material/GridViewRounded'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import { tokens } from '../theme'
import { GlassCard } from '../components/GlassCard'
import { MetricCard } from '../components/MetricCard'
import { SectionHeading } from '../components/SectionHeading'
import { ErrorState, PanelSkeleton } from '../components/States'
import Stack from '../components/Flex'
import ExecutivePageHeader from '../components/ExecutivePageHeader'

interface DashboardPageProps {
  onStartInvestigation: (issue?: string) => void
}

export default function DashboardPage({ onStartInvestigation }: DashboardPageProps) {
  const navigate = useNavigate()
  const modules = useApi(api.getModules, [])
  const intelligence = useApi(api.getIntelligence, [])
  const dashboard = useApi(api.getDashboard, [])
  const moduleRows = modules.data ?? []
  const intelligenceData = intelligence.data
  const readyModules = moduleRows.filter((module) => module.investigationPlaybooks.length > 0)
  const coverage = moduleRows.length === 0 ? 0 : (readyModules.length / moduleRows.length) * 100
  const themes = intelligenceData?.topRepeatedInvestigations ?? []
  const automationCandidate = intelligenceData?.topManualActivities[0]
  const topInvestigationArea = intelligenceData?.investigationAreaMix[0]
  const topEscalationArea = intelligenceData?.topEscalationPaths[0]

  const quickActions = [
    {
      title: 'Start Investigation',
      description: 'Get guided checks and escalation steps.',
      icon: <ManageSearchRoundedIcon />,
      onClick: () => onStartInvestigation(),
      primary: true,
    },
    {
      title: 'Explore Incidents',
      description: 'Search incidents and recurring themes.',
      icon: <SearchRoundedIcon />,
      onClick: () => navigate('/explorer'),
    },
    {
      title: 'Automation Opportunities',
      description: 'Review candidates for reducing repeat work.',
      icon: <AutoAwesomeOutlinedIcon />,
      onClick: () => navigate('/automation'),
    },
    {
      title: 'P1 Command Center',
      description: 'Open major-incident readiness and response.',
      icon: <CrisisAlertOutlinedIcon />,
      onClick: () => navigate('/p1'),
    },
  ]

  return (
    <Box>
      <ExecutivePageHeader
        eyebrow="GPv2 support operations"
        title="Operations Control Center"
        subtitle="Start an investigation, find the right support area, and move toward a clear next action."
        icon={<DashboardOutlinedIcon />}
        action={<Chip label="Support team workspace" variant="outlined" />}
      />

      <Box component="section" aria-label="Resolution coverage" sx={{ mb: 3 }}>
        {dashboard.loading && !dashboard.data
          ? <PanelSkeleton height={120} rows={1} />
          : (
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)', xl: 'repeat(4, 1fr)' }, gap: 1.75 }}>
              <MetricCard
                label="Investigation Playbooks"
                value={dashboard.data?.investigationPlaybooks ?? 0}
                subtitle="Guided flows ready for recurring issues"
                accent={tokens.primary}
                icon={<PlayCircleOutlineRoundedIcon />}
                delay={0}
              />
              <MetricCard
                label="Incident Patterns"
                value={dashboard.data?.recurringThemes ?? 0}
                subtitle="Recurring themes detected across incidents"
                accent={tokens.violet}
                icon={<TimelineRoundedIcon />}
                delay={40}
              />
              <MetricCard
                label="Module Coverage"
                value={dashboard.data?.modulesCovered ?? 0}
                subtitle="Support modules with guided resolution"
                accent={tokens.success}
                icon={<GridViewRoundedIcon />}
                delay={80}
              />
              <MetricCard
                label="Automation Opportunities"
                value={dashboard.data?.automationCandidates ?? 0}
                subtitle="Repeatable work ready to automate"
                accent={tokens.accent}
                icon={<AutoAwesomeOutlinedIcon />}
                delay={120}
              />
            </Box>
          )}
      </Box>

      <Box component="section" aria-label="Quick actions" sx={{ mb: 3 }}>
        <SectionHeading overline="Get started" title="Quick Actions" />
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)', xl: 'repeat(4, 1fr)' }, gap: 1.5 }}>
          {quickActions.map((action) => (
            <GlassCard key={action.title} padding={1.25} sx={{ height: '100%' }}>
              <Button
                fullWidth
                variant={action.primary ? 'contained' : 'outlined'}
                onClick={action.onClick}
                startIcon={action.icon}
                sx={{
                  height: '100%',
                  minHeight: 82,
                  justifyContent: 'flex-start',
                  alignItems: 'flex-start',
                  textAlign: 'left',
                  px: 1.5,
                  py: 1.25,
                  '& .MuiButton-startIcon': { mt: 0.2 },
                }}
              >
                <Box>
                  <Typography variant="subtitle2" sx={{ color: action.primary ? 'inherit' : 'text.primary' }}>
                    {action.title}
                  </Typography>
                  <Typography
                    variant="caption"
                    sx={{ display: 'block', mt: 0.35, fontWeight: 400, color: action.primary ? 'inherit' : 'text.secondary' }}
                  >
                    {action.description}
                  </Typography>
                </Box>
              </Button>
            </GlassCard>
          ))}
        </Box>
      </Box>

      <Box component="section" aria-label="Module focus areas" sx={{ mb: 3 }}>
        <SectionHeading overline="Support domains" title="Module Focus Areas" />
        {modules.loading && !modules.data
          ? <PanelSkeleton height={230} rows={2} />
          : modules.error
            ? <ErrorState message={modules.error} onRetry={modules.reload} />
            : (
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)', xl: 'repeat(3, 1fr)' }, gap: 1.75 }}>
                {moduleRows.map((module) => {
                  const commonIssue = themes.find((theme) => theme.moduleKey === module.key)
                  const isReady = module.investigationPlaybooks.length > 0

                  return (
                    <GlassCard key={module.key} interactive onClick={() => navigate(`/modules/${module.key}`)} accent={tokens.accent}>
                      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.5}>
                        <Typography variant="h6" sx={{ fontSize: '1rem' }}>{module.name}</Typography>
                        <Chip
                          size="small"
                          color={isReady ? 'success' : 'default'}
                          variant="outlined"
                          label={isReady ? 'Investigation ready' : 'Guidance needed'}
                        />
                      </Stack>
                      <Stack spacing={1.1} sx={{ mt: 1.75 }}>
                        <Box
                          sx={{
                            p: 1.25,
                            borderRadius: 1.5,
                            bgcolor: 'rgba(37, 99, 235, 0.07)',
                            borderLeft: `3px solid ${tokens.primary}`,
                          }}
                        >
                          <Typography variant="overline" sx={{ display: 'block', color: tokens.primary }}>
                            Most common issue
                          </Typography>
                          <Typography variant="body2" sx={{ fontWeight: 600 }}>
                            {commonIssue?.title ?? 'No recurring issue mapped yet'}
                          </Typography>
                        </Box>
                        <Box
                          sx={{
                            p: 1.25,
                            borderRadius: 1.5,
                            bgcolor: 'rgba(8, 126, 139, 0.08)',
                            borderLeft: `3px solid ${tokens.accent}`,
                          }}
                        >
                          <Typography variant="overline" sx={{ display: 'block', color: tokens.accent }}>
                            Common outcome
                          </Typography>
                          <Typography variant="body2" sx={{ fontWeight: 600 }}>
                            {commonIssue?.resolutionCategory ?? 'No common outcome mapped yet'}
                          </Typography>
                        </Box>
                        <Button
                          size="small"
                          endIcon={<ArrowForwardRoundedIcon />}
                          onClick={(event) => {
                            event.stopPropagation()
                            navigate(`/modules/${module.key}`)
                          }}
                          sx={{ alignSelf: 'flex-start', mt: 0.25, px: 0 }}
                        >
                          View module
                        </Button>
                      </Stack>
                    </GlassCard>
                  )
                })}
              </Box>
            )}
      </Box>

      <Box component="section" aria-label="Operational insights" sx={{ mb: 3 }}>
        <SectionHeading overline="What needs attention" title="Operational Insights" />
        {intelligence.loading && !intelligence.data
          ? <PanelSkeleton height={130} rows={1} />
          : intelligence.error
            ? <Alert severity="warning" action={<Button color="inherit" size="small" onClick={intelligence.reload}>Retry</Button>}>
              Operational insights could not be loaded: {intelligence.error}
            </Alert>
            : (
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' }, gap: 1.75 }}>
                <InsightCard
                  label="Top Investigation Area"
                  title={topInvestigationArea?.label ?? 'No investigation area identified yet'}
                  detail="Use this area to guide initial triage."
                  accent={tokens.primary}
                />
                <InsightCard
                  label="Top Escalation Area"
                  title={topEscalationArea?.label ?? 'No escalation pattern identified yet'}
                  detail="Check ownership and handoff evidence when unresolved."
                  accent={tokens.warning}
                />
                <InsightCard
                  label="Top Automation Candidate"
                  title={automationCandidate?.suggestedOpportunity ?? 'No automation candidate identified yet'}
                  detail={automationCandidate?.module ?? 'Review again as repeatable work is identified.'}
                  accent={tokens.accent}
                />
              </Box>
            )}
      </Box>

      <Box component="section" aria-label="Investigation readiness">
        <SectionHeading overline="Guided support" title="Investigation Readiness" />
        {modules.loading && !modules.data
          ? <PanelSkeleton height={160} rows={1} />
          : modules.error
            ? <Alert severity="info">Investigation readiness is unavailable until module guidance loads.</Alert>
            : (
              <GlassCard>
                <Stack spacing={2}>
                  <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} justifyContent="space-between" alignItems={{ sm: 'center' }}>
                    <Box>
                      <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>Module coverage</Typography>
                      <Typography variant="body2" color="text.secondary">
                        {readyModules.length} of {moduleRows.length} modules have guided investigation coverage.
                      </Typography>
                    </Box>
                    <Chip label={`${Math.round(coverage)}% covered`} color={coverage >= 75 ? 'success' : 'default'} variant="outlined" />
                  </Stack>
                  <LinearProgress variant="determinate" value={coverage} sx={{ height: 7, borderRadius: 4 }} />
                </Stack>
              </GlassCard>
            )}
      </Box>
    </Box>
  )
}

function InsightCard({ label, title, detail, accent }: { label: string; title: string; detail: string; accent: string }) {
  return (
    <GlassCard accent={accent} sx={{ height: '100%' }}>
      <Typography variant="overline" color="text.secondary">{label}</Typography>
      <Typography variant="subtitle1" sx={{ fontWeight: 700, mt: 0.5 }}>{title}</Typography>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>{detail}</Typography>
    </GlassCard>
  )
}
