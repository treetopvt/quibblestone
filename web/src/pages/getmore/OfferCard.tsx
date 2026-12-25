// ----------------------------------------------------------------------------
//  OfferCard.tsx - one thing on the shop shelf: a title, what it includes, and either ways
//  to buy it or "you have this". The Family Plan passes two ways to buy (yearly, monthly);
//  a pack passes one; "always free" passes none.
//
//  Terms sit directly under each button, so the amount and the renewal are read BEFORE the
//  tap, never only on Stripe's page.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon, type FontAwesomeIconProps } from '@fortawesome/react-fontawesome';
import { alpha } from '@mui/material/styles';
import { Box, Button, Stack, Typography } from '@mui/material';
import type { BillingProduct } from '../../billing/billingClient';
import { priceLabel, renewalTerms } from '../../billing/planPricing';

/** One way to buy the offer. */
export interface BuyOption {
  product: BillingProduct;
  /** A short nudge under the first option, e.g. "Save 49%". */
  badge?: string;
}

/** Props for {@link OfferCard}. */
export interface OfferCardProps {
  icon: FontAwesomeIconProps['icon'];
  title: string;
  /** What it includes, one short line each. */
  includes: readonly string[];
  /** Ways to buy, best first. Empty for the free card. */
  options?: readonly BuyOption[];
  /** True when this family already has it: the buttons give way to a note. */
  owned?: boolean;
  /** False until an adult signs in; the buttons then lead to the sign-in. */
  signedIn?: boolean;
  /** The product currently being opened at Stripe, or null. */
  busyProductId?: string | null;
  onBuy?: (product: BillingProduct) => void;
}

/** A shop card. See the file header. */
export function OfferCard({ icon, title, includes, options = [], owned, signedIn, busyProductId, onBuy }: OfferCardProps) {
  return (
    <Stack
      component="section"
      aria-label={title}
      spacing={2.5}
      sx={{
        p: 4,
        borderRadius: '24px',
        bgcolor: 'card.main',
        boxShadow: (theme) => `0 10px 24px -16px ${alpha(theme.palette.stoneEdge.main, 0.6)}`,
      }}
    >
      <Stack direction="row" spacing={1.5} alignItems="center">
        <Box
          aria-hidden
          sx={{
            width: 44,
            height: 44,
            borderRadius: '50%',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            bgcolor: (theme) => alpha(theme.palette.gold.main, 0.16),
            color: 'gold.main',
            fontSize: 20,
          }}
        >
          <FontAwesomeIcon icon={icon} />
        </Box>
        <Typography component="h2" sx={{ fontWeight: 800, fontSize: 17, color: 'text.primary' }}>
          {title}
        </Typography>
      </Stack>

      <Stack component="ul" spacing={1} sx={{ m: 0, p: 0, listStyle: 'none' }}>
        {includes.map((line) => (
          <Stack key={line} component="li" direction="row" spacing={1.25}>
            <Box aria-hidden sx={{ color: 'teal.main', fontSize: 14, pt: 0.4 }}>
              <FontAwesomeIcon icon="check" />
            </Box>
            <Typography sx={{ fontWeight: 600, fontSize: 14, color: 'text.secondary' }}>{line}</Typography>
          </Stack>
        ))}
      </Stack>

      {owned && (
        <Typography sx={{ fontWeight: 800, fontSize: 14, color: 'teal.dark' }}>
          You have this. Manage it from your Account page.
        </Typography>
      )}

      {!owned &&
        options.map(({ product, badge }, index) => (
          <Stack key={product.productId} spacing={1}>
            <Button
              variant={index === 0 ? 'contained' : 'outlined'}
              fullWidth
              disabled={!product.purchasable || busyProductId != null}
              onClick={() => onBuy?.(product)}
            >
              {busyProductId === product.productId
                ? 'Opening checkout...'
                : product.purchasable
                  ? `${signedIn ? 'Get it' : 'Sign in to get it'}: ${priceLabel(product.price)}`
                  : 'Coming soon'}
            </Button>
            {product.purchasable && (
              <Typography sx={{ fontWeight: 600, fontSize: 12.5, color: 'text.secondary', textAlign: 'center' }}>
                {badge ? `${badge}. ` : ''}
                {renewalTerms(product.price, product.mode)}
              </Typography>
            )}
          </Stack>
        ))}
    </Stack>
  );
}
