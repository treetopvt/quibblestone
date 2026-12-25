// ----------------------------------------------------------------------------
//  ConsentBanner - the lightweight, one-time analytics-consent notice
//  (analytics/01, AC-05).
//
//  OPT-IN: nothing is measured until someone taps "Allow". The two choices carry
//  equal weight (same size, same style, "No thanks" first) and both are final for
//  this device, so saying no is as easy as saying yes and never brings a nag.
//
//  ADDRESSED TO GROWN-UPS: children play this, and a child's tap is not a parent's
//  permission. The wording asks for a grown-up, but it does not VERIFY one: whether
//  that is enough for a game kids use is an open question for the lawyer's review.
//
//  It is deliberately light: a slim bottom bar (NOT a modal, no backdrop), so play
//  is never blocked while it is unanswered.
//
//  HOME SCREEN ONLY (session-engine/14): it covers the bottom of the screen, which is
//  where Join, Create game and Start live. A friend opening an invite would see this
//  question INSTEAD of the Join button. Asking later costs nothing but data, because
//  nothing is measured until someone says yes.
//
//  Styling is entirely theme-driven (web/src/theme.ts) - no hex/rgb literals or
//  raw-px colors - with a FontAwesome glyph and tappable targets (README section
//  10). It respects the iOS safe-area inset (the app uses viewport-fit=cover).
//
//  Self-gating: it reads shouldPromptConsent() ONCE on mount and renders nothing
//  when analytics is unconfigured or a choice already exists - so App can mount it unconditionally.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { Box, Button, Link, Stack, Typography, useTheme } from '@mui/material';
import { useLocation } from 'react-router-dom';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { setAnalyticsConsent, shouldPromptConsent } from '../telemetry/analytics';

export function ConsentBanner() {
  const theme = useTheme();
  const { pathname } = useLocation();
  // Decide ONCE on mount whether to show (pure read of the flag + stored choice).
  // A choice made below re-persists, so this component never needs to re-query.
  const [open, setOpen] = useState<boolean>(() => shouldPromptConsent());

  if (!open || pathname !== '/') {
    return null;
  }

  // Either choice persists (so the banner never shows again) and hides it.
  const resolve = (granted: boolean) => {
    setAnalyticsConsent(granted);
    setOpen(false);
  };

  const choiceStyle = {
    height: 44,
    flex: 1,
    fontSize: 15,
    fontWeight: 700,
    color: 'text.primary',
    textTransform: 'none',
  };

  return (
    <>
      {/* The bar floats over the page, so leave room to scroll the last buttons clear of it. */}
      <Box aria-hidden sx={{ height: 180 }} />
      <Box
        role="region"
        aria-label="Analytics notice"
        sx={{
          position: 'fixed',
          left: 0,
          right: 0,
          bottom: 0,
          zIndex: theme.zIndex.snackbar,
          display: 'flex',
          justifyContent: 'center',
          px: 3,
          // Sit just above the iOS home indicator (viewport-fit=cover safe area).
          pb: 'calc(env(safe-area-inset-bottom) + 12px)',
          pointerEvents: 'none',
        }}
      >
        <Stack
          spacing={2}
          sx={{
            pointerEvents: 'auto',
            width: '100%',
            maxWidth: 460,
            bgcolor: 'card.main',
            border: `1.5px solid ${theme.palette.stoneSlot.main}`,
            borderRadius: '16px',
            boxShadow: '0 10px 28px -12px rgba(43,38,34,.35)',
            px: 4,
            py: 3,
          }}
        >
          <Stack direction="row" spacing={3} alignItems="center">
            <Box
              aria-hidden
              sx={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                flexShrink: 0,
                color: theme.palette.teal.main,
              }}
            >
              <FontAwesomeIcon icon="shield-heart" fontSize={20} />
            </Box>

            <Typography
              variant="body2"
              sx={{ flexGrow: 1, minWidth: 0, color: 'text.secondary', fontSize: 13, lineHeight: 1.35 }}
            >
              Grown-ups: may we use Google Analytics and Microsoft Clarity to improve the
              game? Names and typed words stay hidden.{' '}
              <Link href="/privacy" color="inherit">
                Read more
              </Link>
            </Typography>
          </Stack>

          <Stack direction="row" spacing={2}>
            <Button variant="outlined" onClick={() => resolve(false)} sx={choiceStyle}>
              No thanks
            </Button>
            <Button variant="outlined" onClick={() => resolve(true)} sx={choiceStyle}>
              Allow
            </Button>
          </Stack>
        </Stack>
      </Box>
    </>
  );
}
