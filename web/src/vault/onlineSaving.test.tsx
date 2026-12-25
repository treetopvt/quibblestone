// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  onlineSaving.test.tsx - stories go online only after a signed-in adult turns it on
//  (keepsake-vault/05): the choice, what keepTale sends, and the gallery panel.
// ----------------------------------------------------------------------------

import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import '../fontawesome';
import { describeKeptTale, keepTale } from '../gallery/keepTale';
import { theme } from '../theme';
import { isOnlineSavingOn, ONLINE_SAVING_STORAGE_KEY, turnOnOnlineSaving } from './onlineSaving';
import { OnlineSavingPanel } from './OnlineSavingPanel';
import { fetchOnlineTales, mergeGalleryTales } from './vaultGallery';
import { VAULT_ID_STORAGE_KEY } from './vaultId';

const VAULT_ID = '11111111-1111-4111-8111-111111111111';
const CODE = { claimCode: 'K5Q-2NX-8CP', claimCodeExpiresUtc: '2027-01-01T00:00:00Z' };
const TALE = { title: 'A tale', image: new Blob(['png']), parts: [{ isWord: true, text: 'banana' }] };

type Reply = { status?: number; body?: unknown };

/** Answers each "METHOD /path" with a canned reply; anything unlisted is a 500. */
function serve(replies: Record<string, Reply>) {
  const calls: string[] = [];
  vi.stubGlobal('fetch', (url: string, init?: RequestInit) => {
    const call = `${init?.method ?? 'GET'} ${url.slice(url.indexOf('/api/'))}`;
    calls.push(call);
    const { status = 200, body = {} } = replies[call] ?? { status: 500 };
    return Promise.resolve({ ok: status < 300, status, json: () => Promise.resolve(body) } as Response);
  });
  return calls;
}

beforeEach(() => localStorage.clear());
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe('keepTale', () => {
  it('sends nothing by default, even from a device that already has online stories', async () => {
    localStorage.setItem(VAULT_ID_STORAGE_KEY, VAULT_ID);
    const calls = serve({});

    expect((await keepTale(TALE)).online).toBe('off');
    expect(calls).toEqual([]);
  });

  it('saves online once chosen, and asks again when the account is gone', async () => {
    localStorage.setItem(VAULT_ID_STORAGE_KEY, VAULT_ID);
    localStorage.setItem(ONLINE_SAVING_STORAGE_KEY, 'on');

    serve({ 'POST /api/vault/tales': {} });
    expect((await keepTale(TALE)).online).toBe('saved');
    expect(isOnlineSavingOn()).toBe(true);

    serve({ 'POST /api/vault/tales': { status: 403 } });
    expect((await keepTale(TALE)).online).toBe('refused');
    expect(isOnlineSavingOn()).toBe(false);
  });

  it.each([
    [{ onDevice: true, online: 'off' }, /this device only.*lost/],
    [{ onDevice: true, online: 'saved' }, /this device and online/],
    [{ onDevice: true, online: 'failed' }, /this device only.*couldn't be saved online/],
    [{ onDevice: false, online: 'saved' }, /online, but not on this device/],
    [{ onDevice: false, online: 'off' }, /couldn't be kept/],
  ] as const)('says plainly where %o is', (kept, expected) => {
    expect(describeKeptTale(kept)).toMatch(expected);
  });
});

describe('turnOnOnlineSaving', () => {
  it('claims an unclaimed vault for the family', async () => {
    const calls = serve({ 'GET /api/vault/claim': { body: { claimed: false } }, 'POST /api/vault/claim': { body: CODE } });
    expect(await turnOnOnlineSaving('family')).toBe('on');
    expect(calls).toEqual(['GET /api/vault/claim', 'POST /api/vault/claim']);
    expect(isOnlineSavingOn()).toBe(true);
  });

  it.each([
    [true, 'on'],
    [false, 'other-family'],
  ])('never re-claims a claimed vault (ours: %s)', async (claimedByYou, expected) => {
    const calls = serve({ 'GET /api/vault/claim': { body: { claimed: true, code: CODE, claimedByYou } } });
    expect(await turnOnOnlineSaving('family')).toBe(expected);
    expect(calls).toEqual(['GET /api/vault/claim']);
    expect(isOnlineSavingOn()).toBe(claimedByYou);
  });

  it('stays off when the server cannot be reached', async () => {
    serve({});
    expect(await turnOnOnlineSaving('family')).toBe('failed');
    expect(isOnlineSavingOn()).toBe(false);
  });
});

describe('online stories in the gallery', () => {
  const online = { taleId: 'T1', title: 'Older', parts: [], bylineNames: '', createdUtc: '2026-12-01T00:00:00Z' };

  it('still shows existing online stories when signed out with online saving off', async () => {
    localStorage.setItem(VAULT_ID_STORAGE_KEY, VAULT_ID);
    serve({ 'GET /api/vault/tales': { body: { tales: [online] } } });
    expect(mergeGalleryTales([], await fetchOnlineTales(null)).map((tale) => tale.title)).toEqual(['Older']);
  });

  it('lists a story once when it comes from both the device and the account', async () => {
    localStorage.setItem(VAULT_ID_STORAGE_KEY, VAULT_ID);
    serve({
      'GET /api/vault/tales': { body: { tales: [online] } },
      'GET /api/vault/account/tales': { body: { tales: [online, { ...online, taleId: 'T2', title: 'Newer' }] } },
    });
    expect(mergeGalleryTales([], await fetchOnlineTales('family'))).toHaveLength(2);
  });
});

describe('OnlineSavingPanel', () => {
  function renderPanel(credential: string | null) {
    const actions = { onSignIn: vi.fn(), onTurnedOn: vi.fn() };
    render(
      <ThemeProvider theme={theme}>
        <OnlineSavingPanel credential={credential} {...actions} />
      </ThemeProvider>,
    );
    return actions;
  }

  it('warns, and offers only sign-in, when no adult is signed in', () => {
    const { onSignIn } = renderPanel(null);
    expect(screen.getByText(/gone for good/)).toBeTruthy();
    expect(screen.queryByRole('button', { name: /Save new stories online/ })).toBeNull();
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));
    expect(onSignIn).toHaveBeenCalledOnce();
  });

  it('lets a signed-in adult turn it on, then anyone turn it off', async () => {
    serve({ 'GET /api/vault/claim': { body: { claimed: false } }, 'POST /api/vault/claim': { body: CODE } });
    const { onTurnedOn } = renderPanel('family');
    fireEvent.click(screen.getByRole('button', { name: 'Save new stories online too' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Stop saving online' }));
    expect(onTurnedOn).toHaveBeenCalledOnce();
    expect(isOnlineSavingOn()).toBe(false);
  });
});
