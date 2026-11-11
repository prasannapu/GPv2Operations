import type { ReactNode } from 'react'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'

interface SectionHeadingProps {
  overline?: string
  title: string
  subtitle?: string
  action?: ReactNode
}

export function SectionHeading({ overline, title, subtitle, action }: SectionHeadingProps) {
  return (
    <Box
      sx={{
        display: 'flex',
        alignItems: 'flex-end',
        justifyContent: 'space-between',
        gap: 2,
        mb: 2.5,
        flexWrap: 'wrap',
      }}
    >
      <Box>
        {overline && (
          <Typography variant="overline" sx={{ color: 'secondary.main' }}>
            {overline}
          </Typography>
        )}
        <Typography variant="h5">{title}</Typography>
        {subtitle && (
          <Typography variant="body2" sx={{ color: 'text.secondary', mt: 0.5, maxWidth: 720 }}>
            {subtitle}
          </Typography>
        )}
      </Box>
      {action}
    </Box>
  )
}

export default SectionHeading
