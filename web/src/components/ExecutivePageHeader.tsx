import type { ReactNode } from 'react'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { alpha } from '@mui/material/styles'
import Stack from './Flex'

interface ExecutivePageHeaderProps {
  eyebrow: string
  title: string
  subtitle: string
  icon: ReactNode
  action?: ReactNode
  accent?: string
}

export default function ExecutivePageHeader({
  eyebrow,
  title,
  subtitle,
  icon,
  action,
  accent = '#2563EB',
}: ExecutivePageHeaderProps) {
  return (
    <Box sx={{
      position: 'relative',
      overflow: 'hidden',
      mb: 3,
      px: { xs: 2.5, md: 4 },
      py: { xs: 2.75, md: 3.5 },
      borderRadius: 3,
      color: '#fff',
      background: `linear-gradient(112deg, #10213F 0%, #173B68 58%, ${accent} 100%)`,
      boxShadow: '0 16px 38px rgba(23, 43, 77, 0.14)',
      '&:after': {
        content: '""',
        position: 'absolute',
        width: 300,
        height: 300,
        right: { xs: -200, md: -110 },
        top: -190,
        borderRadius: '50%',
        border: '1px solid rgba(255,255,255,0.12)',
        boxShadow: '0 0 0 32px rgba(255,255,255,0.035), 0 0 0 68px rgba(255,255,255,0.025)',
        pointerEvents: 'none',
      },
    }}>
      <Stack direction={{ xs: 'column', md: 'row' }} justifyContent="space-between" alignItems={{ md: 'center' }} spacing={2.5} sx={{ position: 'relative', zIndex: 1 }}>
        <Stack direction="row" spacing={{ xs: 1.5, md: 2 }} alignItems="flex-start" sx={{ minWidth: 0 }}>
          <Box sx={{
            width: { xs: 42, md: 50 },
            height: { xs: 42, md: 50 },
            display: 'grid',
            placeItems: 'center',
            flexShrink: 0,
            borderRadius: 2,
            color: '#DBEAFE',
            bgcolor: 'rgba(255,255,255,0.12)',
            border: '1px solid rgba(255,255,255,0.18)',
            '& svg': { fontSize: { xs: 22, md: 26 } },
          }}>
            {icon}
          </Box>
          <Box sx={{ maxWidth: 820 }}>
            <Typography variant="overline" sx={{ color: 'rgba(219,234,254,0.9)', letterSpacing: 1.4 }}>{eyebrow}</Typography>
            <Typography variant="h3" sx={{ color: '#fff', fontSize: { xs: '1.65rem', md: '2.25rem' }, fontWeight: 800, lineHeight: 1.2, mt: 0.35 }}>
              {title}
            </Typography>
            <Typography variant="body2" sx={{ color: 'rgba(241,245,249,0.84)', mt: 0.85, maxWidth: 760 }}>
              {subtitle}
            </Typography>
          </Box>
        </Stack>
        {action && (
          <Box sx={{
            flexShrink: 0,
            '& .MuiChip-root': {
              color: '#fff',
              bgcolor: 'rgba(255,255,255,0.1)',
              borderColor: 'rgba(255,255,255,0.24)',
              '& .MuiChip-icon': { color: alpha('#fff', 0.8) },
            },
          }}>
            {action}
          </Box>
        )}
      </Stack>
    </Box>
  )
}
