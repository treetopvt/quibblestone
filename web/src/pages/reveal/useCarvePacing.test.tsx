// @vitest-environment jsdom
// useCarvePacing.test.tsx - when each word lands, for every mode's pace.
import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useCarvePacing } from './useCarvePacing';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

const advance = (ms: number) => act(() => void vi.advanceTimersByTime(ms));

describe('useCarvePacing', () => {
  it('lands words in order, one per beat, then finishes', () => {
    const onLand = vi.fn();
    const { result } = renderHook(() => useCarvePacing(3, 1000, false, onLand));
    expect(result.current).toMatchObject({ landedCount: 0, done: false });

    advance(800);
    expect(result.current.landedCount).toBe(1);
    advance(999);
    expect(result.current.landedCount).toBe(1);
    advance(1);
    advance(1000);
    expect(result.current).toMatchObject({ landedCount: 3, done: false });
    advance(450);
    expect(result.current.done).toBe(true);
    expect(onLand.mock.calls).toEqual([[0], [1], [2]]);
  });

  it('shows everything at once when skipped, with no leftover taps', () => {
    const onLand = vi.fn();
    const { result } = renderHook(() => useCarvePacing(5, 1000, false, onLand));
    advance(800);
    act(() => result.current.finish());
    advance(10_000);
    expect(result.current).toMatchObject({ landedCount: 5, done: true });
    expect(onLand).toHaveBeenCalledTimes(1);
  });

  it('is finished from the first frame with reduced motion or no words', () => {
    expect(renderHook(() => useCarvePacing(5, 1000, true, vi.fn())).result.current.done).toBe(true);
    expect(renderHook(() => useCarvePacing(0, 1000, false, vi.fn())).result.current.done).toBe(true);
  });

  it('does not replay when a remix fills a skipped blank', () => {
    const { result, rerender } = renderHook(({ count }) => useCarvePacing(count, 100, false, vi.fn()), {
      initialProps: { count: 2 },
    });
    act(() => result.current.finish());
    rerender({ count: 3 });
    expect(result.current).toMatchObject({ landedCount: 3, done: true });
  });
});
