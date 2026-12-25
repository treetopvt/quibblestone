// ----------------------------------------------------------------------------
//  readQrCode - reads the QR code on screen the way a phone camera does: from the
//  picture, not from the page's markup (session-engine/15).
//
//  It photographs the element, then runs the jsQR reader over the pixels. Decoding happens
//  in a blank page because a browser can already turn a PNG into pixels. Inverted codes are
//  refused, since many phone cameras cannot read them.
// ----------------------------------------------------------------------------

import { resolve } from 'node:path';
import type { Locator } from '@playwright/test';

const JSQR = resolve(__dirname, '../../web/node_modules/jsqr/dist/jsQR.js');

type JsQr = (
  pixels: Uint8ClampedArray,
  width: number,
  height: number,
  options: { inversionAttempts: 'dontInvert' },
) => { data: string } | null;

/** Returns the text in the QR code, or null when it cannot be read. */
export async function readQrCode(target: Locator): Promise<string | null> {
  const photo = (await target.screenshot()).toString('base64');
  const reader = await target.page().context().newPage();
  try {
    await reader.addScriptTag({ path: JSQR });
    return await reader.evaluate(async (base64) => {
      const image = new Image();
      image.src = `data:image/png;base64,${base64}`;
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.width;
      canvas.height = image.height;
      const context = canvas.getContext('2d');
      if (!context) throw new Error('No canvas in this browser');
      context.drawImage(image, 0, 0);
      const { data, width, height } = context.getImageData(0, 0, image.width, image.height);
      const { jsQR } = window as unknown as { jsQR: JsQr };
      return jsQR(data, width, height, { inversionAttempts: 'dontInvert' })?.data ?? null;
    }, photo);
  } finally {
    await reader.close();
  }
}
