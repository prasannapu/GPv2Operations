import type { ReactNode } from 'react'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import { alpha, useTheme } from '@mui/material/styles'

interface GlassCardProps {
  children: ReactNode
  accent?: string
  onClick?: () => void
  padding?: number | string
  height?: number | string
  delay?: number
  interactive?: boolean
  sx?: Record<string, unknown>
}

export function GlassCard({
  children,
  accent,
  onClick,
  padding = 2.5,
  height,
  delay = 0,
  interactive = false,
  sx,
}: GlassCardProps) {
  const theme = useTheme()
  const clickable = Boolean(onClick)
  return (
    <Card
      onClick={onClick}
      className="fade-up"
      sx={{
        height,
        cursor: clickable ? 'pointer' : 'default',
        animationDelay: `${delay}ms`,
        borderTop: accent ? `3px solid ${accent}` : undefined,
        transition: 'border-color .2s ease, box-shadow .2s ease',
        '&:hover':
          clickable || interactive
            ? {
                borderColor: alpha(accent ?? theme.palette.primary.main, 0.45),
                boxShadow: theme.shadows[3],
              }
            : undefined,
        ...sx,
      }}
    >
      <CardContent sx={{ p: padding, '&:last-child': { pb: padding } }}>{children}</CardContent>
    </Card>
  )
}

export default GlassCard
