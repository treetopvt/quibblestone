// ----------------------------------------------------------------------------
//  UtilityBar - the row of five small destinations at the foot of Home.
//
//  None of them starts a game, so they stay quieter than the play buttons. None needs the
//  live connection either, so they are never disabled.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { ButtonBase, Stack, Typography } from '@mui/material';

export interface UtilityBarProps {
  onFavorites: () => void;
  onGallery: () => void;
  onAccount: () => void;
  onGetMore: () => void;
  onSupport: () => void;
}

export function UtilityBar({ onFavorites, onGallery, onAccount, onGetMore, onSupport }: UtilityBarProps) {
  const { palette } = useTheme();
  const purple = { chip: alpha(palette.primary.main, 0.1), color: palette.primary.main };
  const items = [
    { icon: 'star', label: 'Favorites', onClick: onFavorites, ...purple },
    { icon: 'book-open', label: 'Our tales', onClick: onGallery, ...purple },
    { icon: 'user', label: 'Account', onClick: onAccount, ...purple },
    { icon: 'gift', label: 'Get more', onClick: onGetMore, chip: alpha(palette.gold.main, 0.16), color: palette.gold.dark },
    { icon: 'mug-saucer', label: 'Support', onClick: onSupport, chip: alpha(palette.coral.main, 0.14), color: palette.coral.main },
  ] as const;

  return (
    <Stack
      direction="row"
      sx={{ width: '100%', mt: 3, pt: 2, borderTop: `1.5px solid ${alpha(palette.stoneEdge.main, 0.16)}` }}
    >
      {items.map(({ icon, label, onClick, chip, color }) => (
        <ButtonBase
          key={label}
          onClick={onClick}
          sx={{ flex: '1 1 0', minWidth: 0, flexDirection: 'column', gap: 0.75, borderRadius: '13px' }}
        >
          <Stack
            aria-hidden
            alignItems="center"
            justifyContent="center"
            sx={{ width: 40, height: 40, borderRadius: '13px', fontSize: 16, bgcolor: chip, color }}
          >
            <FontAwesomeIcon icon={icon} />
          </Stack>
          <Typography
            sx={{ fontWeight: 700, fontSize: { xs: 13, sm: 14 }, lineHeight: 1.2, whiteSpace: 'nowrap', color: 'text.secondary' }}
          >
            {label}
          </Typography>
        </ButtonBase>
      ))}
    </Stack>
  );
}
