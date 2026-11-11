import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import type { OperationsAutomationOpportunity } from '../api/types'
import { tokens } from '../theme'

interface AutomationImpactMetricsProps {
  opportunity: OperationsAutomationOpportunity
}

const metrics = [
  { label: 'Current Manual Effort', key: 'currentManualEffort' },
  { label: 'Estimated Reduced Effort', key: 'estimatedReducedEffort' },
  { label: 'Potential Time Saved', key: 'potentialTimeSaved' },
  { label: 'Support Impact', key: 'supportImpact' },
] as const

export default function AutomationImpactMetrics({ opportunity }: AutomationImpactMetricsProps) {
  return (
    <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1, mt: 1.25 }}>
      {metrics.map((metric) => (
        <Box key={metric.key} sx={{ minWidth: 0, p: 1, borderRadius: 1, bgcolor: tokens.surfaceAlt }}>
          <Typography variant="caption" sx={{ display: 'block', color: 'text.secondary' }}>{metric.label}</Typography>
          <Typography variant="body2" sx={{ mt: 0.25, overflowWrap: 'anywhere' }}>{opportunity[metric.key]}</Typography>
        </Box>
      ))}
    </Box>
  )
}
