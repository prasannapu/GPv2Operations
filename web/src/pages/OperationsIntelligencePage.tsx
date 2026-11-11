import type { ReactNode } from 'react'
import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import Typography from '@mui/material/Typography'
import QueryStatsOutlinedIcon from '@mui/icons-material/QueryStatsOutlined'
import ReplayRoundedIcon from '@mui/icons-material/ReplayRounded'
import GroupsOutlinedIcon from '@mui/icons-material/GroupsOutlined'
import FactCheckOutlinedIcon from '@mui/icons-material/FactCheckOutlined'
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded'
import { alpha } from '@mui/material/styles'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import { tokens } from '../theme'
import { SectionHeading } from '../components/SectionHeading'
import { GlassCard } from '../components/GlassCard'
import { ErrorState, PanelSkeleton, EmptyState } from '../components/States'
import Stack from '../components/Flex'
import ExecutivePageHeader from '../components/ExecutivePageHeader'
import type { OperationsAutomationOpportunity, OperationsTheme } from '../api/types'

function OverviewTab() {
  const result = useApi(api.getIntelligence, [])

  if (result.loading && !result.data) return <PanelSkeleton height={360} rows={3} />
  if (result.error || !result.data) return <ErrorState message={result.error ?? undefined} onRetry={result.reload} />

  const data = result.data
  const topTheme = data.topRepeatedInvestigations[0]
  const topEscalation = data.topEscalationPaths[0]
  const topAutomation = data.topManualActivities[0]

  return (
    <Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(3, minmax(0, 1fr))' }, gap: 1.5, mb: 3 }}>
        <ExecutiveSignal
          label="Investigation Frequency"
          value={frequencyLabel(topTheme?.occurrences ?? 0)}
          detail={topTheme?.title ?? 'No leading activity mapped'}
          icon={<ReplayRoundedIcon />}
          color={tokens.primary}
        />
        <ExecutiveSignal
          label="Escalation Frequency"
          value={frequencyLabel(topEscalation?.count ?? 0)}
          detail={topEscalation?.label ?? 'No escalation owner mapped'}
          icon={<GroupsOutlinedIcon />}
          color={tokens.accent}
        />
        <ExecutiveSignal
          label="Automation Potential"
          value={topAutomation ? 'Opportunity identified' : 'To be assessed'}
          detail={topAutomation?.suggestedOpportunity ?? 'No improvement candidate mapped'}
          icon={<FactCheckOutlinedIcon />}
          color={tokens.violet}
        />
      </Box>

      <Box component="section" aria-label="Operational focus areas" sx={{ mb: 3 }}>
        <SectionHeading
          overline="Executive overview"
          title="Operational Focus Areas"
          subtitle="Where support effort goes, how work is resolved, and where a process improvement may help."
        />
        {data.topManualActivities.length === 0
          ? <GlassCard><EmptyState message="No repeated support activities are currently mapped." /></GlassCard>
          : (
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'repeat(2, minmax(0, 1fr))' }, gap: 1.75 }}>
              {data.topManualActivities.slice(0, 8).map((activity) => {
                const theme = data.topRepeatedInvestigations.find((item) => item.key === activity.key)
                return (
                  <OperationalFocusCard
                    key={activity.key}
                    activity={activity}
                    theme={theme}
                  />
                )
              })}
            </Box>
          )}
      </Box>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1.3fr 1fr' }, gap: 1.75, mb: 3 }}>
        <GlassCard sx={{ height: '100%' }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1.2 }}>Most Frequent Support Activities</Typography>
          <Stack spacing={0.9}>
            {data.topManualActivities.slice(0, 5).map((item) => (
              <Stack key={item.key} direction="row" spacing={1} alignItems="center" justifyContent="space-between">
                <Box sx={{ minWidth: 0 }}>
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.currentActivity}</Typography>
                  <Typography variant="caption" color="text.secondary">{item.module}</Typography>
                </Box>
                <Chip size="small" variant="outlined" label={frequencyLabel(item.occurrences)} />
              </Stack>
            ))}
          </Stack>
        </GlassCard>

        <GlassCard sx={{ height: '100%' }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1.2 }}>Automation Potential</Typography>
          {data.topManualActivities.length > 0
            ? <Stack spacing={1.1}>
              {data.topManualActivities.slice(0, 4).map((item) => (
                <Box key={item.key} sx={{ p: 1.15, borderRadius: 1.5, bgcolor: tokens.surfaceAlt, border: `1px solid ${tokens.border}` }}>
                  <Typography variant="body2" sx={{ fontWeight: 700 }}>{item.suggestedOpportunity}</Typography>
                  <Typography variant="caption" color="text.secondary">{item.module} · {item.readiness === 'Ready' ? 'Concept mapped' : 'Needs validation'}</Typography>
                </Box>
              ))}
            </Stack>
            : <EmptyState message="No improvement candidates mapped yet." />}
        </GlassCard>
      </Box>

      <Box component="section" aria-label="Investigation areas" sx={{ mb: 2 }}>
        <SectionHeading
          overline="Investigation lenses"
          title="Common Focus Areas"
          subtitle="Recurring checks teams use to narrow down issues and confirm outcomes."
        />
        <GlassCard>
          {data.investigationAreaMix.length > 0
            ? <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))', xl: 'repeat(3, minmax(0, 1fr))' }, gap: 1 }}>
              {data.investigationAreaMix.map((item, index) => (
                <Stack key={item.label} direction="row" spacing={1} alignItems="center" sx={{
                  px: 1.25,
                  py: 1,
                  borderRadius: 1.5,
                  bgcolor: index % 2 === 0 ? tokens.surfaceAlt : '#fff',
                  border: `1px solid ${tokens.border}`,
                }}>
                  <Box sx={{ width: 7, height: 7, borderRadius: '50%', bgcolor: [tokens.primary, tokens.accent, tokens.violet][index % 3], flexShrink: 0 }} />
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.label}</Typography>
                </Stack>
              ))}
            </Box>
            : <EmptyState message="No investigation focus areas are mapped." />}
        </GlassCard>
      </Box>
    </Box>
  )
}

function OperationalFocusCard({ activity, theme }: { activity: OperationsAutomationOpportunity; theme?: OperationsTheme }) {
  const frequency = frequencyLabel(activity.occurrences)
  return (
    <GlassCard padding={0} sx={{ height: '100%', overflow: 'hidden' }}>
      <Box sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
        <Box sx={{
          px: 2.25,
          py: 1.6,
          background: `linear-gradient(110deg, ${alpha(tokens.primary, 0.08)}, ${alpha(tokens.accent, 0.035)})`,
          borderBottom: `1px solid ${tokens.border}`,
        }}>
          <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.5}>
            <Box sx={{ minWidth: 0 }}>
              <Typography variant="overline" sx={{ color: tokens.primary }}>{activity.module}</Typography>
              <Typography variant="subtitle1" sx={{ fontWeight: 750, lineHeight: 1.35 }}>{activity.currentActivity}</Typography>
            </Box>
            <Chip size="small" variant="outlined" label={`${frequency} investigation`} />
          </Stack>
        </Box>
        <Stack spacing={1.35} sx={{ p: 2.25, flex: 1 }}>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, minmax(0, 1fr))' }, gap: 1 }}>
            <FocusField
              label="Most frequent resolution"
              value={theme?.resolutionCategory ?? 'No resolution pattern mapped'}
              accent={tokens.primary}
            />
            <FocusField
              label="Potential improvement"
              value={activity.suggestedOpportunity}
              accent={tokens.violet}
            />
            <FocusField
              label="Expected support benefit"
              value={activity.supportImpact || activity.expectedBenefit}
              accent={tokens.success}
            />
          </Box>
          <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1} sx={{ mt: 'auto', pt: 1.1, borderTop: `1px solid ${tokens.border}` }}>
            <Typography variant="caption" color="text.secondary">
              Escalation: {theme?.escalationTeam ?? 'Owner to be confirmed'}
            </Typography>
            <Chip size="small" color="warning" variant="outlined" label="Improvement candidate" />
          </Stack>
        </Stack>
      </Box>
    </GlassCard>
  )
}

function FocusField({ label, value, accent }: { label: string; value: string; accent: string }) {
  return (
    <Box sx={{
      minWidth: 0,
      minHeight: 88,
      p: 1.15,
      borderRadius: 1.5,
      bgcolor: alpha(accent, 0.055),
      border: `1px solid ${alpha(accent, 0.2)}`,
      borderTop: `3px solid ${accent}`,
    }}>
      <Typography variant="caption" sx={{ color: accent, fontWeight: 700, display: 'block', lineHeight: 1.25, minHeight: 30 }}>
        {label}
      </Typography>
      <Typography variant="body2" sx={{ fontWeight: 650, mt: 0.45, overflowWrap: 'anywhere' }}>{value}</Typography>
    </Box>
  )
}

function ExecutiveSignal({ label, value, detail, icon, color }: { label: string; value: string; detail: string; icon: ReactNode; color: string }) {
  return (
    <GlassCard padding={2} sx={{ height: '100%' }}>
      <Stack direction="row" spacing={1.5} alignItems="center">
        <Box sx={{
          width: 44,
          height: 44,
          display: 'grid',
          placeItems: 'center',
          flexShrink: 0,
          borderRadius: 1.75,
          color,
          bgcolor: alpha(color, 0.09),
          border: `1px solid ${alpha(color, 0.18)}`,
        }}>
          {icon}
        </Box>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="caption" color="text.secondary">{label}</Typography>
          <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>{value}</Typography>
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block' }}>{detail}</Typography>
        </Box>
        <ArrowForwardRoundedIcon sx={{ ml: 'auto', color: alpha(color, 0.65), fontSize: 18 }} />
      </Stack>
    </GlassCard>
  )
}

function frequencyLabel(value: number): string {
  if (value >= 30) return 'Frequent'
  if (value >= 10) return 'Recurring'
  if (value > 0) return 'Emerging'
  return 'Not observed'
}

export default function OperationsIntelligencePage() {
  return (
    <Box>
      <ExecutivePageHeader
        eyebrow="Support operations · Executive view"
        title="Operations Intelligence"
        subtitle="Understand what support teams spend time investigating—and where consistent processes can improve outcomes."
        icon={<QueryStatsOutlinedIcon />}
        action={<Chip icon={<FactCheckOutlinedIcon />} label="Playbook-led guidance" variant="outlined" />}
      />
      <OverviewTab />
    </Box>
  )
}
