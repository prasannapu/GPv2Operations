import Box from '@mui/material/Box'
import Paper from '@mui/material/Paper'
import Typography from '@mui/material/Typography'
import { tokens } from '../theme'

interface TooltipPayloadItem {
  name?: string
  value?: number | string
  color?: string
  payload?: Record<string, unknown>
}

interface ChartTooltipProps {
  active?: boolean
  payload?: TooltipPayloadItem[]
  label?: string | number
  formatter?: (value: number | string, name: string) => string
}

export function ChartTooltip({ active, payload, label, formatter }: ChartTooltipProps) {
  if (!active || !payload || payload.length === 0) return null
  return (
    <Paper
      elevation={8}
      sx={{
        px: 1.5,
        py: 1,
        bgcolor: tokens.surface,
        color: tokens.textPrimary,
        border: `1px solid ${tokens.border}`,
        borderRadius: 1,
        minWidth: 150,
        boxShadow: tokens.shadowMd,
      }}
    >
      {label !== undefined && (
        <Typography
          variant="caption"
          sx={{ color: 'text.secondary', fontWeight: 700, display: 'block', mb: 0.5 }}
        >
          {label}
        </Typography>
      )}
      {payload.map((item, index) => (
        <Box
          key={index}
          sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 2 }}
        >
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.75 }}>
            <Box
              sx={{
                width: 8,
                height: 8,
                borderRadius: '50%',
                bgcolor: item.color,
              }}
            />
            <Typography variant="caption" sx={{ color: 'text.secondary' }}>
              {item.name}
            </Typography>
          </Box>
          <Typography variant="caption" sx={{ fontWeight: 700 }}>
            {formatter && item.value !== undefined
              ? formatter(item.value, item.name ?? '')
              : Number(item.value).toLocaleString()}
          </Typography>
        </Box>
      ))}
    </Paper>
  )
}

export default ChartTooltip
