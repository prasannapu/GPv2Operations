import Box from '@mui/material/Box'
import Stack from './Flex'
import Typography from '@mui/material/Typography'
import Button from '@mui/material/Button'
import ErrorOutlineIcon from '@mui/icons-material/ErrorOutlineRounded'
import InboxOutlinedIcon from '@mui/icons-material/InboxOutlined'

export function PanelSkeleton({ height = 320, rows = 1 }: { height?: number; rows?: number }) {
  return (
    <Stack spacing={2}>
      {Array.from({ length: rows }).map((_, index) => (
        <Box
          key={index}
          className="skeleton"
          sx={{ height: index === 0 ? height : 96, width: '100%', borderRadius: 1.5 }}
        />
      ))}
    </Stack>
  )
}

export function ErrorState({
  message,
  onRetry,
}: {
  message?: string
  onRetry?: () => void
}) {
  return (
    <Box
      sx={{
        py: 8,
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        gap: 1.5,
        textAlign: 'center',
      }}
    >
      <ErrorOutlineIcon sx={{ fontSize: 44, color: 'error.main' }} />
      <Typography variant="h6">Couldn&apos;t reach the intelligence service</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary', maxWidth: 420 }}>
        {message ?? 'The API may be offline. Start the backend on http://localhost:5080 and retry.'}
      </Typography>
      {onRetry && (
        <Button variant="contained" onClick={onRetry} sx={{ mt: 1 }}>
          Retry
        </Button>
      )}
    </Box>
  )
}

export function EmptyState({ message }: { message: string }) {
  return (
    <Box
      sx={{
        py: 8,
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        gap: 1.5,
        textAlign: 'center',
      }}
    >
      <InboxOutlinedIcon sx={{ fontSize: 44, color: 'text.secondary' }} />
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        {message}
      </Typography>
    </Box>
  )
}
