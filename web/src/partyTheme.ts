// ----------------------------------------------------------------------------
//  partyTheme.ts - the after-dark look of an adults-only party room (child-safety/03).
//
//  WHY A SECOND LOOK: anyone glancing at the phone, a child or a parent, should see at once
//  that this is not the family game. App.tsx wraps every screen of a party room in it.
//
//  It is theme.ts with the lights off: the same fonts, shapes and component rules, with the
//  palette swapped. Screens need no party branches, because they already read every color
//  from the theme. Change shape or type in theme.ts, never here.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { alpha, createTheme } from '@mui/material/styles';
import { theme } from './theme';

const night = {
  top: '#2A1B45',
  mid: '#21153A',
  bottom: '#170E2B',
  card: '#35265A',
  cardLine: '#4D3A7C',
  tabletTop: '#4A3578',
  tabletMid: '#3F2C69',
  tabletBottom: '#34235A',
  text: '#FBF4E6',
  lilac: '#C3AEFF',
  pink: '#FF8FA3',
  mint: '#5FDCC6',
  stone: '#A08FCB',
} as const;

const nightGradient = `linear-gradient(180deg, ${night.top} 0%, ${night.mid} 42%, ${night.bottom} 100%)`;
const mutedText = alpha(night.text, 0.78);

export const partyTheme = createTheme(theme, {
  palette: {
    mode: 'dark',
    primary: theme.palette.augmentColor({ color: { main: night.lilac } }),
    success: theme.palette.augmentColor({ color: { main: night.mint } }),
    error: theme.palette.augmentColor({ color: { main: night.pink } }),
    text: { primary: night.text, secondary: mutedText, disabled: alpha(night.text, 0.5) },
    background: { default: night.mid, paper: night.card },
    parchment: { top: night.top, mid: night.mid, bottom: night.bottom, gradient: nightGradient },
    sandstone: { main: night.cardLine },
    card: { main: night.card },
    tablet: {
      top: night.tabletTop,
      mid: night.tabletMid,
      bottom: night.tabletBottom,
      gradient: `linear-gradient(168deg, ${night.tabletTop} 0%, ${night.tabletMid} 52%, ${night.tabletBottom} 100%)`,
    },
    stoneSlot: { main: night.cardLine, alt: night.cardLine },
    coral: { main: night.pink },
    teal: { main: night.mint, dark: night.mint },
    stoneEdge: { main: night.stone },
    appBarIcon: { fill: alpha(night.text, 0.12), hoverFill: alpha(night.text, 0.2) },
    bottomBarScrim: { main: night.bottom },
    rosterTile: { fill: night.tabletTop, border: night.stone },
  },
  components: {
    MuiCssBaseline: { styleOverrides: { body: { background: nightGradient } } },
    MuiAppBar: { styleOverrides: { root: { color: night.text } } },
    MuiButton: {
      styleOverrides: {
        contained: { '&.Mui-disabled': { background: night.cardLine, color: mutedText } },
        outlined: {
          border: `2.5px solid ${night.lilac}`,
          background: alpha(night.lilac, 0.1),
          color: night.lilac,
          '&:hover': { border: `2.5px solid ${night.lilac}`, background: alpha(night.lilac, 0.2) },
        },
      },
    },
  },
});
