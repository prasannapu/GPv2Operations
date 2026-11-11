import Chip from '@mui/material/Chip'
import type { ChipProps } from '@mui/material/Chip'

const statusColors: Record<string, string> = {
  Closed: '#16845B',
  Resolved: '#087E8B',
  InProgress: '#155EEF',
  'In Progress': '#155EEF',
  OnHold: '#B7791F',
  'On Hold': '#B7791F',
  New: '#5366A6',
  Reopened: '#C23B3B',
  Critical: '#C23B3B',
  High: '#B7791F',
  Moderate: '#087E8B',
  Low: '#73839A',
  P1: '#C23B3B',
  P2: '#B7791F',
  P3: '#087E8B',
  High_Risk: '#C23B3B',
}

interface StatusPillProps extends Omit<ChipProps, 'color'> {
  value: string
  subdued?: boolean
}

export function StatusPill({ value, subdued, ...rest }: StatusPillProps) {
  const color = statusColors[value] ?? '#5366A6'
  return (
    <Chip
      size="small"
      label={value}
      {...rest}
      sx={{
        bgcolor: `${color}12`,
        color,
        border: `1px solid ${color}30`,
        fontWeight: 600,
        fontSize: '0.7rem',
        height: 24,
        opacity: subdued ? 0.85 : 1,
        ...(rest.sx as object),
      }}
    />
  )
}

export default StatusPill
