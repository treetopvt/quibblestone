// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  inviteSteps.test.tsx - an invited person's steps are reported once each, and the
//  request carries the step name and nothing else (analytics/02, AC-02 and AC-04).
//  Each test uses its own code, because a step is reported once per link per page load.
// ----------------------------------------------------------------------------

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, renderHook } from '@testing-library/react';
import type { JoinResult } from '../signalr/useGameHub';
import { useInviteSteps } from './inviteSteps';

const ok = { ok: true } as JoinResult;
const refused = { ok: false, error: 'That name is taken' } as JoinResult;

let bodies: string[];

beforeEach(() => {
  bodies = [];
  vi.stubGlobal('fetch', (_url: string, init: RequestInit) => {
    bodies.push(String(init.body));
    return Promise.resolve({ ok: true } as Response);
  });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe('useInviteSteps', () => {
  it('reports opened, tried and joined once each, even after a refusal and a retry', async () => {
    const onJoin = vi.fn().mockResolvedValueOnce(refused).mockResolvedValueOnce(ok);
    const { result, rerender } = renderHook(() => useInviteSteps('AAAA', onJoin));
    rerender();

    await result.current('AAAA', 'Maple', 'teal');
    expect(bodies).toEqual(['{"step":"invite-opened"}', '{"step":"invite-tried"}']);

    await expect(result.current('AAAA', 'Fern', 'teal')).resolves.toBe(ok);
    expect(bodies).toEqual(['{"step":"invite-opened"}', '{"step":"invite-tried"}', '{"step":"invite-joined"}']);
  });

  it('counts the same link once when the screen is opened again', () => {
    renderHook(() => useInviteSteps('BBBB', vi.fn())).unmount();
    renderHook(() => useInviteSteps('BBBB', vi.fn()));
    expect(bodies).toHaveLength(1);
  });

  it('passes the grown-ups answer through to the real join', async () => {
    const onJoin = vi.fn().mockResolvedValue(ok);
    const { result } = renderHook(() => useInviteSteps('GGGG', onJoin));
    await result.current('GGGG', 'Maple', 'teal', true);
    expect(onJoin).toHaveBeenCalledWith('GGGG', 'Maple', 'teal', true);
  });

  it('reports nothing for someone who typed a code', async () => {
    const { result } = renderHook(() => useInviteSteps(null, vi.fn().mockResolvedValue(ok)));
    await result.current('CCCC', 'Maple', 'teal');
    expect(bodies).toEqual([]);
  });

  it('stops counting when an invited person switches to a different code', async () => {
    const { result } = renderHook(() => useInviteSteps('DDDD', vi.fn().mockResolvedValue(ok)));
    await result.current('EEEE', 'Maple', 'teal');
    expect(bodies).toEqual(['{"step":"invite-opened"}']);
  });

  it('never lets a failed report get in the way of joining', async () => {
    vi.stubGlobal('fetch', () => {
      throw new Error('blocked');
    });
    const { result } = renderHook(() => useInviteSteps('FFFF', vi.fn().mockResolvedValue(ok)));
    await expect(result.current('FFFF', 'Maple', 'teal')).resolves.toBe(ok);
  });
});
