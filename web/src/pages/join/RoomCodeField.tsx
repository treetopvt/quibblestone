// ----------------------------------------------------------------------------
//  RoomCodeField - the four carved code slots on Join (session-engine/02, 14).
//
//  One real input sits invisibly over the four slots, so a tap anywhere focuses it.
//  It accepts a typed code, a pasted code, or a whole pasted invite link (parsing in
//  ./roomCode.ts). There is deliberately no maxLength on the input: the browser would
//  cut a pasted link short before we could read the code out of it.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Stack, Typography } from '@mui/material';
import { CODE_LENGTH, hasLookalike, parseRoomCode } from './roomCode';

export interface RoomCodeFieldProps {
  value: string;
  onChange: (code: string) => void;
  onBlur: () => void;
}

export function RoomCodeField({ value, onChange, onBlur }: RoomCodeFieldProps) {
  const theme = useTheme();
  const [lookalike, setLookalike] = useState(false);
  const [focused, setFocused] = useState(false);

  const handleChange = (raw: string) => {
    setLookalike(hasLookalike(raw));
    onChange(parseRoomCode(raw));
  };

  return (
    <Box>
      <Typography component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontSize: 20, fontWeight: 600, mb: 2 }}>
        Type the room code
      </Typography>
      <Box sx={{ position: 'relative' }}>
        <Stack direction="row" spacing={1.75} justifyContent="center" aria-hidden>
          {Array.from({ length: CODE_LENGTH }, (_, index) => {
            const isNext = index === Math.min(value.length, CODE_LENGTH - 1);
            return (
              <Box
                key={index}
                sx={{
                  flex: 1,
                  maxWidth: 72,
                  height: 64,
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  borderRadius: '16px',
                  bgcolor: 'stoneSlot.alt',
                  boxShadow: `inset 0 3px 7px ${alpha(theme.palette.stoneEdge.main, 0.55)}`,
                  fontFamily: '"Fredoka", sans-serif',
                  fontWeight: 600,
                  fontSize: 34,
                  color: 'primary.main',
                  // The next slot to type into glows, stronger while the keyboard is open.
                  outline: isNext ? `${focused ? 3 : 2}px solid ${alpha(theme.palette.primary.main, focused ? 1 : 0.55)}` : 'none',
                  outlineOffset: '-2px',
                }}
              >
                {value[index] ?? ''}
              </Box>
            );
          })}
        </Stack>
        <Box
          component="input"
          value={value}
          onChange={(event) => handleChange(event.currentTarget.value)}
          onFocus={() => setFocused(true)}
          onBlur={() => {
            setFocused(false);
            onBlur();
          }}
          autoCapitalize="characters"
          autoComplete="off"
          autoCorrect="off"
          spellCheck={false}
          aria-label="Room code"
          aria-describedby="room-code-help"
          sx={{
            position: 'absolute',
            inset: 0,
            width: '100%',
            height: '100%',
            border: 'none',
            background: 'transparent',
            // The slots above draw the value; 16px+ stops iOS zooming in on focus.
            color: 'transparent',
            caretColor: 'transparent',
            fontSize: 16,
            cursor: 'pointer',
            '&:focus': { outline: 'none' },
          }}
        />
      </Box>
      <Typography id="room-code-help" role="status" sx={{ mt: 2, fontSize: 16, fontWeight: 600, lineHeight: 1.35 }}>
        {lookalike
          ? 'Codes never use O, 0, I, 1 or L. Check that letter again.'
          : "It has 4 letters and numbers, and it's on the other person's screen."}
      </Typography>
    </Box>
  );
}
