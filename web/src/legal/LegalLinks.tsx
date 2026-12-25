// ----------------------------------------------------------------------------
//  LegalLinks - the small "Privacy / Terms" row. Shown on Home (the landing page) and
//  beside the email field on Account, the places a grown-up looks before trusting a
//  children's game with anything.
// ----------------------------------------------------------------------------

import { Link, Stack } from '@mui/material';
import { Link as RouterLink } from 'react-router-dom';

// Padding, not font size, makes each quiet link a full-size tap target.
const linkStyle = { px: 3, py: 3, fontSize: 13, fontWeight: 700 };

export function LegalLinks() {
  return (
    <Stack component="nav" aria-label="Legal" direction="row" justifyContent="center">
      <Link component={RouterLink} to="/privacy" color="text.secondary" sx={linkStyle}>
        Privacy
      </Link>
      <Link component={RouterLink} to="/terms" color="text.secondary" sx={linkStyle}>
        Terms
      </Link>
    </Stack>
  );
}
