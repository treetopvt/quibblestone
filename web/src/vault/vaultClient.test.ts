// ----------------------------------------------------------------------------
//  vaultClient.test.ts - covers the web vault client for keepsake-vault/01 (issue
//  #196). The real vault (re-vet, tale-id minting, storage, TTL, cap) is server-
//  side; this proves the CLIENT contract:
//    - AC-02 HEADER: the vault id rides the X-Vault-Id HEADER, never a URL path.
//    - AC-02 SERVER STAMP: the body carries no createdUtc (the server stamps it).
//    - graceful failure: save/list resolve false/null (never throw) on any fault.
//  Runs in the default `node` env (no jsdom dependency): we stub localStorage +
//  fetch ourselves (localStorage backs the vault id the save reads).
// ----------------------------------------------------------------------------

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { listAccountTales, listVaultTales, saveTaleOnline } from './vaultClient';
import { VAULT_ID_STORAGE_KEY } from './vaultId';

// A tiny in-memory localStorage stand-in (the node test env has no DOM).
function fakeLocalStorage(): Storage {
  const map = new Map<string, string>();
  return {
    getItem: (k: string) => (map.has(k) ? map.get(k)! : null),
    setItem: (k: string, v: string) => void map.set(k, v),
    removeItem: (k: string) => void map.delete(k),
    clear: () => map.clear(),
    key: (i: number) => Array.from(map.keys())[i] ?? null,
    get length() {
      return map.size;
    },
  } as Storage;
}

function mockFetch(impl: (url: string, init?: RequestInit) => Promise<Response>) {
  const fn = vi.fn(impl);
  vi.stubGlobal('fetch', fn);
  return fn;
}

const VAULT_ID = '11111111-1111-4111-8111-111111111111';

const cleanInput = {
  title: 'A tale',
  parts: [
    { isWord: false, text: 'Once ' },
    { isWord: true, text: 'banana' },
  ],
  bylineNames: 'Sam & Mia',
};

describe('saveTaleOnline', () => {
  beforeEach(() => {
    vi.stubGlobal('localStorage', fakeLocalStorage());
    localStorage.setItem(VAULT_ID_STORAGE_KEY, VAULT_ID);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('POSTs to /api/vault/tales with the vault id in the X-Vault-Id header (not the URL)', async () => {
    const fetchFn = mockFetch(() => Promise.resolve({ ok: true } as Response));

    expect(await saveTaleOnline(cleanInput)).toBe('saved');
    const [url, init] = fetchFn.mock.calls[0];
    expect(url).toMatch(/\/api\/vault\/tales$/);
    expect(url).not.toContain(VAULT_ID); // the id is NEVER in the URL (bearer secret)
    expect(init?.method).toBe('POST');
    expect((init?.headers as Record<string, string>)['X-Vault-Id']).toBe(VAULT_ID);
  });

  it('sends no createdUtc field (the server stamps it, AC-02)', async () => {
    const fetchFn = mockFetch(() => Promise.resolve({ ok: true } as Response));
    await saveTaleOnline(cleanInput);
    expect(JSON.parse(String(fetchFn.mock.calls[0][1]?.body))).toEqual(cleanInput);
  });

  it.each([
    [403, 'refused'],
    [409, 'failed'],
  ])('maps a %i to %s', async (status, expected) => {
    mockFetch(() => Promise.resolve({ ok: false, status } as Response));
    expect(await saveTaleOnline(cleanInput)).toBe(expected);
  });

  it('resolves failed (never throws) on a network failure', async () => {
    mockFetch(() => Promise.reject(new Error('offline')));
    await expect(saveTaleOnline(cleanInput)).resolves.toBe('failed');
  });

  it('sends nothing, and mints nothing, for a device with no vault id', async () => {
    localStorage.clear();
    const fetchFn = mockFetch(() => Promise.resolve({ ok: true } as Response));
    expect(await saveTaleOnline(cleanInput)).toBe('refused');
    expect(fetchFn).not.toHaveBeenCalled();
    expect(localStorage.getItem(VAULT_ID_STORAGE_KEY)).toBeNull();
  });
});

describe('listAccountTales', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('reads the family account with its credential in a header', async () => {
    const fetchFn = mockFetch(() =>
      Promise.resolve({ ok: true, json: () => Promise.resolve({ tales: [] }) } as Response),
    );
    expect(await listAccountTales('family-credential')).toEqual([]);
    const [url, init] = fetchFn.mock.calls[0];
    expect(url).toMatch(/\/api\/vault\/account\/tales$/);
    expect((init?.headers as Record<string, string>).Authorization).toBe('Bearer family-credential');
  });
});

describe('listVaultTales', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('GETs with the X-Vault-Id header and parses the tales', async () => {
    const fetchFn = mockFetch(() =>
      Promise.resolve({
        ok: true,
        json: () =>
          Promise.resolve({
            tales: [
              {
                taleId: 'T1',
                title: 'A tale',
                parts: [{ isWord: false, text: 'Once ' }],
                bylineNames: 'Sam',
                createdUtc: '2026-07-09T00:00:00Z',
              },
            ],
          }),
      } as Response),
    );

    const tales = await listVaultTales(VAULT_ID);

    expect(tales).toHaveLength(1);
    expect(tales?.[0].taleId).toBe('T1');
    const [url, init] = fetchFn.mock.calls[0];
    expect(url).toMatch(/\/api\/vault\/tales$/);
    expect(init?.method).toBe('GET');
    expect((init?.headers as Record<string, string>)['X-Vault-Id']).toBe(VAULT_ID);
  });

  it('resolves null (never throws) on a network failure', async () => {
    mockFetch(() => Promise.reject(new Error('offline')));
    await expect(listVaultTales(VAULT_ID)).resolves.toBeNull();
  });

  it('resolves null for an empty vault id without calling fetch', async () => {
    const fetchFn = mockFetch(() => Promise.resolve({ ok: true } as Response));
    expect(await listVaultTales('')).toBeNull();
    expect(fetchFn).not.toHaveBeenCalled();
  });
});
