import { describe, expect, it } from 'vitest';
import { isLinkedToAccount } from './linkThisDevice';

const device = (deviceTokenId: string, revoked = false) => ({
  deviceTokenId,
  label: 'quiet fox',
  createdUtc: '',
  lastUsedUtc: null,
  isAdultConfirmedDevice: false,
  revoked,
});
const ID = '3F2504E0-4F89-11D3-9A0C-0305E82C3301';
const TOKEN = 'v1.aaaa.3f2504e04f8911d39a0c0305e82c3301.secret';

describe('isLinkedToAccount', () => {
  it('matches this device by its id, whatever the dashes and case', () => {
    expect(isLinkedToAccount(TOKEN, [device(ID)])).toBe(true);
  });

  it('is false for no token, another family, or a revoked link', () => {
    expect(isLinkedToAccount(null, [device(ID)])).toBe(false);
    expect(isLinkedToAccount(TOKEN, [])).toBe(false);
    expect(isLinkedToAccount(TOKEN, [device(ID, true)])).toBe(false);
  });
});
