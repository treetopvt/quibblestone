// ----------------------------------------------------------------------------
//  ScanToJoin - joining by pointing a phone camera at the host's screen
//  (session-engine/15).
//
//  WHY A SEPARATE VIEW: a QR code that scans across a table needs nearly the full width
//  of a phone, and the waiting room has no space for that. So the invite card gets one
//  button, and the code opens on top of everything else.
//
//  The QR code holds the SAME /join/:code link that Copy and Share hand out, so a scan
//  lands on the ordinary Join screen, including the age step of an adults-only party room.
//  It is drawn here in the browser: the room code never goes to an outside service.
//
//  It is always black on white, even in the dark party look, because many phone cameras
//  cannot read an inverted code.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { useTheme } from '@mui/material/styles';
import { Box, Button, Dialog, Stack, Typography } from '@mui/material';
import { QRCodeSVG } from 'qrcode.react';

/** The blank border scanners need around the code, in squares. Four is the QR standard. */
const QUIET_ZONE = 4;

/** A phone held sideways: too short to stack the code between two blocks of text. */
const SIDEWAYS = '@media (orientation: landscape) and (max-height: 500px)';

export interface ScanToJoinProps {
  /** The room code, for anyone whose camera will not scan. */
  code: string;
  /** The /join/:code link, exactly as Copy and Share send it. */
  joinLink: string;
  /** The site as people say it, e.g. "quibblestone.com". */
  site: string;
  /** child-safety/03: an adults-only party room. */
  adultsOnly: boolean;
}

export function ScanToJoin({ code, joinLink, site, adultsOnly }: ScanToJoinProps) {
  const theme = useTheme();
  const [open, setOpen] = useState(false);
  const close = () => setOpen(false);

  return (
    <>
      <Button variant="outlined" fullWidth onClick={() => setOpen(true)} aria-haspopup="dialog" sx={{ height: 48, fontSize: 17 }}>
        <FontAwesomeIcon icon="qrcode" style={{ width: 18, height: 18 }} />
        Show QR code to scan
      </Button>

      <Dialog
        open={open}
        onClose={close}
        fullWidth
        aria-labelledby="scan-to-join-title"
        slotProps={{ paper: { sx: { bgcolor: 'card.main', borderRadius: '26px', m: 3, maxWidth: 520 } } }}
      >
        <Box
          sx={{
            display: 'grid',
            gap: 3,
            p: 4,
            alignItems: 'center',
            justifyItems: 'center',
            textAlign: 'center',
            gridTemplateAreas: '"title" "code" "help"',
            [SIDEWAYS]: { gridTemplateColumns: 'auto 1fr', gridTemplateAreas: '"code title" "code help"' },
          }}
        >
          <Box sx={{ gridArea: 'title' }}>
            <Typography id="scan-to-join-title" component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 24 }}>
              Scan to join
            </Typography>
            <Typography sx={{ fontSize: 16, fontWeight: 600, color: 'text.secondary' }}>
              {adultsOnly ? 'Adults only. ' : ''}Point a phone camera here, then tap the link.
            </Typography>
          </Box>

          {/* As wide as the phone allows, but never so tall that Done falls off a short screen. */}
          <Box
            sx={{
              gridArea: 'code',
              width: '100%',
              maxWidth: '58dvh',
              borderRadius: '16px',
              overflow: 'hidden',
              lineHeight: 0,
              [SIDEWAYS]: { width: '76dvh', maxWidth: 'none' },
            }}
          >
            <QRCodeSVG
              value={joinLink}
              title={`QR code to join room ${code}`}
              level="M"
              marginSize={QUIET_ZONE}
              bgColor={theme.palette.common.white}
              fgColor={theme.palette.common.black}
              style={{ width: '100%', height: 'auto' }}
            />
          </Box>

          <Stack spacing={3} sx={{ gridArea: 'help', width: '100%' }}>
            <Typography sx={{ fontSize: 15, fontWeight: 600, lineHeight: 1.4 }}>
              Won't scan? Open <strong>{site}</strong>, tap <strong>Join a game</strong> and type <strong>{code}</strong>.
            </Typography>
            <Button variant="contained" fullWidth autoFocus onClick={close}>
              Done
            </Button>
          </Stack>
        </Box>
      </Dialog>
    </>
  );
}
