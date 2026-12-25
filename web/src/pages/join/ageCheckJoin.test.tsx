// @vitest-environment jsdom
// A party-room code asks the age question before it seats anyone (child-safety/05).
import { act, renderHook } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { JoinResult } from '../../signalr/useGameHub';
import { useJoinWhenReady } from './useJoinWhenReady';

const request = { code: 'WXYZ', displayName: 'Maple', variant: 'gold' };
const refused: JoinResult = { ok: false, room: null, error: 'That room is for grown-ups only.', reconnectToken: null, needsAgeCheck: true };
const seated: JoinResult = { ok: true, room: null, error: null, reconnectToken: null };

describe('joining an adults-only party room', () => {
  it('asks first, and joins as an adult only after the person passes', async () => {
    const onJoin = vi.fn().mockResolvedValueOnce(refused).mockResolvedValueOnce(seated);
    const { result } = renderHook(() => useJoinWhenReady(onJoin));

    await act(() => result.current.join(request));
    expect(result.current.needsAgeCheck).toBe(true);
    expect(result.current.error).toBeNull();
    expect(onJoin).toHaveBeenCalledTimes(1);

    await act(async () => result.current.passAgeCheck());
    expect(onJoin).toHaveBeenLastCalledWith('WXYZ', 'Maple', 'gold', true);
    expect(result.current.needsAgeCheck).toBe(false);
  });

  it('does nothing more when the person backs out', async () => {
    const onJoin = vi.fn().mockResolvedValue(refused);
    const { result } = renderHook(() => useJoinWhenReady(onJoin));

    await act(() => result.current.join(request));
    act(() => result.current.closeAgeCheck());

    expect(result.current.needsAgeCheck).toBe(false);
    expect(onJoin).toHaveBeenCalledTimes(1);
  });
});
