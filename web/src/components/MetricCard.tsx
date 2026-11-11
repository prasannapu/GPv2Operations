import type { ReactNode } from 'react'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { alpha } from '@mui/material/styles'
import Stack from './Flex'
import { GlassCard } from './GlassCard'
import { tokens } from '../theme'

interface MetricCardProps {
  label: string
  value: string | number
  subtitle?: string
  accent?: string
  icon?: ReactNode
  delay?: number
}

export function MetricCard({
  label,
  value,
  subtitle,
  accent = tokens.primary,
  icon,
  delay = 0,
}: MetricCardProps) {
  return (
    <GlassCard accent={accent} delay={delay} interactive sx={{ height: '100%' }}>
      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={2}>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="overline" sx={{ color: 'text.secondary', display: 'block', mb: 0.5 }}>
            {label}
          </Typography>
          <Typography sx={{ fontWeight: 800, fontSize: '2rem', lineHeight: 1.1, overflowWrap: 'anywhere' }}>
            {typeof value === 'number' ? value.toLocaleString() : value}
          </Typography>
          {subtitle && (
            <Typography variant="caption" sx={{ color: 'text.secondary', display: 'block', mt: 1 }}>
              {subtitle}
            </Typography>
          )}
        </Box>
        {icon && (
          <Box
            sx={{
              width: 44,
              height: 44,
              borderRadius: 1.5,
              display: 'grid',
              placeItems: 'center',
              color: accent,
              bgcolor: alpha(accent, 0.09),
              border: `1px solid ${alpha(accent, 0.22)}`,
              flexShrink: 0,
            }}
          >
            {icon}
          </Box>
        )}
      </Stack>
    </GlassCard>
  )
}

export default MetricCard
