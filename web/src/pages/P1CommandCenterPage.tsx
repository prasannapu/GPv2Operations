import type { ReactNode } from 'react'
import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import Accordion from '@mui/material/Accordion'
import AccordionDetails from '@mui/material/AccordionDetails'
import AccordionSummary from '@mui/material/AccordionSummary'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import LinearProgress from '@mui/material/LinearProgress'
import MenuItem from '@mui/material/MenuItem'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import OpenInNewRoundedIcon from '@mui/icons-material/OpenInNewRounded'
import MonitorHeartOutlinedIcon from '@mui/icons-material/MonitorHeartOutlined'
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined'
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded'
import HubOutlinedIcon from '@mui/icons-material/HubOutlined'
import CrisisAlertOutlinedIcon from '@mui/icons-material/CrisisAlertOutlined'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import { tokens } from '../theme'
import { GlassCard } from '../components/GlassCard'
import { ErrorState, PanelSkeleton, EmptyState } from '../components/States'
import Stack from '../components/Flex'
import ExecutivePageHeader from '../components/ExecutivePageHeader'

export default function P1CommandCenterPage() {
  const navigate = useNavigate()
  const [module, setModule] = useState('')
  const result = useApi(() => api.getP1(module || undefined), [module])
  const modules = useApi(api.getModules, [])

  if (result.loading && !result.data) return <PanelSkeleton height={380} rows={3} />
  if (result.error || !result.data) return <ErrorState message={result.error ?? undefined} onRetry={result.reload} />

  const data = result.data

  return (
    <Box>
      <ExecutivePageHeader
        eyebrow="Major incident preparation"
        title="P1 Command Center"
        subtitle="Quickly scan module readiness, escalation ownership, and response references before a major incident."
        icon={<CrisisAlertOutlinedIcon />}
        accent={tokens.danger}
        action={
          <Box sx={{ p: 0.5, borderRadius: 1.5, bgcolor: '#fff' }}>
            <TextField size="small" select label="Focus module" value={module} onChange={(event) => setModule(event.target.value)} sx={{ minWidth: 210 }}>
              <MenuItem value="">All modules</MenuItem>
              {(modules.data ?? []).map((item) => <MenuItem key={item.key} value={item.key}>{item.name}</MenuItem>)}
            </TextField>
          </Box>
        }
      />

      <Alert severity="warning" icon={<CrisisAlertOutlinedIcon />} sx={{ mb: 2.5 }}>
        Preparation reference only — readiness is based on curated module guidance, not live incident status. Historical themes appear only when incident records are available.
      </Alert>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, minmax(0, 1fr))' }, gap: 1.75, mb: 3 }}>
        <GlassCard>
          <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1.5}>
            <Box>
              <Typography variant="overline" sx={{ color: 'text.secondary' }}>Escalation ownership</Typography>
              <Typography variant="h4" sx={{ fontWeight: 800 }}>
            {data.modules.length === 0 ? 0 : Math.round(data.modules.filter((item) => Boolean(item.escalationTeam.trim())).length / data.modules.length * 100)}%
              </Typography>
            </Box>
            <HubOutlinedIcon sx={{ color: tokens.primary, fontSize: 30 }} />
          </Stack>
          <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.5 }}>Modules with a named escalation owner.</Typography>
        </GlassCard>
        <GlassCard>
          <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1.5}>
            <Box sx={{ minWidth: 110 }}>
              <Typography variant="overline" sx={{ color: 'text.secondary' }}>Response readiness</Typography>
              <Typography variant="h4" sx={{ fontWeight: 800 }}>{Math.round(data.averageReadiness)}%</Typography>
            </Box>
            <LinearProgress variant="determinate" value={data.averageReadiness} sx={{ flex: 1, height: 9, borderRadius: 5 }} />
          </Stack>
          <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.5 }}>Based on available checks, runbooks, monitoring, and response flow.</Typography>
        </GlassCard>
      </Box>

      {data.modules.length === 0 && <EmptyState message="No modules match the selected filter." />}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'repeat(2, minmax(0, 1fr))' }, gap: 1.5 }}>
        {data.modules.map((item) => (
          <Accordion key={item.key} disableGutters sx={{ height: 'fit-content', border: `1px solid ${tokens.border}`, borderRadius: '12px !important', '&:before': { display: 'none' }, boxShadow: tokens.shadowSm, overflow: 'hidden' }}>
            <AccordionSummary
              expandIcon={<ExpandMoreRoundedIcon />}
              sx={{
                minHeight: 92,
                px: 2,
                background: `linear-gradient(110deg, ${tokens.surfaceAlt}, #fff)`,
                '& .MuiAccordionSummary-content': { my: 1.5 },
              }}
            >
              <Stack spacing={1} sx={{ width: '100%', pr: 1 }}>
                <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography sx={{ fontWeight: 750 }}>{item.name}</Typography>
                    <Typography variant="caption" sx={{ color: 'text.secondary' }}>
                      {item.escalationTeam || 'Escalation owner not documented'} · {item.incidentCount} historical incidents
                    </Typography>
                  </Box>
                  <Chip size="small" label={`${Math.round(item.p1Readiness)}%`} color={item.p1Readiness >= 75 ? 'success' : 'warning'} />
                </Stack>
                <LinearProgress variant="determinate" value={item.p1Readiness} sx={{ height: 5, borderRadius: 3 }} />
              </Stack>
            </AccordionSummary>
            <AccordionDetails>
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1.25 }}>
                <ReadinessGroup title="Dependencies" icon={<HubOutlinedIcon />} items={item.dependencies} color={tokens.primary} />
                <ReadinessGroup title="Monitoring" icon={<MonitorHeartOutlinedIcon />} items={item.monitoringSources} color={tokens.accent} />
                <ReadinessGroup title="Runbooks" icon={<MenuBookOutlinedIcon />} items={item.runbooks} color={tokens.violet} />
                <ReadinessGroup title="Watch areas" icon={<WarningAmberRoundedIcon />} items={item.commonFailureAreas} color={tokens.warning} />
                <Box sx={{ gridColumn: { sm: '1 / -1' }, p: 1.35, borderRadius: 1.5, bgcolor: tokens.surfaceAlt }}>
                  <Typography variant="caption" sx={{ fontWeight: 700, color: 'text.secondary' }}>Response flow</Typography>
                  <Stack direction="row" spacing={0.7} flexWrap="wrap" useFlexGap sx={{ mt: 0.75 }}>
                    {item.standardInvestigationFlow.map((step, index) => (
                      <Chip key={step} size="small" label={`${index + 1}. ${step}`} sx={{ maxWidth: '100%', height: 'auto', '& .MuiChip-label': { display: 'block', whiteSpace: 'normal', py: 0.55 } }} />
                    ))}
                  </Stack>
                </Box>
                <Box sx={{ gridColumn: { sm: '1 / -1' } }}>
                  <Typography variant="caption" sx={{ fontWeight: 700, color: 'text.secondary' }}>Similar themes</Typography>
                  <Stack direction="row" spacing={0.7} flexWrap="wrap" useFlexGap sx={{ mt: 0.75 }}>
                    {item.previousSimilarIncidentThemes.length === 0
                      ? <Typography variant="body2" color="text.secondary">No aggregated themes available.</Typography>
                      : item.previousSimilarIncidentThemes.slice(0, 4).map((theme) => (
                        <Chip key={theme.key} size="small" variant="outlined" label={`${theme.title} · ${theme.resolutionCategory}`} />
                      ))}
                  </Stack>
                </Box>
              </Box>
              <Button size="small" endIcon={<OpenInNewRoundedIcon />} onClick={() => navigate(`/modules/${item.key}`)} sx={{ mt: 1.25 }}>
                Open module guidance
              </Button>
            </AccordionDetails>
          </Accordion>
        ))}
      </Box>
    </Box>
  )
}

function ReadinessGroup({ title, icon, items, color }: { title: string; icon: ReactNode; items: string[]; color: string }) {
  return (
    <Box sx={{ minWidth: 0, p: 1.35, borderRadius: 1.5, border: `1px solid ${tokens.border}` }}>
      <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mb: 0.8, color }}>
        {icon}
        <Typography variant="caption" sx={{ fontWeight: 700 }}>{title}</Typography>
      </Stack>
      {items.length > 0
        ? <Stack direction="row" spacing={0.6} flexWrap="wrap" useFlexGap>
          {items.map((item) => <Chip key={item} size="small" label={item} sx={{ maxWidth: '100%' }} />)}
        </Stack>
        : <Typography variant="body2" color="text.secondary">Not documented</Typography>}
    </Box>
  )
}
