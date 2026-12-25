// ----------------------------------------------------------------------------
//  deleteAccountClient.ts - asks the server to permanently delete the signed-in
//  family account (accounts-identity/11, POST /api/accounts/delete).
//
//  The credential says which account; the typed email is the confirmation. Never
//  throws: every failure becomes an outcome the page can explain, and none of them is
//  ever reported as "deleted".
// ----------------------------------------------------------------------------

/** What happened: gone, sign-in expired, email did not match, or not finished (retry). */
export type DeleteAccountOutcome = 'deleted' | 'signed-out' | 'email-mismatch' | 'failed';

/** Deletes the account behind `credential`, confirmed by its typed email. */
export async function deleteAccount(credential: string, confirmEmail: string): Promise<DeleteAccountOutcome> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/accounts/delete`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${credential}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ confirmEmail }),
    });
    if (response.ok) return 'deleted';
    if (response.status === 401) return 'signed-out';
    if (response.status === 400) return 'email-mismatch';
    return 'failed';
  } catch {
    return 'failed';
  }
}
