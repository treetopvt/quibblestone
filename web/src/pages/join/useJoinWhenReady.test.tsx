// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  useJoinWhenReady.test - waiting out a running round (session-engine/14, AC-03).
// ----------------------------------------------------------------------------

import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { JoinResult } from '../../signalr/useGameHub';
import { JOIN_RETRY_MS, useJoinWhenReady } from './useJoinWhenReady';

const REQUEST = { code: 'QZS6', displayName: 'Maple', variant: 'teal' };
const result = (over: Partial<JoinResult>): JoinResult => ({
  ok: false, room: null, error: null, reconnectToken: null, ...over,
});
const busy = result({ error: 'busy', roundInProgress: true });

beforeEach(() => void vi.useFakeTimers());
afterEach(() => void vi.useRealTimers());

const tick = () => act(() => vi.advanceTimersByTimeAsync(JOIN_RETRY_MS));

it('keeps asking until the player is seated', async () => {
  const onJoin = vi.fn()
    .mockResolvedValueOnce(busy)
    .mockResolvedValueOnce(result({ error: 'offline', offline: true }))
    .mockResolvedValueOnce(result({ ok: true }));
  const { result: hook } = renderHook(() => useJoinWhenReady(onJoin));

  await act(() => hook.current.join(REQUEST));
  expect(hook.current.waiting).toBe(true);
  expect(hook.current.error).toBeNull();

  await tick();
  expect(hook.current.waiting).toBe(true);
  await tick();
  await tick();
  expect(onJoin).toHaveBeenCalledTimes(3);
});

it('stops waiting and explains when a real problem comes back', async () => {
  const onJoin = vi.fn().mockResolvedValueOnce(busy).mockResolvedValue(result({ error: 'That name is taken' }));
  const { result: hook } = renderHook(() => useJoinWhenReady(onJoin));
  await act(() => hook.current.join(REQUEST));
  await tick();
  expect(hook.current.waiting).toBe(false);
  expect(hook.current.error).toBe('That name is taken');
  await tick();
  expect(onJoin).toHaveBeenCalledTimes(2);
});

it('stops asking when the player gives up', async () => {
  const onJoin = vi.fn().mockResolvedValue(busy);
  const { result: hook } = renderHook(() => useJoinWhenReady(onJoin));
  await act(() => hook.current.join(REQUEST));
  act(() => hook.current.stopWaiting());
  await tick();
  expect(onJoin).toHaveBeenCalledTimes(1);
});
