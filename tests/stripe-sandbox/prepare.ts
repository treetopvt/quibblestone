// ----------------------------------------------------------------------------
//  prepare.ts - creates the sandbox prices and prints the API's settings for them.
//
//  Runs before the API starts, because the API reads its price ids at startup.
//  Prints one ASP.NET Core command-line setting per line (price ids are not
//  secrets). Command-line settings rather than environment variables because a
//  product id such as pack.spooky is not a valid shell variable name.
// ----------------------------------------------------------------------------

import { ensurePrices } from './stripeApi.ts';

for (const { product, priceId } of await ensurePrices()) {
  console.log(`--Stripe:Test:PriceIds:${product}=${priceId}`);
}
