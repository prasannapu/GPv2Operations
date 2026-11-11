import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import InputAdornment from '@mui/material/InputAdornment'
import MenuItem from '@mui/material/MenuItem'
import Pagination from '@mui/material/Pagination'
import Paper from '@mui/material/Paper'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import ClearRoundedIcon from '@mui/icons-material/ClearRounded'
import OpenInNewRoundedIcon from '@mui/icons-material/OpenInNewRounded'
import ManageSearchOutlinedIcon from '@mui/icons-material/ManageSearchOutlined'
import { api } from '../api/client'
import { useApi } from '../hooks/useApi'
import { tokens } from '../theme'
import { GlassCard } from '../components/GlassCard'
import { ErrorState, EmptyState, PanelSkeleton } from '../components/States'
import { StatusPill } from '../components/StatusPill'
import Stack from '../components/Flex'
import ExecutivePageHeader from '../components/ExecutivePageHeader'

const pageSize = 12

export default function ExplorerPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [module, setModule] = useState('')
  const [category, setCategory] = useState('')
  const [trend, setTrend] = useState('')
  const [page, setPage] = useState(1)

  const result = useApi(
    () => api.getThemes({ module, category, trend, search, page, pageSize }),
    [module, category, trend, search, page],
  )

  const update = (setter: (value: string) => void, value: string) => {
    setter(value)
    setPage(1)
  }

  const clear = () => {
    setSearch('')
    setModule('')
    setCategory('')
    setTrend('')
    setPage(1)
  }

  const data = result.data
  const totalPages = data ? Math.max(1, Math.ceil(data.total / pageSize)) : 1

  return (
    <Box>
      <ExecutivePageHeader
        eyebrow="Aggregated support patterns"
        title="Incident Explorer"
        subtitle="Find recurring support themes, compare their outcomes, and open the relevant module guidance. Only aggregated patterns are shown."
        icon={<ManageSearchOutlinedIcon />}
        accent={tokens.violet}
        action={<Chip label="No customer or ticket details" color="success" variant="outlined" />}
      />

      <Paper sx={{ p: { xs: 1.5, md: 2 }, mb: 2.5, border: `1px solid ${tokens.border}`, boxShadow: tokens.shadowSm }}>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '2fr repeat(3, minmax(130px, 1fr)) auto' }, gap: 1.25, alignItems: 'center' }}>
          <TextField
            size="small"
            label="Search themes"
            value={search}
            onChange={(event) => update(setSearch, event.target.value)}
            placeholder="permission, sync, alert, badge..."
            slotProps={{
              input: {
                startAdornment: (
                  <InputAdornment position="start"><SearchRoundedIcon fontSize="small" /></InputAdornment>
                ),
              },
            }}
          />
          <TextField size="small" select label="Module" value={module} onChange={(event) => update(setModule, event.target.value)}>
            <MenuItem value="">All modules</MenuItem>
            {(data?.modules ?? []).map((item) => <MenuItem key={item} value={item}>{item}</MenuItem>)}
          </TextField>
          <TextField size="small" select label="Category" value={category} onChange={(event) => update(setCategory, event.target.value)}>
            <MenuItem value="">All categories</MenuItem>
            {(data?.categories ?? []).map((item) => <MenuItem key={item} value={item}>{item}</MenuItem>)}
          </TextField>
          <TextField size="small" select label="Trend" value={trend} onChange={(event) => update(setTrend, event.target.value)}>
            <MenuItem value="">All trends</MenuItem>
            {(data?.trends ?? []).map((item) => <MenuItem key={item} value={item}>{item}</MenuItem>)}
          </TextField>
          <Button variant="outlined" startIcon={<ClearRoundedIcon />} onClick={clear} sx={{ height: 40 }}>Clear filters</Button>
        </Box>
      </Paper>

      {result.loading && !data && <PanelSkeleton height={260} rows={2} />}
      {result.error && <ErrorState message={result.error} onRetry={result.reload} />}

      {data && (
        <>
          <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={1} sx={{ mb: 1.5 }}>
            <Box>
              <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>Matching themes</Typography>
              <Typography variant="caption" color="text.secondary">
                {data.total.toLocaleString()} aggregated patterns · Page {page} of {totalPages}
              </Typography>
            </Box>
            <Chip size="small" label="Sanitized, aggregated view" color="success" variant="outlined" />
          </Stack>

          {data.items.length === 0 ? (
            <EmptyState message="No themes match the current filters." />
          ) : (
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'repeat(2, minmax(0, 1fr))' }, gap: 1.5 }}>
              {data.items.map((theme) => (
                <GlassCard key={theme.key} padding={2} sx={{ height: '100%' }}>
                  <Stack spacing={1.35} sx={{ height: '100%' }}>
                    <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.25}>
                      <Box sx={{ minWidth: 0 }}>
                        <Typography variant="overline" color="primary.main">{theme.module}</Typography>
                        <Typography variant="subtitle1" sx={{ fontWeight: 700, lineHeight: 1.35 }}>{theme.title}</Typography>
                      </Box>
                      <Stack direction="row" spacing={0.65} alignItems="center" sx={{ flexShrink: 0 }}>
                        <Chip size="small" label={theme.occurrences} color="primary" variant="outlined" />
                        <StatusPill value={theme.trend} />
                      </Stack>
                    </Stack>
                    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
                      <Box sx={{ flex: 1 }}>
                        <Typography variant="caption" color="text.secondary">Common outcome</Typography>
                        <Typography variant="body2" sx={{ fontWeight: 600 }}>{theme.resolutionCategory}</Typography>
                      </Box>
                      <Box sx={{ flex: 1 }}>
                        <Typography variant="caption" color="text.secondary">Escalation owner</Typography>
                        <Typography variant="body2" sx={{ fontWeight: 600 }}>{theme.escalationTeam}</Typography>
                      </Box>
                    </Stack>
                    {theme.investigationAreas.length > 0 && (
                      <Stack direction="row" spacing={0.6} flexWrap="wrap" useFlexGap>
                        {theme.investigationAreas.slice(0, 3).map((area) => (
                          <Chip key={area} size="small" label={area} sx={{ bgcolor: tokens.surfaceMuted }} />
                        ))}
                      </Stack>
                    )}
                    <Button
                      size="small"
                      endIcon={<OpenInNewRoundedIcon />}
                      onClick={() => navigate(`/modules/${theme.moduleKey}`)}
                      sx={{ alignSelf: 'flex-start', mt: 'auto', px: 0 }}
                    >
                      Open module guidance
                    </Button>
                  </Stack>
                </GlassCard>
              ))}
            </Box>
          )}

          <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mt: 2 }}>
            <Typography variant="caption" sx={{ color: 'text.secondary' }}>
              Page {page} of {totalPages}
            </Typography>
            <Pagination count={totalPages} page={page} onChange={(_, value) => setPage(value)} color="primary" size="small" />
          </Stack>
        </>
      )}
    </Box>
  )
}
