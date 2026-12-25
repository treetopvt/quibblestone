// ----------------------------------------------------------------------------
//  vaultClient.ts - the web client for the anonymous, server-side keepsake vault
//  (keepsake-vault/01, ADR 0003 Decision 2 / Layer 2, issue #196). A thin REST
//  client, NOT the feature: the real vault (re-vet, tale-id minting, storage, the
//  computed TTL, the per-vault cap) lives server-side in api/src/Vault/. This
//  module only POSTs the already-assembled tale and (for keepsake-vault/02) GETs
//  the vault's tales.
//
//  Mirrors web/src/gallery/publishTale.ts: the API base URL comes from
//  `import.meta.env.VITE_API_BASE_URL` (never hardcoded, CLAUDE.md section 4), and
//  it FAILS GRACEFULLY - a network error, a non-OK status, or an unparseable body
//  resolves null / false rather than throwing.
//
//  THE VAULT ID IS A BEARER CREDENTIAL, CARRIED IN A HEADER (AC-02, ADR 0003
//  "Handles are secrets"): every call sends the id in the `X-Vault-Id` request
//  HEADER, NEVER interpolated into a URL path or query string (a path segment would
//  leak the credential to access logs / Referer / history). There is no vault id in
//  any URL this module builds.
//
//  SAVING ONLINE IS A CHOICE (keepsake-vault/05): `saveTaleOnline` is called only when an
//  adult has turned online saving on for this device (see onlineSaving.ts). It never
//  throws and reports what happened, so the reveal can say where the story was kept.
//
//  Child safety (AC-04): this client sends only the already-assembled, already-
//  filtered story parts and the in-session nicknames - never raw submissions, never
//  PII. The SERVER re-vets every part + the byline before it ever stores them; a
//  lying client cannot get unfiltered content into the vault.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { readStoredVaultId } from './vaultId';

/** One ordered part of a tale body sent to / read from the vault: literal text or a coral word. */
export interface VaultTalePart {
  /** True for a player-supplied coral word (the server re-vets these), false for literal template text. */
  isWord: boolean;
  /** The part's text (a template run, or one already-vetted player word). */
  text: string;
}

/** Input to {@link saveTaleOnline}: the already-assembled tale plus its byline. */
export interface SaveVaultTaleInput {
  /** The tale title (already shown on the reveal). */
  title: string;
  /** The ordered body parts (from the reveal's assembled parts - literal text interleaved with coral words). */
  parts: VaultTalePart[];
  /** The joined in-session nicknames for the byline (e.g. "Sam & Mia"), or undefined for no crew. */
  bylineNames?: string;
}

/** One tale in the vault-list response (consumed by keepsake-vault/02). */
export interface VaultTaleView {
  /** The tale's server-minted id. */
  taleId: string;
  /** The tale title. */
  title: string;
  /** The ordered body parts. */
  parts: VaultTalePart[];
  /** The "carved by" byline nickname(s); may be empty. */
  bylineNames: string;
  /** When the tale was saved (server-stamped ISO instant). */
  createdUtc: string;
}

/** The request header carrying the vault-id bearer credential (never a URL path/query). */
const VAULT_ID_HEADER = 'X-Vault-Id';

/** `refused`: no family account has claimed this device's vault, so it takes no new stories. */
export type OnlineSaveResult = 'saved' | 'refused' | 'failed';

/**
 * Saves a finished, already-filtered tale to this device's vault (POST /api/vault/tales,
 * vault id in the X-Vault-Id header). Never mints a vault id and never throws.
 */
export async function saveTaleOnline(input: SaveVaultTaleInput): Promise<OnlineSaveResult> {
  const vaultId = readStoredVaultId();
  if (vaultId === null) return 'refused';
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/vault/tales`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        [VAULT_ID_HEADER]: vaultId,
      },
      body: JSON.stringify({
        title: input.title,
        parts: input.parts,
        bylineNames: input.bylineNames ?? '',
        // NOTE: no createdUtc - the server stamps it (AC-02); a client value is ignored.
      }),
    });
    if (response.ok) return 'saved';
    return response.status === 403 ? 'refused' : 'failed';
  } catch {
    return 'failed';
  }
}

/** Narrows an unknown parsed list body into a VaultTaleView[], or null if it does not match. */
function asVaultTales(value: unknown): VaultTaleView[] | null {
  if (typeof value !== 'object' || value === null) return null;
  const record = value as Record<string, unknown>;
  if (!Array.isArray(record.tales)) return null;
  const tales: VaultTaleView[] = [];
  for (const raw of record.tales) {
    if (typeof raw !== 'object' || raw === null) continue;
    const t = raw as Record<string, unknown>;
    if (typeof t.taleId !== 'string' || typeof t.title !== 'string') continue;
    const parts: VaultTalePart[] = Array.isArray(t.parts)
      ? t.parts
          .filter((p): p is Record<string, unknown> => typeof p === 'object' && p !== null)
          .map((p) => ({ isWord: p.isWord === true, text: typeof p.text === 'string' ? p.text : '' }))
      : [];
    tales.push({
      taleId: t.taleId,
      title: t.title,
      parts,
      bylineNames: typeof t.bylineNames === 'string' ? t.bylineNames : '',
      createdUtc: typeof t.createdUtc === 'string' ? t.createdUtc : '',
    });
  }
  return tales;
}

/**
 * GETs the vault's non-expired tales (GET /api/vault/tales, vault id in the
 * X-Vault-Id header) - consumed by keepsake-vault/02's gallery merge. Resolves the
 * tale list on success, or `null` on any failure (network error, non-OK status, an
 * unparseable body) so the caller can fall back to the device-local gallery alone.
 * Never throws.
 */
export async function listVaultTales(vaultId: string): Promise<VaultTaleView[] | null> {
  if (vaultId.length === 0) return null;
  return getTales('/api/vault/tales', { [VAULT_ID_HEADER]: vaultId });
}

/**
 * GETs the tales in every vault the signed-in family account has claimed
 * (keepsake-vault/05), so they show on a device that never held the vault id. Resolves
 * `null` on any failure. Never throws.
 */
export async function listAccountTales(credential: string): Promise<VaultTaleView[] | null> {
  return getTales('/api/vault/account/tales', { Authorization: `Bearer ${credential}` });
}

async function getTales(path: string, headers: Record<string, string>): Promise<VaultTaleView[] | null> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}${path}`, { method: 'GET', headers });
    if (!response.ok) return null;
    const body: unknown = await response.json();
    return asVaultTales(body);
  } catch {
    return null;
  }
}
