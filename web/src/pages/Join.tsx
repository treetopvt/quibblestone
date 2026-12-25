// ----------------------------------------------------------------------------
//  Join - get into someone else's game (session-engine/02, 05, 06 and 14).
//
//  Many people meet QuibbleStone on this screen, by tapping a link a relative sent.
//  So it asks for as little as possible:
//    - from an invite link the code is already known: it shows as one line, and the
//      only thing to do is type a name. "Different code" brings the slots back.
//    - from "Join a game" the four code slots come first (./join/RoomCodeField.tsx).
//    - the character already has a default, so it never blocks anyone.
//  The Join button is pinned to the bottom of the SCREEN, and errors sit right above
//  it, so neither can end up below the fold on a small phone.
//
//  If a round is running, the player waits here and is seated automatically
//  (./join/useJoinWhenReady.ts).
//
//  Fully anonymous (README section 6): a code, a name and a character, nothing else.
//  The server vets the name and re-checks everything this form does.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Box, Button, Stack, Typography } from '@mui/material';
import {
  AppBar,
  BottomActionBar,
  BottomActionBarSpacer,
  FriendlyNote,
  PresetIdentityFields,
  DEFAULT_VARIANT,
} from '../components';
import type { GuardianVariant } from '../components';
import type { JoinResult } from '../signalr/useGameHub';
import { useInviteSteps } from '../telemetry/inviteSteps';
import { AgeCheckDialog } from '../party/AgeCheckDialog';
import { RoomCodeField } from './join/RoomCodeField';
import { CODE_LENGTH, parseRoomCode } from './join/roomCode';
import { useJoinWhenReady } from './join/useJoinWhenReady';
import { WaitingToJoin } from './join/WaitingToJoin';

export interface JoinProps {
  /**
   * Attempt to join a room. Resolves with the JoinResult envelope - on ok the
   * app flips to the lobby (the hook's room is set); on failure the returned
   * error is shown inline and the player stays here (AC-03, AC-04, AC-06).
   */
  onJoin: (code: string, displayName: string, variant: string, saysAdult?: boolean) => Promise<JoinResult>;
  /** Return to Home (the app-bar back action). */
  onBack: () => void;
  /** True until the real-time connection is ready - the CTA needs the hub to act. */
  disabled?: boolean;
  /**
   * Pre-fill the display name (build/host-identity): a returning player's
   * last-used name from device-local storage (App reads it from identity.ts), so
   * they do not retype. Defaults to '' (a fresh device / no prior play).
   */
  initialNickname?: string;
  /** Pre-fill the Guardian variant (build/host-identity), defaulting to 'teal'. */
  initialVariant?: GuardianVariant;
  /**
   * Pre-fill the room code from a `/join/:code` deep link (design-system/04 /
   * session-engine/06). Normalized through the same rule as typed input, so a
   * link can only seed a code the server could have issued. Defaults to '' (the
   * plain `/join` route or a manual "Join a game" tap).
   */
  initialCode?: string;
}

interface JoinForm {
  code: string;
  displayName: string;
  selectedVariant: GuardianVariant;
}

const cardSx = { p: 5, borderRadius: '24px', bgcolor: 'card.main' } as const;

export function Join({
  onJoin,
  onBack,
  disabled = false,
  initialNickname = '',
  initialVariant = DEFAULT_VARIANT,
  initialCode = '',
}: JoinProps) {
  const invitedCode = parseRoomCode(initialCode);
  const { control, handleSubmit, watch, setValue, formState } = useForm<JoinForm>({
    defaultValues: { code: invitedCode, displayName: initialNickname, selectedVariant: initialVariant },
    mode: 'onChange',
  });
  // An invite link already carries the code, so the slots stay out of the way.
  const isInvited = invitedCode.length === CODE_LENGTH;
  const [showInvite, setShowInvite] = useState(isInvited);

  const countedJoin = useInviteSteps(isInvited ? invitedCode : null, onJoin);
  const { waiting, error, join, stopWaiting, needsAgeCheck, passAgeCheck, closeAgeCheck } =
    useJoinWhenReady(countedJoin);

  const code = watch('code');
  const hasName = watch('displayName').trim().length > 0;
  const canSubmit = !disabled && !formState.isSubmitting && code.length === CODE_LENGTH && hasName;

  const onSubmit = handleSubmit((values) =>
    join({ code: values.code, displayName: values.displayName, variant: values.selectedVariant }),
  );

  const enterDifferentCode = () => {
    setValue('code', '');
    setShowInvite(false);
  };

  return (
    <Box
      sx={{
        position: 'relative',
        height: '100dvh',
        display: 'flex',
        flexDirection: 'column',
        overflow: 'hidden',
        maxWidth: { xs: 430, sm: 560 },
        mx: 'auto',
      }}
    >
      <AppBar title="Join a game" leftAction={{ icon: 'arrow-left', label: 'Back', onClick: onBack }} />

      {waiting ? (
        <WaitingToJoin onStop={stopWaiting} />
      ) : (
        <Box component="form" onSubmit={onSubmit} noValidate sx={{ flex: 1, minHeight: 0, overflowY: 'auto' }}>
          <Stack spacing={3} sx={{ px: 5.5, pt: 2 }}>
            {showInvite ? (
              <Stack direction="row" alignItems="center" justifyContent="space-between" spacing={2} sx={{ ...cardSx, py: 3 }}>
                <Box>
                  <Typography component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontSize: 20, fontWeight: 600 }}>
                    You're invited!
                  </Typography>
                  <Typography sx={{ fontSize: 16, fontWeight: 600 }}>
                    Room{' '}
                    <Box component="strong" sx={{ color: 'primary.main', letterSpacing: '2px' }}>
                      {code}
                    </Box>
                  </Typography>
                </Box>
                <Button variant="text" onClick={enterDifferentCode} sx={{ minHeight: 44, fontSize: 15, px: 2 }}>
                  Different code
                </Button>
              </Stack>
            ) : (
              <Box sx={cardSx}>
                <Controller
                  name="code"
                  control={control}
                  render={({ field }) => (
                    <RoomCodeField value={field.value} onChange={field.onChange} onBlur={field.onBlur} />
                  )}
                />
              </Box>
            )}

            {/* The shared name + character controls HostSetup uses, with the one-tap kid
                presets above them on a family device (accounts-identity/08). */}
            <Stack spacing={2} sx={cardSx}>
              <Controller
                name="displayName"
                control={control}
                render={({ field: nameField }) => (
                  <Controller
                    name="selectedVariant"
                    control={control}
                    render={({ field: variantField }) => (
                      <PresetIdentityFields
                        nickname={nameField.value}
                        variant={variantField.value}
                        onNicknameChange={nameField.onChange}
                        onVariantChange={variantField.onChange}
                      />
                    )}
                  />
                )}
              />
            </Stack>

            <Stack direction="row" spacing={1.75} alignItems="center" justifyContent="center">
              <Box sx={{ color: 'teal.main', fontSize: 16, display: 'flex' }}>
                <FontAwesomeIcon icon="shield" />
              </Box>
              <Typography sx={{ fontSize: 15, fontWeight: 700, color: 'text.secondary' }}>
                No email, no account
              </Typography>
            </Stack>

            <BottomActionBarSpacer />
            {error && <BottomActionBarSpacer />}
          </Stack>

          <BottomActionBar>
            {error && <FriendlyNote tone="problem">{error}</FriendlyNote>}
            <Button
              type="submit"
              variant="contained"
              fullWidth
              disabled={!canSubmit}
              endIcon={<FontAwesomeIcon icon="arrow-right" />}
            >
              {code ? `Join ${code}` : 'Join'}
            </Button>
          </BottomActionBar>
        </Box>
      )}

      {/* An adults-only party room asks before it lets anyone in (child-safety/03). */}
      {needsAgeCheck && (
        <AgeCheckDialog confirmLabel="Join the party" onConfirm={passAgeCheck} onClose={closeAgeCheck} />
      )}
    </Box>
  );
}
