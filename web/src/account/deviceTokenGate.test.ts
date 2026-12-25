import { afterEach, describe, expect, it, vi } from 'vitest';
import { TOKEN_WAIT_MS, deviceTokenSettled, trackTokenRotation } from './deviceTokenGate';

describe('deviceTokenGate', () => {
  afterEach(() => vi.useRealTimers());

  it('waits for the rotation to finish', async () => {
    const order: string[] = [];
    let finish = () => {};
    trackTokenRotation(new Promise<void>((resolve) => (finish = resolve)).then(() => order.push('rotated')));
    const waiter = deviceTokenSettled().then(() => order.push('used'));
    finish();
    await waiter;
    expect(order).toEqual(['rotated', 'used']);
  });

  it('gives up waiting after the cap, and shrugs off a failure', async () => {
    vi.useFakeTimers();
    trackTokenRotation(new Promise(() => {}));
    const waiter = deviceTokenSettled();
    await vi.advanceTimersByTimeAsync(TOKEN_WAIT_MS);
    await waiter;

    trackTokenRotation(Promise.reject(new Error('offline')));
    await deviceTokenSettled();
  });
});
