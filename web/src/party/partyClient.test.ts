// The party-room offer fails toward showing nothing (child-safety/03).
import { afterEach, describe, expect, it, vi } from 'vitest';
import { asPartyHosting, fetchPartyHosting } from './partyClient';

afterEach(() => vi.unstubAllGlobals());

describe('asPartyHosting', () => {
  it('reads a known answer', () => {
    expect(asPartyHosting({ hosting: 'allowed' })).toBe('allowed');
    expect(asPartyHosting({ hosting: 'needs-plan' })).toBe('needs-plan');
  });

  it.each([null, 'allowed', {}, { hosting: 'sure' }, { hosting: true }])('reads %j as unavailable', (body) => {
    expect(asPartyHosting(body)).toBe('unavailable');
  });
});

describe('fetchPartyHosting', () => {
  it('sends the credential in the header, never the address', async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, json: async () => ({ hosting: 'allowed' }) });
    vi.stubGlobal('fetch', fetchMock);

    expect(await fetchPartyHosting('secret')).toBe('allowed');
    const [url, init] = fetchMock.mock.calls[0] as [string, { headers: Record<string, string> }];
    expect(url).not.toContain('secret');
    expect(init.headers.Authorization).toBe('Bearer secret');
  });

  it('offers nothing when the server cannot be reached or refuses', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
    expect(await fetchPartyHosting(null)).toBe('unavailable');
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false }));
    expect(await fetchPartyHosting(null)).toBe('unavailable');
  });
});
