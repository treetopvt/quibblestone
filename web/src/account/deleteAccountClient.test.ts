// ----------------------------------------------------------------------------
//  deleteAccountClient.test.ts - pins the deletion client's contract: the right
//  request goes out, and only a 2xx is ever reported as "deleted".
// ----------------------------------------------------------------------------

import { afterEach, describe, expect, it, vi } from 'vitest';
import { deleteAccount } from './deleteAccountClient';

const stubStatus = (status: number) => {
  const fn = vi.fn((_url: string, _init?: RequestInit) => Promise.resolve(new Response(null, { status })));
  vi.stubGlobal('fetch', fn);
  return fn;
};

describe('deleteAccount', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('sends the credential as a header and the typed email in the body', async () => {
    const fetchFn = stubStatus(204);

    expect(await deleteAccount('cred', 'parent@example.com')).toBe('deleted');

    const [url, init] = fetchFn.mock.calls[0];
    expect(url).toMatch(/\/api\/accounts\/delete$/);
    expect(url).not.toContain('cred');
    expect(init?.method).toBe('POST');
    expect(new Headers(init?.headers).get('Authorization')).toBe('Bearer cred');
    expect(JSON.parse(String(init?.body))).toEqual({ confirmEmail: 'parent@example.com' });
  });

  it.each([
    [401, 'signed-out'],
    [400, 'email-mismatch'],
    [503, 'failed'],
    [500, 'failed'],
  ])('maps a %i to "%s", never "deleted"', async (status, outcome) => {
    stubStatus(status);
    expect(await deleteAccount('cred', 'parent@example.com')).toBe(outcome);
  });

  it('reports a network failure as failed', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new Error('offline'))));
    expect(await deleteAccount('cred', 'parent@example.com')).toBe('failed');
  });
});
