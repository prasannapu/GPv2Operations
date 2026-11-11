import { useMemo, useState } from 'react'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import MenuItem from '@mui/material/MenuItem'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import { tokens } from '../theme'
import { GlassCard } from '../components/GlassCard'
import { ErrorState, PanelSkeleton, EmptyState } from '../components/States'
import Stack from '../components/Flex'
import ExecutivePageHeader from '../components/ExecutivePageHeader'

export default function AutomationPage() {
  const result = useApi(api.getAutomation, [])
  const [module, setModule] = useState('')
  const [search, setSearch] = useState('')

  const data = result.data
  const modules = useMemo(
    () => Array.from(new Set((data?.opportunities ?? []).map((item) => item.module))).sort(),
    [data],
  )
  const filtered = useMemo(() => {
    const query = search.trim().toLocaleLowerCase()
    return (data?.opportunities ?? []).filter((item) =>
      (!module || item.module === module)
      && (!query || `${item.currentActivity} ${item.suggestedOpportunity} ${item.module}`.toLocaleLowerCase().includes(query)),
    )
  }, [data, module, search])

  if (result.loading && !data) return <PanelSkeleton height={380} rows={3} />
  if (result.error || !data) return <ErrorState message={result.error ?? undefined} onRetry={result.reload} />

  return (
    <Box>
      <ExecutivePageHeader
        eyebrow="Continuous improvement"
        title="Automation Discovery"
        subtitle="A portfolio of support process improvements to assess and shape."
        icon={<AutoAwesomeOutlinedIcon />}
        accent={tokens.accent}
        action={<Chip label="Portfolio · Idea stage" color="warning" variant="outlined" />}
      />

      <Alert severity="info" icon={<AutoAwesomeOutlinedIcon />} sx={{ mb: 2.5 }}>
        Ideas are derived from support patterns. Status remains Idea until a portfolio owner records review or approval.
      </Alert>

      <GlassCard padding={2} sx={{ mb: 2.5 }}>
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5} alignItems={{ md: 'center' }} justifyContent="space-between">
          <Box>
            <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>Process improvement portfolio</Typography>
          </Box>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.25} sx={{ width: { xs: '100%', md: 'auto' } }}>
            <TextField
              size="small"
              label="Search improvements"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              sx={{ minWidth: { sm: 260 } }}
            />
            <TextField
              size="small"
              select
              label="Module"
              value={module}
              onChange={(event) => setModule(event.target.value)}
              sx={{ minWidth: { sm: 220 } }}
            >
              <MenuItem value="">All modules</MenuItem>
              {modules.map((item) => <MenuItem key={item} value={item}>{item}</MenuItem>)}
            </TextField>
          </Stack>
        </Stack>
      </GlassCard>

      <Box component="section" aria-label="Automation candidate backlog">
        {filtered.length === 0
          ? <GlassCard><EmptyState message="No candidates match your search or module filter." /></GlassCard>
          : (
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'repeat(2, minmax(0, 1fr))' }, gap: 1.75 }}>
              {filtered.map((item) => {
                const hasSeparateBusinessImpact = item.supportImpact.trim().localeCompare(
                  item.expectedBenefit.trim(),
                  undefined,
                  { sensitivity: 'base' },
                ) !== 0

                return (
                <GlassCard key={item.key} accent={tokens.accent} sx={{ height: '100%' }}>
                  <Stack spacing={1.5}>
                    <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.25}>
                      <Box sx={{ minWidth: 0 }}>
                        <Typography variant="overline" color="secondary.main">{item.module}</Typography>
                        <Typography variant="h6" sx={{ fontSize: '1.05rem', lineHeight: 1.35 }}>
                          {item.suggestedOpportunity}
                        </Typography>
                      </Box>
                      <Chip size="small" label="Idea" color="warning" variant="outlined" />
                    </Stack>

                    <Box sx={{ p: 1.35, borderRadius: 1.5, bgcolor: tokens.surfaceAlt, border: `1px solid ${tokens.border}` }}>
                      <Typography variant="overline" color="text.secondary">Current manual activity</Typography>
                      <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.currentActivity}</Typography>
                    </Box>

                    <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1 }}>
                      {hasSeparateBusinessImpact && (
                        <PortfolioField
                          label="Business impact"
                          value={item.supportImpact}
                          accent={tokens.primary}
                        />
                      )}
                      <PortfolioField
                        label={hasSeparateBusinessImpact ? 'Expected benefit' : 'Business impact / expected benefit'}
                        value={item.expectedBenefit}
                        accent={tokens.accent}
                      />
                      <PortfolioField
                        label="Support effort"
                        value={item.currentManualEffort}
                        note="Estimated baseline"
                        accent={tokens.violet}
                      />
                      <PortfolioField
                        label="Automation potential"
                        value={item.readiness === 'Ready' ? 'Concept mapped' : 'Needs workflow validation'}
                        accent={tokens.warning}
                      />
                    </Box>
                  </Stack>
                </GlassCard>
                )
              })}
            </Box>
          )}
      </Box>
    </Box>
  )
}

function PortfolioField({ label, value, note, accent }: { label: string; value: string; note?: string; accent: string }) {
  return (
    <Box sx={{ minWidth: 0, p: 1.2, borderRadius: 1.5, border: `1px solid ${tokens.border}` }}>
      <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mb: 0.45 }}>
        <Box sx={{ width: 6, height: 6, borderRadius: '50%', bgcolor: accent, flexShrink: 0 }} />
        <Typography variant="caption" color="text.secondary">{label}</Typography>
      </Stack>
      <Typography variant="body2" sx={{ fontWeight: 600, overflowWrap: 'anywhere' }}>{value}</Typography>
      {note && <Typography variant="caption" color="text.secondary">{note}</Typography>}
    </Box>
  )
}
