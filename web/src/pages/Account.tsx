// ----------------------------------------------------------------------------
//  Account - the family-account sign-up / sign-in surface (accounts-identity/03,
//  issue #69; reframed by accounts-identity/07, issue #211). A family account is
//  free, email-only, and open to ANYONE - not just a returning purchaser. One
//  email-entry flow both creates a brand-new free account and signs into an
//  existing one (purchaser or free): the entry request/verify always carries
//  `intent: 'signup'`, and the server's idempotent create-or-get decides,
//  transparently, whether that email is new or already known. A free account
//  holds zero entitlement grants by itself (AC-05 of story 07) - signing up is
//  what lets keepsakes and any later purchase follow a family across devices,
//  it does not unlock anything on its own.
//
//  WHERE IT LIVES (AC-04, NON-NEGOTIABLE): this screen is reachable ONLY from the
//  Home "Account" entry link - an adult area. It is NEVER placed in the
//  join-code, lobby, word-entry (GroupRound), or reveal flow a child uses. It
//  reuses the SHARED <AppBar> (a left "back to home" action) - it does not fork
//  a second app-bar. App wires it at the '/account' route (an ordinary user-driven
//  entry screen, alongside '/favorites' and '/gallery' - not a live-game route).
//
//  FREE PLAY IS UNTOUCHED (AC-07): nothing here is required to play. A player who
//  never opens this screen (or opens it and leaves) plays the full free tier -
//  single-player or joining a group by code - with no prompt and no effect. This
//  surface talks ONLY to the account sign-in client (../account/signInClient),
//  never to the SignalR hub or any room/player state.
//
//  NO PAID-FEATURES WALL (AC-04): with zero purchases anywhere, a signed-in
//  family account simply shows a friendly "nothing unlocked yet, here's how to
//  get more" empty state (a guide, not an error, not a purchase requirement).
//  The screen never presents as purchase-only or purchase-required.
//
//  NO PII (AC-06): the form collects ONLY an email - no name, birthdate,
//  address, or any other field is ever requested or stored.
//
//  NO ENUMERATION (AC-02 of story 07): the request step shows the SAME neutral
//  "check your inbox" confirmation whether or not an account already exists
//  (the server does not branch on existence). Only after following a real link
//  does sign-in complete (creating the free account first, if it did not
//  already exist).
//
//  DEV WALKABILITY: in the Development environment the API echoes the magic-link
//  token in the request response; when present, this screen offers a "Continue"
//  affordance so the whole flow is walkable locally with no email provider. In a
//  deployed environment there is no token in the response, so that affordance
//  never appears and the user follows the emailed link. A followed link also
//  carries `&intent=signup` in its URL - this screen reads it from the query
//  string and passes it through to verify, so a sign-up link still creates the
//  account after the email round-trip.
//
//  LINKED DEVICES (accounts-identity/09, AC-01/AC-04/AC-07): the signed-in
//  state also gains "Link a device" (mints a short-lived code via
//  ../account/linkedDevicesClient.ts for the parent to read onto a kid's
//  device at /link-device, ../pages/RedeemDevice.tsx) and the linked-devices
//  list (label + relative last-seen, a one-tap Revoke, and the AC-07 "Allow
//  teen-plus content" adult-unlock toggle - default off, an explicit adult
//  opt-in). Same auth boundary as everything else here: this section only
//  renders once signed in, and free play never depends on it.
//
//  Styling: theme tokens ONLY (web/src/theme.ts) - no hex/raw-px in this file.
//  Stone-tablet / Guardian visual language, big tap targets, kid-readable (the
//  surface is adult-facing, but the app is ONE visual language). FontAwesome
//  icons only (registered in web/src/fontawesome.ts).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Controller, useForm } from 'react-hook-form';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Button, CircularProgress, Stack, Switch, TextField, Typography } from '@mui/material';
import { AppBar } from '../components';
import {
  requestSignInLink,
  verifySignIn,
  type SignInOutcome,
} from '../account/signInClient';
import { fetchEntitlements, type OwnedEntitlement } from '../account/entitlementsClient';
import { usePurchaserSession } from '../account/PurchaserSession';
import { DeleteAccountSection } from '../account/DeleteAccountSection';
import { PlanActions } from '../account/PlanActions';
import { SeatPresetsManager } from '../account/SeatPresetsManager';
import {
  fetchLinkedDevices,
  mintDeviceLinkCode,
  revokeLinkedDevice,
  setDeviceAdultConfirmed,
  type LinkedDeviceSummary,
} from '../account/linkedDevicesClient';
import { formatRelativeLastSeen } from '../account/relativeLastSeen';
import { LegalLinks } from '../legal/LegalLinks';
import { CloudGallery } from './CloudGallery';

export interface AccountProps {
  /** Return to Home (the shared app-bar back action). */
  onBack: () => void;
}

/** The screen's phase: the email form, the "check your email" confirmation, or a finished outcome. */
type Phase = 'form' | 'sent' | 'deleted' | SignInOutcome;

interface AccountForm {
  email: string;
}

/** A basic, forgiving email shape check (client-side friendliness only - the server is authoritative). */
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Props for {@link OutcomePanel}. */
interface OutcomePanelProps {
  icon: 'envelope' | 'circle-check' | 'shield-heart';
  tint: string;
  title: string;
  body: string;
  children?: React.ReactNode;
}

/** A soft, tablet-style info panel used for the confirmation / outcome states. */
function OutcomePanel({ icon, tint, title, body, children }: OutcomePanelProps) {
  const theme = useTheme();
  return (
    <Stack
      spacing={2.5}
      alignItems="center"
      sx={{
        p: 5,
        borderRadius: '24px',
        bgcolor: 'card.main',
        textAlign: 'center',
        boxShadow: `0 10px 24px -16px ${alpha(theme.palette.stoneEdge.main, 0.6)}`,
      }}
    >
      <Box
        aria-hidden
        sx={{
          width: 64,
          height: 64,
          borderRadius: '50%',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          bgcolor: alpha(tint, 0.14),
          color: tint,
          fontSize: 26,
        }}
      >
        <FontAwesomeIcon icon={icon} />
      </Box>
      <Typography sx={{ fontWeight: 800, fontSize: 18, color: 'text.primary' }}>{title}</Typography>
      <Typography sx={{ fontWeight: 600, fontSize: 14.5, color: 'text.secondary', maxWidth: 300 }}>
        {body}
      </Typography>
      {children}
    </Stack>
  );
}

/**
 * The restore/manage list (billing-entitlements/05): fetches the signed-in purchaser's
 * active entitlements with their credential and renders a plain-language list, a
 * friendly empty state (AC-03), or a "sign in again" note (AC-06 / expired). The
 * actions (manage, cancel, use here) are ../account/PlanActions. Shows what the purchaser OWNS, never a play history (AC-05).
 */
function PurchaseList({ credential }: { credential: string }) {
  const [loading, setLoading] = useState(true);
  const [status, setStatus] = useState<'ok' | 'signed-out' | 'error'>('ok');
  const [entitlements, setEntitlements] = useState<OwnedEntitlement[]>([]);

  useEffect(() => {
    let active = true;
    void fetchEntitlements(credential).then((result) => {
      if (!active) return;
      setStatus(result.status);
      setEntitlements(result.entitlements);
      setLoading(false);
    });
    return () => {
      active = false;
    };
  }, [credential]);

  if (loading) {
    return <CircularProgress size={22} sx={{ mt: 1 }} />;
  }

  if (status !== 'ok') {
    // Signed-out (expired credential) or a transport hiccup - a calm note, no data.
    return (
      <Typography sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
        {status === 'signed-out'
          ? 'Your sign-in expired - request a fresh link to see what is unlocked.'
          : 'We could not load your unlocks just now - please try again in a moment.'}
      </Typography>
    );
  }

  if (entitlements.length === 0) {
    // AC-03: friendly empty state - a tip-only or never-purchased account is not an error.
    return (
      <Stack spacing={2} sx={{ width: '100%' }}>
        <Typography sx={{ fontSize: 13.5, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
          Nothing unlocked yet - and free play is always on. Visit the shop to unlock extras, and
          anything you buy will show up here, on every device you sign in on.
        </Typography>
        <PlanActions credential={credential} entitlements={entitlements} />
      </Stack>
    );
  }

  return (
    <Stack spacing={1.5} sx={{ width: '100%' }}>
      <Typography sx={{ fontSize: 13, fontWeight: 800, color: 'text.secondary', textAlign: 'center' }}>
        What you have unlocked
      </Typography>
      {entitlements.map((entitlement) => (
        <Stack
          key={entitlement.key}
          direction="row"
          spacing={1.5}
          alignItems="center"
          sx={{ px: 2.5, py: 1.5, borderRadius: '14px', bgcolor: 'background.default' }}
        >
          <Box sx={{ color: 'teal.main', fontSize: 16, display: 'flex' }}>
            <FontAwesomeIcon icon="circle-check" />
          </Box>
          <Typography sx={{ flex: 1, fontSize: 14, fontWeight: 800, color: 'text.primary' }}>
            {entitlement.label}
          </Typography>
          <Typography sx={{ fontSize: 12, fontWeight: 700, color: 'text.secondary' }}>
            {entitlement.source === 'Subscription' ? 'Active' : 'Unlocked'}
          </Typography>
        </Stack>
      ))}
      <PlanActions credential={credential} entitlements={entitlements} />
    </Stack>
  );
}

/**
 * One row in the linked-devices list (accounts-identity/09, AC-04/AC-07): a
 * short non-identifying label + a relative last-seen time, a one-tap Revoke,
 * and the "Allow teen-plus content" adult-unlock toggle (AC-07, default off).
 * NOTHING device-identifying is shown or requested (no IP, no user agent) - the
 * server never sends it. A revoked device reads as revoked: dimmed, the
 * toggle disabled, and the Revoke action replaced by a plain label.
 */
function LinkedDeviceRow({
  device,
  onRevoke,
  onSetAdultConfirmed,
  busy,
}: {
  device: LinkedDeviceSummary;
  onRevoke: () => void;
  onSetAdultConfirmed: (confirmed: boolean) => void;
  busy: boolean;
}) {
  const theme = useTheme();
  return (
    <Stack
      spacing={1.5}
      sx={{
        px: 2.5,
        py: 2,
        borderRadius: '14px',
        bgcolor: 'background.default',
        opacity: device.revoked ? 0.55 : 1,
      }}
    >
      <Stack direction="row" spacing={1.5} alignItems="center">
        <Box sx={{ color: device.revoked ? 'text.secondary' : 'teal.main', fontSize: 16, display: 'flex' }}>
          <FontAwesomeIcon icon={device.revoked ? 'circle-xmark' : 'circle-check'} />
        </Box>
        <Stack sx={{ flex: 1, minWidth: 0 }}>
          <Typography sx={{ fontSize: 14, fontWeight: 800, color: 'text.primary', textTransform: 'capitalize' }}>
            {device.label}
          </Typography>
          <Typography sx={{ fontSize: 12, fontWeight: 700, color: 'text.secondary' }}>
            {device.revoked ? 'Revoked' : formatRelativeLastSeen(device.lastUsedUtc)}
          </Typography>
        </Stack>
        {!device.revoked && (
          <Button
            variant="text"
            size="small"
            onClick={onRevoke}
            disabled={busy}
            sx={{ fontWeight: 800, fontSize: 12.5, color: 'coral.main', minWidth: 0 }}
          >
            Revoke
          </Button>
        )}
      </Stack>

      {/* AC-07: the adult-unlock signal - default off, an explicit adult opt-in. */}
      <Stack direction="row" spacing={1.5} alignItems="center">
        <Switch
          size="small"
          checked={device.isAdultConfirmedDevice}
          disabled={device.revoked || busy}
          onChange={(event) => onSetAdultConfirmed(event.target.checked)}
          inputProps={{ 'aria-label': `Allow teen-plus content on ${device.label}` }}
          sx={{
            '& .MuiSwitch-switchBase.Mui-checked': {
              color: theme.palette.common.white,
              '& + .MuiSwitch-track': { backgroundColor: theme.palette.teal.main, opacity: 1 },
            },
            '& .MuiSwitch-track': { backgroundColor: theme.palette.stoneSlot.alt, opacity: 1 },
          }}
        />
        <Typography sx={{ fontSize: 12.5, fontWeight: 700, color: 'text.secondary' }}>
          Allow teen-plus content on this device
        </Typography>
      </Stack>
    </Stack>
  );
}

/**
 * The "Linked devices" section (accounts-identity/09, AC-01/AC-04/AC-07):
 * "Link a device" mints a short-lived code the parent reads onto the kid's
 * device (../pages/RedeemDevice.tsx redeems it), and the list below shows
 * every device linked so far with revoke + the adult-unlock toggle. Renders
 * only meaningful when signed in (this component is mounted ONLY inside the
 * 'signed-in' phase below, where `credential` is in scope - the SAME posture
 * PurchaseList and the cloud gallery already use).
 */
function LinkedDevicesSection({ credential }: { credential: string }) {
  const theme = useTheme();
  const [devices, setDevices] = useState<LinkedDeviceSummary[]>([]);
  const [status, setStatus] = useState<'loading' | 'ok' | 'signed-out' | 'error'>('loading');
  const [minting, setMinting] = useState(false);
  const [linkCode, setLinkCode] = useState<string | null>(null);
  const [linkCodeExpiresUtc, setLinkCodeExpiresUtc] = useState<string | null>(null);
  const [mintError, setMintError] = useState<string | null>(null);
  const [busyDeviceId, setBusyDeviceId] = useState<string | null>(null);

  const loadDevices = async () => {
    const result = await fetchLinkedDevices(credential);
    setStatus(result.status);
    setDevices(result.devices);
  };

  useEffect(() => {
    let active = true;
    void fetchLinkedDevices(credential).then((result) => {
      if (!active) return;
      setStatus(result.status);
      setDevices(result.devices);
    });
    return () => {
      active = false;
    };
  }, [credential]);

  const handleMintCode = async () => {
    setMinting(true);
    setMintError(null);
    const result = await mintDeviceLinkCode(credential);
    setMinting(false);
    if (result.status === 'ok' && result.code) {
      setLinkCode(result.code);
      setLinkCodeExpiresUtc(result.expiresUtc);
    } else {
      setMintError(
        result.status === 'signed-out'
          ? 'Your sign-in expired - request a fresh link and try again.'
          : 'We could not make a link code just now - please try again in a moment.',
      );
    }
  };

  const handleRevoke = async (deviceTokenId: string) => {
    setBusyDeviceId(deviceTokenId);
    await revokeLinkedDevice(credential, deviceTokenId);
    await loadDevices();
    setBusyDeviceId(null);
  };

  const handleSetAdultConfirmed = async (deviceTokenId: string, confirmed: boolean) => {
    setBusyDeviceId(deviceTokenId);
    await setDeviceAdultConfirmed(credential, deviceTokenId, confirmed);
    await loadDevices();
    setBusyDeviceId(null);
  };

  return (
    <Stack spacing={2.5} sx={{ width: '100%' }}>
      <Typography sx={{ fontSize: 13, fontWeight: 800, color: 'text.secondary', textAlign: 'center' }}>
        Linked devices
      </Typography>

      {linkCode ? (
        <Stack
          spacing={1.5}
          alignItems="center"
          sx={{
            p: 3,
            borderRadius: '18px',
            bgcolor: alpha(theme.palette.teal.main, 0.1),
            border: `2px solid ${theme.palette.teal.main}`,
          }}
        >
          <Typography sx={{ fontSize: 12.5, fontWeight: 800, color: 'text.secondary' }}>
            Read this code onto the kid's device at /link-device
          </Typography>
          <Typography
            sx={{
              fontFamily: '"Fredoka", sans-serif',
              fontWeight: 700,
              fontSize: 30,
              letterSpacing: '0.12em',
              color: 'text.primary',
            }}
          >
            {linkCode}
          </Typography>
          {linkCodeExpiresUtc && (
            <Typography sx={{ fontSize: 12, fontWeight: 700, color: 'text.secondary' }}>
              Expires {new Date(linkCodeExpiresUtc).toLocaleTimeString()}
            </Typography>
          )}
          <Button variant="text" size="small" onClick={() => setLinkCode(null)} sx={{ fontWeight: 800 }}>
            Done
          </Button>
        </Stack>
      ) : (
        <Button
          variant="outlined"
          fullWidth
          onClick={() => void handleMintCode()}
          disabled={minting}
          startIcon={<FontAwesomeIcon icon="link" style={{ width: 18, height: 18 }} />}
        >
          {minting ? 'Making a code...' : 'Link a device'}
        </Button>
      )}
      {mintError && (
        <Typography sx={{ fontSize: 12.5, fontWeight: 700, color: 'error.main', textAlign: 'center' }}>
          {mintError}
        </Typography>
      )}

      {status === 'loading' && <CircularProgress size={20} sx={{ alignSelf: 'center' }} />}

      {status === 'signed-out' && (
        <Typography sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
          Your sign-in expired - request a fresh link to manage linked devices.
        </Typography>
      )}

      {status === 'error' && (
        <Typography sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
          We could not load your linked devices just now - please try again in a moment.
        </Typography>
      )}

      {status === 'ok' && devices.length === 0 && (
        <Typography sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
          No devices linked yet - tap "Link a device" and read the code onto a kid's device to
          carry the family's unlocks there.
        </Typography>
      )}

      {status === 'ok' && devices.length > 0 && (
        <Stack spacing={1.5}>
          {devices.map((device) => (
            <LinkedDeviceRow
              key={device.deviceTokenId}
              device={device}
              busy={busyDeviceId === device.deviceTokenId}
              onRevoke={() => void handleRevoke(device.deviceTokenId)}
              onSetAdultConfirmed={(confirmed) => void handleSetAdultConfirmed(device.deviceTokenId, confirmed)}
            />
          ))}
        </Stack>
      )}
    </Stack>
  );
}

export function Account({ onBack }: AccountProps) {
  const theme = useTheme();
  const { control, handleSubmit, watch, formState } = useForm<AccountForm>({
    defaultValues: { email: '' },
    mode: 'onChange',
  });

  // The signed-in purchaser credential + email now live in the app-wide, in-memory
  // PurchaserSession (../account/PurchaserSession), so sign-in survives navigation
  // between screens within a session - a return to Account no longer forces a fresh
  // sign-in. Still in-memory only (never persisted), and consumed only by this
  // purchaser surface (auth boundary).
  const session = usePurchaserSession();
  // The magic-link token carried by a followed email link (`/account?token=...`).
  // When present we auto-complete sign-in on mount (below) - this is the DEPLOYED
  // path (the dev-token echo only exists locally). Read from the router's query.
  const [searchParams, setSearchParams] = useSearchParams();
  const urlToken = searchParams.get('token');
  // The intent carried alongside the token (`&intent=signup` on a family-account
  // link) - passed through to verify so a followed sign-up link still creates
  // the free account after the email round-trip (accounts-identity/07).
  const urlIntent = searchParams.get('intent');
  // Guards the one-time URL-token verify against StrictMode's dev double-invoke
  // (and the re-render after we strip the token from the URL).
  const verifiedFromUrl = useRef(false);
  // If already signed in this session, land straight on the signed-in state rather
  // than the email form (the fix for re-entering the email on every visit).
  const [phase, setPhase] = useState<Phase>(session.isSignedIn ? 'signed-in' : 'form');
  // The friendly message from the latest step (neutral confirmation or an outcome).
  const [message, setMessage] = useState<string>('');
  // DEV ONLY: the echoed magic-link token, enabling the local "Continue" affordance.
  const [devToken, setDevToken] = useState<string | null>(null);
  // True while a verify is in flight - initialized true when we arrive with a URL
  // token so the first paint shows "signing you in", not a flash of the email form.
  const [verifying, setVerifying] = useState<boolean>(Boolean(urlToken) && !session.isSignedIn);
  // keepsake-gallery/05: whether the signed-in purchaser has opened their cloud
  // gallery. Deliberately behind a tap (not shown by default) so opening it is a
  // purchaser-consented action, and so it is impossible for an anonymous player
  // to ever reach it (it only renders in the 'signed-in' phase, where a
  // credential exists - AC-02). The credential lives in this component's memory,
  // so the cloud gallery MUST render here, not on a separate route.
  const [cloudGalleryOpen, setCloudGalleryOpen] = useState(false);

  const email = watch('email');
  const canSubmit = !formState.isSubmitting && EMAIL_PATTERN.test(email.trim());

  const onSubmit = handleSubmit(async (values) => {
    // The one unified flow (AC-04 of story 07): always request with the
    // family-account (signup) intent, so the SAME email entry both creates a
    // brand-new free account and signs into an existing one - the server's
    // create-or-get decides transparently, and the request response stays
    // neutral either way (no existence tell). Every REQUEST initiated from this
    // UI uses the 'signup' intent; the server's 'signin'-copy request path is
    // retained purely for API / back-compat callers (accounts-identity/03). The
    // verify path can still receive a legacy link that lacks intent=signup (e.g.
    // an older sign-in link), which the server handles with its default sign-in
    // behavior - so the 'no-account' outcome remains reachable via such a link.
    const result = await requestSignInLink(values.email.trim(), 'signup');
    setMessage(result.message);
    setDevToken(result.devToken ?? null);
    // Always advance to the neutral "check your email" state on an accepted
    // request (AC-05: no existence tell). A transport failure keeps us on the
    // form with the friendly message shown inline.
    setPhase(result.ok ? 'sent' : 'form');
  });

  // Complete sign-in from a magic-link token (the ONE verify path, shared by the
  // followed-email-link flow below and the Development dev-token button). The
  // 'signup' intent is what lets a brand-new email's token create the free
  // family account on verify (accounts-identity/07).
  const verifyToken = async (token: string, intent?: 'signin' | 'signup') => {
    setVerifying(true);
    try {
      const result = await verifySignIn(token, intent);
      if (result.outcome === 'signed-in' && result.credential) {
        // Record the sign-in in the app-wide session so it survives navigation.
        session.signIn(result.credential, result.email ?? '');
        setMessage(result.message);
        setPhase('signed-in');
      } else if (result.outcome === 'signed-in') {
        // A 'signed-in' outcome with no credential is a malformed response - do NOT
        // enter the signed-in state without a session credential (Copilot review),
        // which would show "You're signed in" with no gallery and no way to act.
        setMessage('We could not complete sign-in just now - please request a fresh link and try again.');
        setPhase('error');
      } else {
        setMessage(result.message);
        setPhase(result.outcome);
      }
    } finally {
      setVerifying(false);
    }
  };

  // DEPLOYED path: a purchaser who followed the emailed link lands here with a
  // `?token=` in the URL. Verify it once on mount to complete sign-in, then strip
  // the one-time token from the address bar (so it is not left visible or re-run on
  // refresh). The dev-token echo below is the local-only equivalent.
  useEffect(() => {
    // Skip when already signed in this session, so landing with a stale token cannot
    // flip a signed-in purchaser to a "link invalid" state.
    if (verifiedFromUrl.current || !urlToken || session.isSignedIn) return;
    verifiedFromUrl.current = true;
    const intent = urlIntent === 'signin' || urlIntent === 'signup' ? urlIntent : undefined;
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        next.delete('token');
        next.delete('intent');
        return next;
      },
      { replace: true },
    );
    void verifyToken(urlToken, intent);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [urlToken]);

  // Forget the signed-in account on this device, after a sign-out or a deletion.
  const leaveAccount = (next: 'form' | 'deleted') => {
    session.signOut();
    setCloudGalleryOpen(false);
    setDevToken(null);
    setMessage('');
    setPhase(next);
  };

  // DEV walkability only: follow the echoed token to complete sign-in locally,
  // using the SAME intent the request used ('signup' - the one unified flow).
  const handleContinueWithDevToken = async () => {
    if (!devToken || verifying) return;
    await verifyToken(devToken, 'signup');
  };

  return (
    <Box sx={{ position: 'relative', minHeight: '100dvh', maxWidth: 430, mx: 'auto' }}>
      <AppBar title="Account" leftAction={{ icon: 'arrow-left', label: 'Back to home', onClick: onBack }} />

      <Stack spacing={4} sx={{ px: 5.5, pt: 3, pb: 6 }}>
        {phase === 'form' && verifying && (
          <Stack spacing={2} alignItems="center" sx={{ py: 6 }}>
            <CircularProgress />
            <Typography sx={{ fontWeight: 700, fontSize: 14, color: 'text.secondary' }}>
              Signing you in...
            </Typography>
          </Stack>
        )}

        {phase === 'form' && !verifying && (
          <>
            <Stack spacing={1.5} sx={{ textAlign: 'center' }}>
              <Typography sx={{ fontWeight: 800, fontSize: 18, color: 'text.primary' }}>
                Your family account
              </Typography>
              <Typography sx={{ fontWeight: 600, fontSize: 14.5, color: 'text.secondary' }}>
                Free and email-only - saves your keepsakes and carries any purchase across
                devices. Enter your email and we will send a one-tap link to create your
                account or sign back in.
              </Typography>
            </Stack>

            <Box component="form" onSubmit={onSubmit} noValidate>
              <Stack spacing={3}>
                <Controller
                  name="email"
                  control={control}
                  rules={{ pattern: EMAIL_PATTERN }}
                  render={({ field }) => (
                    <TextField
                      {...field}
                      type="email"
                      fullWidth
                      label="Email"
                      placeholder="you@example.com"
                      autoComplete="email"
                      inputMode="email"
                    />
                  )}
                />
                <Button
                  type="submit"
                  variant="contained"
                  fullWidth
                  disabled={!canSubmit}
                  startIcon={<FontAwesomeIcon icon="envelope" style={{ width: 18, height: 18 }} />}
                >
                  {formState.isSubmitting ? 'Sending...' : 'Email me a link'}
                </Button>
                {message && (
                  <Typography
                    role="status"
                    sx={{ fontSize: 13, fontWeight: 700, color: 'error.main', textAlign: 'center' }}
                  >
                    {message}
                  </Typography>
                )}
              </Stack>
            </Box>

            {/* Free-play reassurance (AC-07): a family account is optional, never required. */}
            <Stack direction="row" spacing={1.5} alignItems="center" justifyContent="center">
              <Box sx={{ color: 'teal.main', fontSize: 15, display: 'flex' }}>
                <FontAwesomeIcon icon="shield-heart" />
              </Box>
              <Typography sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary' }}>
                Playing is always free - no account needed
              </Typography>
            </Stack>
            <LegalLinks />
          </>
        )}

        {phase === 'sent' && (
          <OutcomePanel
            icon="envelope"
            tint={theme.palette.primary.main}
            title="Check your email"
            body={message}
          >
            {/* DEV ONLY: walk the flow locally without an email provider. */}
            {devToken && (
              <Button
                variant="outlined"
                fullWidth
                onClick={() => void handleContinueWithDevToken()}
                disabled={verifying}
                startIcon={<FontAwesomeIcon icon="arrow-right" style={{ width: 16, height: 16 }} />}
              >
                {verifying ? 'Signing in...' : 'Continue (dev link)'}
              </Button>
            )}
          </OutcomePanel>
        )}

        {phase === 'signed-in' && (
          <OutcomePanel
            icon="circle-check"
            tint={theme.palette.teal.main}
            title="You're signed in"
            // On a fresh verify `message` carries the server's note; on a return to
            // this screen (already signed in, no new verify) fall back to a default.
            body={message || 'You are signed in - your saved tales can follow you across your devices.'}
          >
            {session.email && (
              <Typography sx={{ fontSize: 13.5, fontWeight: 800, color: 'text.primary' }}>
                {session.email}
              </Typography>
            )}
            {session.credential && <PurchaseList credential={session.credential} />}
            {/* accounts-identity/08: the kid-seat-presets manager lives HERE, in the
                signed-in phase, where the family `credential` is in scope - so it is
                managed ONLY from the adult Account page (never a kid's device) and an
                anonymous player can never reach it. */}
            {session.credential && <SeatPresetsManager credential={session.credential} />}
            {/* accounts-identity/09 (AC-01/AC-04/AC-07): "Linked devices" lives HERE,
                in the signed-in state, where `credential` is in scope - the SAME
                posture PurchaseList and the cloud gallery already use. */}
            {session.credential && <LinkedDevicesSection credential={session.credential} />}
            {/* keepsake-gallery/05: the cloud-gallery affordance lives HERE, in
                the signed-in state, where the purchaser `credential` is in scope
                (AC-02: anonymous players can never reach it). Behind a tap so
                opening it is an explicit purchaser action. */}
            {session.credential &&
              (cloudGalleryOpen ? (
                <CloudGallery credential={session.credential} />
              ) : (
                <Button
                  variant="outlined"
                  fullWidth
                  onClick={() => setCloudGalleryOpen(true)}
                  startIcon={<FontAwesomeIcon icon="images" style={{ width: 18, height: 18 }} />}
                >
                  Open my cloud gallery
                </Button>
              ))}
            <Button variant="text" onClick={() => leaveAccount('form')} sx={{ fontWeight: 800, fontSize: 13 }}>
              Sign out
            </Button>
            {/* accounts-identity/11: permanent account deletion, last on the page. */}
            {session.credential && session.email && (
              <DeleteAccountSection
                credential={session.credential}
                email={session.email}
                onDeleted={() => leaveAccount('deleted')}
              />
            )}
          </OutcomePanel>
        )}

        {phase === 'deleted' && (
          <OutcomePanel
            icon="circle-check"
            tint={theme.palette.teal.main}
            title="Your account is deleted"
            body="Everything we kept under it is gone. You can still play any time, no account needed."
          />
        )}

        {(phase === 'no-account' || phase === 'link-invalid' || phase === 'error') && (
          <OutcomePanel
            icon="shield-heart"
            tint={theme.palette.gold.main}
            title={phase === 'no-account' ? 'We could not find that account' : 'That link did not work'}
            body={message}
          >
            <Button
              variant="outlined"
              fullWidth
              onClick={() => {
                setPhase('form');
                setMessage('');
                setDevToken(null);
              }}
              startIcon={<FontAwesomeIcon icon="arrow-left" style={{ width: 16, height: 16 }} />}
            >
              Try another email
            </Button>
          </OutcomePanel>
        )}
      </Stack>
    </Box>
  );
}
