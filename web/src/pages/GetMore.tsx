// ----------------------------------------------------------------------------
//  GetMore - the shop (billing-entitlements/04). The ONE place a grown-up can buy the
//  Family Plan or a story pack. Reached from Home and Account (AC-05), never from inside
//  the join / word-entry / reveal flow a child uses. Everything free stays free (AC-03),
//  and the first card says so.
//
//  NO DARK PATTERNS (AC-04): real prices from Stripe on the buttons, the renewal and how to
//  cancel right under them, an always-available way back. No timers, no pre-checked extras.
//
//  SIGN IN FIRST: a purchase is attached to the signed-in email, so it can never be lost to
//  a typo at checkout. Signed out, the same buttons lead to Account.
//
//  THE BUYER'S DEVICE IS REMEMBERED before leaving for Stripe (../account/linkThisDevice):
//  the sign-in itself is memory-only and would not survive the trip.
//
//  CONFIG-OFF: with billing not configured the shelf still shows what is free, plus a warm
//  "not available just now" line. Never an error.
//
//  Styling: theme tokens only (web/src/theme.ts); FontAwesome icons only.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { Box, CircularProgress, Stack, Typography } from '@mui/material';
import { linkThisDevice } from '../account/linkThisDevice';
import { loadFamilyDeviceToken } from '../account/familyDeviceToken';
import { deviceTokenSettled } from '../account/deviceTokenGate';
import { usePurchaserSession } from '../account/PurchaserSession';
import { fetchProducts, startCheckout, type BillingProduct, type ProductsResult } from '../billing/billingClient';
import { yearlySavingPercent } from '../billing/planPricing';
import { FAMILY_PLAN_KEY, fetchUnlocks } from '../billing/unlocksClient';
import { AppBar } from '../components';
import { seedLibrary } from '../content/seedLibrary';
import { OfferCard } from './getmore/OfferCard';
import { PurchaseReturn } from './getmore/PurchaseReturn';

const YEARLY_ID = 'family-plan-yearly';
const MONTHLY_ID = 'family-plan';

/** Props for {@link GetMore}. */
export interface GetMoreProps {
  /** Return to Home (the shared app-bar back action - the friction-free back-out, AC-04). */
  onBack: () => void;
}

/** The shop screen. See the file header. */
export function GetMore({ onBack }: GetMoreProps) {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const purchase = searchParams.get('purchase');
  const { credential } = usePurchaserSession();

  const [shelf, setShelf] = useState<ProductsResult | null>(null);
  const [unlocks, setUnlocks] = useState<ReadonlySet<string>>(new Set());
  const [busyProductId, setBusyProductId] = useState<string | null>(null);
  const [note, setNote] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    void fetchProducts().then((result) => active && setShelf(result));
    void deviceTokenSettled()
      .then(() => fetchUnlocks(credential ?? loadFamilyDeviceToken()))
      .then((result) => active && setUnlocks(result));
    return () => {
      active = false;
    };
  }, [credential]);

  const handleBuy = async (product: BillingProduct) => {
    if (!credential) {
      navigate('/account');
      return;
    }
    setBusyProductId(product.productId);
    setNote(null);
    const result = await startCheckout(product.productId, credential);
    if (result.url) {
      // Best effort: if it fails, the return screen explains how to finish from Account.
      await linkThisDevice(credential);
      window.location.assign(result.url);
      return;
    }
    setNote(result.message ?? 'That is not available just now - free play is always on.');
    setBusyProductId(null);
  };

  const products = shelf?.enabled ? shelf.products : [];
  const yearly = products.find((product) => product.productId === YEARLY_ID);
  const monthly = products.find((product) => product.productId === MONTHLY_ID);
  const saving = yearlySavingPercent(yearly?.price ?? null, monthly?.price ?? null);
  const hasPlan = unlocks.has(FAMILY_PLAN_KEY);
  // A pack with no price yet cannot be bought alone, so only a family that has it sees it.
  const packs = products
    .filter((product) => product.mode === 'payment')
    .map((product) => ({ product, owned: hasPlan || unlocks.has(product.productId) }))
    .filter(({ product, owned }) => product.purchasable || owned);
  const shared = { signedIn: credential !== null, busyProductId, onBuy: (product: BillingProduct) => void handleBuy(product) };

  return (
    <Box sx={{ position: 'relative', minHeight: '100dvh', maxWidth: { xs: 430, sm: 560 }, mx: 'auto' }}>
      <AppBar title="Get more" leftAction={{ icon: 'arrow-left', label: 'Back to home', onClick: onBack }} />

      <Stack spacing={4} sx={{ px: 5.5, pt: 3, pb: 6 }}>
        {(purchase === 'success' || purchase === 'cancel') && (
          <PurchaseReturn outcome={purchase} item={searchParams.get('item')} />
        )}

        <Typography sx={{ fontWeight: 600, fontSize: 14.5, color: 'text.secondary', textAlign: 'center' }}>
          A page for the grown-ups. One person pays and everyone in the room plays.
        </Typography>

        {shelf === null && (
          <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}>
            <CircularProgress />
          </Box>
        )}

        {(yearly || monthly) && (
          <OfferCard
            icon="crown"
            title="Family Plan"
            includes={[
              'Every story pack, plus new ones as they arrive',
              'Rooms for up to 10 players',
              'Works on every device in the family',
            ]}
            options={[
              ...(yearly ? [{ product: yearly, badge: saving ? `Save ${saving}% on monthly` : undefined }] : []),
              ...(monthly ? [{ product: monthly }] : []),
            ]}
            owned={hasPlan}
            {...shared}
          />
        )}

        {packs.map(({ product, owned }) => (
          <OfferCard
            key={product.productId}
            icon="gift"
            title={product.displayName}
            includes={[product.description]}
            options={[{ product }]}
            owned={owned}
            {...shared}
          />
        ))}

        <OfferCard
          icon="shield-heart"
          title="Always free"
          includes={[
            `${seedLibrary.length} stories and every way to play`,
            'Rooms for up to 6 players, together or in different houses',
            'No ads',
          ]}
        />

        {shelf !== null && !shelf.enabled && (
          <Typography sx={{ fontWeight: 700, fontSize: 14, color: 'text.secondary', textAlign: 'center' }}>
            Purchases are not available just now. Everything in QuibbleStone is free to play.
          </Typography>
        )}

        {note && (
          <Typography role="status" sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
            {note}
          </Typography>
        )}
      </Stack>
    </Box>
  );
}
