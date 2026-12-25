// ----------------------------------------------------------------------------
//  HomeHero - the glowing stone tablet that introduces the game.
//
//  Top to bottom: the mascot, the wordmark, one plain sentence saying what this is, and a
//  worked example of a round. A stranger should understand the game from this alone.
// ----------------------------------------------------------------------------

import { alpha, useTheme } from '@mui/material/styles';
import { Box, Typography, useMediaQuery } from '@mui/material';
import { HeroGuardian } from '../../components';
import { RoundExample } from './RoundExample';

export function HomeHero() {
  const theme = useTheme();
  const roomy = useMediaQuery(theme.breakpoints.up('md'));
  const { primary, gold, stoneEdge, common, parchment, tablet } = theme.palette;

  return (
    <Box sx={{ position: 'relative', width: '100%' }}>
      {/* The purple and gold glow behind the tablet. */}
      <Box
        aria-hidden
        sx={{
          position: 'absolute',
          top: '46%',
          left: '50%',
          transform: 'translate(-50%, -50%)',
          width: 480,
          height: 480,
          borderRadius: '50%',
          pointerEvents: 'none',
          background: `radial-gradient(circle, ${alpha(primary.main, 0.3)} 0%, ${alpha(gold.main, 0.14)} 42%, ${alpha(parchment.mid, 0)} 70%)`,
        }}
      />

      <Box
        sx={{
          position: 'relative',
          px: { xs: 5.5, md: 8 },
          pt: { xs: 4, md: 7 },
          pb: { xs: 5, md: 8 },
          borderRadius: '96px 96px 30px 30px',
          background: tablet.gradient,
          boxShadow: [
            `0 26px 50px -22px ${alpha(primary.main, 0.55)}`,
            `inset 0 3px 0 ${alpha(common.white, 0.55)}`,
            `inset 0 -5px 14px ${alpha(stoneEdge.main, 0.4)}`,
            `0 0 0 6px ${alpha(common.white, 0.3)}`,
          ].join(', '),
        }}
      >
        {/* The carved rim. */}
        <Box
          aria-hidden
          sx={{
            position: 'absolute',
            inset: '7px',
            borderRadius: '89px 89px 23px 23px',
            border: `2.5px solid ${alpha(stoneEdge.main, 0.5)}`,
            boxShadow: `inset 0 0 18px ${alpha(gold.main, 0.3)}`,
            pointerEvents: 'none',
          }}
        />

        <Box sx={{ display: 'flex', justifyContent: 'center' }}>
          <HeroGuardian width={roomy ? 132 : 84} />
        </Box>

        <Typography
          component="h1"
          sx={{
            textAlign: 'center',
            fontFamily: '"Fredoka", sans-serif',
            fontWeight: 700,
            // Shrinks on the narrowest phones so it stays inside the rim.
            fontSize: { xs: 'min(40px, 11vw)', md: 54 },
            lineHeight: 1,
            letterSpacing: '0.5px',
            textShadow: `0 2px 0 ${alpha(common.white, 0.45)}, 0 3px 6px ${alpha(stoneEdge.main, 0.35)}`,
          }}
        >
          <Box component="span" sx={{ color: 'primary.main' }}>
            Quibble
          </Box>
          <Box component="span" sx={{ color: 'gold.main' }}>
            Stone
          </Box>
        </Typography>

        <Typography sx={{ mt: 1, mb: 3, textAlign: 'center', fontSize: { xs: 16, md: 19 }, fontWeight: 700, lineHeight: 1.3 }}>
          The silly fill-in-the-blank story game
        </Typography>

        <RoundExample />
      </Box>
    </Box>
  );
}
