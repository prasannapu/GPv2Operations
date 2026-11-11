import { useMemo, useState, type ReactNode } from 'react'
import Accordion from '@mui/material/Accordion'
import AccordionDetails from '@mui/material/AccordionDetails'
import AccordionSummary from '@mui/material/AccordionSummary'
import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import InputAdornment from '@mui/material/InputAdornment'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import FactCheckOutlinedIcon from '@mui/icons-material/FactCheckOutlined'
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined'
import MonitorHeartOutlinedIcon from '@mui/icons-material/MonitorHeartOutlined'
import LightbulbOutlinedIcon from '@mui/icons-material/LightbulbOutlined'
import RuleOutlinedIcon from '@mui/icons-material/RuleOutlined'
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import type { KnowledgeModule } from '../api/types'
import { tokens } from '../theme'
import { SectionHeading } from '../components/SectionHeading'
import { ErrorState, PanelSkeleton, EmptyState } from '../components/States'
import Stack from '../components/Flex'

function KnowledgeSection({ title, items, icon, color }: { title: string; items: string[]; icon: ReactNode; color: string }) {
  return (
    <Box>
      <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 1 }}>
        <Box sx={{ color }}>{icon}</Box>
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

function matches(module: KnowledgeModule, query: string) {
  if (!query) return true
  const text = [
    module.name,
    ...module.l1Checks,
    ...module.l2Checks,
    ...module.operationalLearnings,
    ...module.monitoringInformation,
    ...module.runbooks,
    ...module.validationProcesses,
    ...module.knownGaps,
  ].join(' ').toLowerCase()
  return text.includes(query)
}

export function KnowledgeAndRunbooks() {
  const result = useApi(api.getKnowledge, [])
  const [search, setSearch] = useState('')
  const query = search.trim().toLowerCase()
  const modules = useMemo(() => (result.data?.modules ?? []).filter((module) => matches(module, query)), [query, result.data])

  if (result.loading && !result.data) return <PanelSkeleton height={360} rows={3} />
  if (result.error || !result.data) return <ErrorState message={result.error ?? undefined} onRetry={result.reload} />

  return (
    <Box>
      <SectionHeading
        overline="Operational reference"
        title="Knowledge & Runbooks"
        subtitle="L1 and L2 checks, operational learnings, monitoring information, runbooks, validation processes, and known gaps. Detailed architecture documentation is intentionally excluded."
        action={
          <TextField
            size="small"
            placeholder="Search checks and runbooks"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            sx={{ minWidth: { xs: '100%', sm: 300 } }}
            slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchRoundedIcon fontSize="small" /></InputAdornment> } }}
          />
        }
      />

      {modules.length === 0 && <EmptyState message="No knowledge matches the current search." />}

      <Stack spacing={1.25}>
        {modules.map((module) => (
          <Accordion key={module.key} disableGutters sx={{ border: `1px solid ${tokens.border}`, borderRadius: '8px !important', '&:before': { display: 'none' }, boxShadow: 'none' }}>
            <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
              <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={2} sx={{ width: '100%', pr: 2 }}>
                <Typography sx={{ fontWeight: 700 }}>{module.name}</Typography>
                <Stack direction="row" spacing={0.75}>
                  <Chip size="small" label={`${module.l1Checks.length} L1`} variant="outlined" />
                  <Chip size="small" label={`${module.l2Checks.length} L2`} variant="outlined" />
                  <Chip size="small" label={`${module.knownGaps.length} gaps`} color={module.knownGaps.length > 0 ? 'warning' : 'default'} variant="outlined" />
                </Stack>
              </Stack>
            </AccordionSummary>
            <AccordionDetails>
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)' }, gap: 2.5 }}>
                <KnowledgeSection title="L1 checks" items={module.l1Checks} icon={<FactCheckOutlinedIcon />} color={tokens.primary} />
                <KnowledgeSection title="L2 checks" items={module.l2Checks} icon={<FactCheckOutlinedIcon />} color={tokens.accent} />
                <KnowledgeSection title="Operational learnings" items={module.operationalLearnings} icon={<LightbulbOutlinedIcon />} color={tokens.violet} />
                <KnowledgeSection title="Monitoring information" items={module.monitoringInformation} icon={<MonitorHeartOutlinedIcon />} color={tokens.success} />
                <KnowledgeSection title="Runbooks" items={module.runbooks} icon={<MenuBookOutlinedIcon />} color={tokens.primary} />
                <KnowledgeSection title="Validation processes" items={module.validationProcesses} icon={<RuleOutlinedIcon />} color={tokens.accent} />
                <KnowledgeSection title="Known gaps" items={module.knownGaps} icon={<WarningAmberRoundedIcon />} color={tokens.warning} />
              </Box>
            </AccordionDetails>
          </Accordion>
        ))}
      </Stack>
    </Box>
  )
}

export default KnowledgeAndRunbooks
