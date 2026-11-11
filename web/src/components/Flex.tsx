import MuiStack from '@mui/material/Stack'
import type { StackProps } from '@mui/material/Stack'
import type { SxProps, Theme } from '@mui/material/styles'

type FlexAlign = 'flex-start' | 'center' | 'flex-end' | 'stretch' | 'baseline'
type FlexJustify =
  | 'flex-start'
  | 'center'
  | 'flex-end'
  | 'space-between'
  | 'space-around'
  | 'space-evenly'

interface CompatStackProps extends StackProps {
  alignItems?: FlexAlign | Record<string, FlexAlign>
  justifyContent?: FlexJustify | Record<string, FlexJustify>
  flexWrap?: 'wrap' | 'nowrap' | 'wrap-reverse' | Record<string, string>
}

/**
 * MUI v9 removed flex system props from Stack. This thin wrapper keeps the
 * ergonomic API used across the app by routing them through `sx`.
 */
export function Stack({ alignItems, justifyContent, flexWrap, sx, ...rest }: CompatStackProps) {
  const merged = {
    ...(Array.isArray(sx) ? {} : (sx as object)),
    alignItems,
    justifyContent,
    flexWrap,
  } as SxProps<Theme>

  return <MuiStack {...rest} sx={merged} />
}

export default Stack
