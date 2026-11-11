import { useState, type ReactNode } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import Tab from '@mui/material/Tab'
import Tabs from '@mui/material/Tabs'
import Typography from '@mui/material/Typography'
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded'
import HubOutlinedIcon from '@mui/icons-material/HubOutlined'
import MonitorHeartOutlinedIcon from '@mui/icons-material/MonitorHeartOutlined'
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded'
import FactCheckOutlinedIcon from '@mui/icons-material/FactCheckOutlined'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import type { OperationsReference } from '../api/types'
import { tokens } from '../theme'
import { GlassCard } from '../components/GlassCard'
import { SectionHeading } from '../components/SectionHeading'
import { MetricCard } from '../components/MetricCard'
import { ErrorState, PanelSkeleton, EmptyState } from '../components/States'
import Stack from '../components/Flex'
import AutomationImpactMetrics from '../components/AutomationImpactMetrics'

function ListBlock({ title, items, icon, color = tokens.primary }: { title: string; items: string[]; icon?: ReactNode; color?: string }) {
  return (
    <Box>
      <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 1 }}>
        {icon && <Box sx={{ color }}>{icon}</Box>}
        <Typography variant="subtitle2">{title}</Typography>
      </Stack>
      <Stack spacing={0.8}>
        {items.map((item) => (
          <Stack key={item} direction="row" spacing={1} alignItems="flex-start">
            <Box sx={{ width: 6, height: 6, borderRadius: '50%', bgcolor: color, mt: 0.9, flexShrink: 0 }} />
            <Typography variant="body2" sx={{ color: 'text.secondary' }}>{item}</Typography>
          </Stack>
        ))}
      </Stack>
    </Box>
  )
}

function ReferenceBlock({ title, items, icon, color = tokens.primary }: { title: string; items: OperationsReference[]; icon?: ReactNode; color?: string }) {
  return (
    <ListBlock title={title} items={items.map((item) => `${item.title} - ${item.status}`)} icon={icon} color={color} />
  )
}

export default function ModuleDetailPage({ onStartInvestigation }: { onStartInvestigation: (issue?: string) => void }) {
  const { moduleKey = '' } = useParams()
  const navigate = useNavigate()
  const result = useApi(() => api.getModule(moduleKey), [moduleKey])
  const [tab, setTab] = useState(0)

  if (result.loading && !result.data) return <PanelSkeleton height={400} rows={3} />
  if (result.error || !result.data) return <ErrorState message={result.error ?? undefined} onRetry={result.reload} />

  const data = result.data
  const summary = data.summary
  const rootCauseCategories = data.incidentIntelligence.frequentRcaCategories.map((item) => item.label)
  const frequentRcaCategories = data.incidentIntelligence.frequentRcaCategories.map((item) => item.label)
  const hasDistinctRcaCategories = rootCauseCategories.length !== frequentRcaCategories.length
    || rootCauseCategories.some((category, index) =>
      category.localeCompare(frequentRcaCategories[index] ?? '', undefined, { sensitivity: 'base' }) !== 0)

  return (
    <Box>
      <Button startIcon={<ArrowBackRoundedIcon />} onClick={() => navigate(-1)} sx={{ mb: 1.5 }}>Back</Button>

      <GlassCard sx={{ mb: 2.5 }} accent={tokens.primary}>
        <Stack direction={{ xs: 'column', lg: 'row' }} justifyContent="space-between" spacing={2}>
          <Box>
            <Typography variant="overline" sx={{ color: 'text.secondary' }}>Module detail</Typography>
            <Typography variant="h4">{summary.name}</Typography>
            <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.75, maxWidth: 850 }}>{summary.purpose}</Typography>
            <Stack direction="row" spacing={0.75} flexWrap="wrap" sx={{ mt: 1.5 }}>
              <Chip size="small" label={summary.escalationTeam} icon={<HubOutlinedIcon />} />
              <Chip size="small" label={summary.automationCandidateCount > 0 ? 'Automation potential identified' : 'Automation potential emerging'} color="warning" variant="outlined" />
            </Stack>
          </Box>
          <Box sx={{ textAlign: { xs: 'left', lg: 'right' } }}>
            <Typography variant="overline" sx={{ color: 'text.secondary' }}>P1 readiness</Typography>
            <Typography variant="h3">{Math.round(summary.p1Readiness)}%</Typography>
            <Typography variant="caption" sx={{ color: 'text.secondary' }}>Curated monitoring, runbooks, checks, and flow</Typography>
          </Box>
        </Stack>
      </GlassCard>

      <Box sx={{ borderBottom: `1px solid ${tokens.border}`, mb: 2.5 }}>
        <Tabs value={tab} onChange={(_, value: number) => setTab(value)} variant="scrollable" scrollButtons="auto">
          <Tab label="Overview" />
          <Tab label="Operations" />
          <Tab label="Investigation Playbook" />
          <Tab label="Incident Intelligence" />
          <Tab label="Automation" />
        </Tabs>
      </Box>

      {tab === 0 && (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)' }, gap: 2.5 }}>
          <GlassCard>
            <SectionHeading overline="Purpose" title="Why this module exists" />
            <Typography variant="body2" sx={{ color: 'text.secondary' }}>{data.overview.purpose}</Typography>
          </GlassCard>
          <GlassCard>
            <SectionHeading overline="Context" title="System context" />
            <Typography variant="body2" sx={{ color: 'text.secondary' }}>{data.overview.systemContext}</Typography>
          </GlassCard>
          <GlassCard>
            <ListBlock title="Dependencies" items={data.overview.dependencies} icon={<HubOutlinedIcon />} />
          </GlassCard>
          <GlassCard>
            <ListBlock title="Business functions" items={data.overview.businessFunctions} icon={<FactCheckOutlinedIcon />} color={tokens.accent} />
          </GlassCard>
        </Box>
      )}

      {tab === 1 && (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)' }, gap: 2.5 }}>
          <GlassCard><ReferenceBlock title="Monitoring" items={data.operations.monitoring} icon={<MonitorHeartOutlinedIcon />} /></GlassCard>
          <GlassCard><ReferenceBlock title="Dashboards" items={data.operations.dashboards} icon={<MonitorHeartOutlinedIcon />} color={tokens.accent} /></GlassCard>
          <GlassCard><ReferenceBlock title="Alerts" items={data.operations.alerts} icon={<WarningAmberRoundedIcon />} color={tokens.warning} /></GlassCard>
          <GlassCard><ReferenceBlock title="Reports" items={data.operations.reports} icon={<FactCheckOutlinedIcon />} color={tokens.violet} /></GlassCard>
          <GlassCard><ReferenceBlock title="Runbooks" items={data.operations.runbooks} icon={<MenuBookOutlinedIcon />} /></GlassCard>
        </Box>
      )}

      {tab === 2 && (
        <GlassCard>
          <SectionHeading overline="Investigation playbook" title="Start with the issue you are investigating" />
          <Typography variant="body2" sx={{ color: 'text.secondary', mb: 1.5 }}>
            Source knowledge stays out of this view. The Resolution Navigator presents guided checks and next actions for a specific issue.
          </Typography>
          <Button variant="contained" onClick={() => onStartInvestigation(summary.name)}>Start investigation</Button>
        </GlassCard>
      )}

      {tab === 3 && (
        <Box>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)' }, gap: 2, mb: 2.5 }}>
            <MetricCard label="RCA categories" value={data.incidentIntelligence.frequentRcaCategories.length} subtitle="Aggregated categories, not ticket-level RCA" />
            <MetricCard label="Resolution categories" value={data.incidentIntelligence.frequentResolutionCategories.length} subtitle="Common resolution outcomes" accent={tokens.accent} />
          </Box>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1.25fr 1fr' }, gap: 2.5 }}>
            <GlassCard>
              <SectionHeading overline="Investigation focus" title="Common root-cause categories" />
              <ListBlock title="Root-cause categories" items={rootCauseCategories} />
            </GlassCard>
            <GlassCard>
              <SectionHeading overline="Patterns" title="Similar incident themes" />
              <Stack spacing={1}>
                {data.incidentIntelligence.similarIncidentThemes.map((theme) => (
                  <Box key={theme.key} sx={{ p: 1.25, border: `1px solid ${tokens.border}`, borderRadius: 1.5 }}>
                    <Stack direction="row" justifyContent="space-between" spacing={1}>
                      <Typography variant="body2" sx={{ fontWeight: 600 }}>{theme.title}</Typography>
                    </Stack>
                    <Typography variant="caption" sx={{ color: 'text.secondary' }}>{theme.trend} / {theme.resolutionCategory}</Typography>
                  </Box>
                ))}
              </Stack>
            </GlassCard>
          </Box>
          <Box sx={{ mt: 2.5 }}>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: hasDistinctRcaCategories ? 'repeat(2, 1fr)' : '1fr' }, gap: 2.5 }}>
              {hasDistinctRcaCategories && (
                <GlassCard>
                  <ListBlock title="Frequent RCA categories" items={frequentRcaCategories} />
                </GlassCard>
              )}
              <GlassCard>
                <ListBlock
                  title="Frequent resolution categories"
                  items={data.incidentIntelligence.frequentResolutionCategories.map((item) => item.label)}
                  color={tokens.accent}
                />
              </GlassCard>
            </Box>
          </Box>
        </Box>
      )}

      {tab === 4 && (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'repeat(2, 1fr)' }, gap: 2.5 }}>
          <GlassCard>
            <SectionHeading overline="Manual activity" title="Repeated support work" />
            <Stack spacing={1.1}>
              {data.automation.manualActivities.length === 0 && <EmptyState message="No repeated manual activities identified." />}
              {data.automation.manualActivities.map((item) => (
                <Box key={item.key} sx={{ p: 1.3, border: `1px solid ${tokens.border}`, borderRadius: 1.5 }}>
                  <Stack direction="row" justifyContent="space-between" spacing={1}>
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.currentActivity}</Typography>
                  </Stack>
                  <Typography variant="caption" sx={{ color: 'text.secondary' }}>{item.priority} priority / {item.readiness}</Typography>
                </Box>
              ))}
            </Stack>
          </GlassCard>
          <GlassCard>
            <SectionHeading overline="Opportunities" title="Suggested automation" />
            <Stack spacing={1.1}>
              {data.automation.opportunities.map((item) => (
                <Box key={item.key} sx={{ p: 1.3, bgcolor: tokens.surfaceAlt, borderRadius: 1.5 }}>
                  <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.5 }}>
                    <AutoAwesomeOutlinedIcon sx={{ fontSize: 18, color: tokens.warning }} />
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.suggestedOpportunity}</Typography>
                  </Stack>
                  <AutomationImpactMetrics opportunity={item} />
                </Box>
              ))}
            </Stack>
          </GlassCard>
        </Box>
      )}
    </Box>
  )
}
