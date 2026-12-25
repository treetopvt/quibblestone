// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  useStoryMaker.test - keeping the host's screen right when hub messages arrive in an
//  awkward order, or not at all (ai-on-demand-generation/01).
// ----------------------------------------------------------------------------

import { HubConnectionState, type HubConnection } from '@microsoft/signalr';
import { act, renderHook, waitFor } from '@testing-library/react';
import { useCallback } from 'react';
import { expect, it, vi } from 'vitest';
import { useStoryMaker, type StoryMakerInfo } from './useStoryMaker';

const OPEN: StoryMakerInfo = { state: 'open', left: 5, story: null, message: null };

function setUp(invoke: (method: string) => Promise<unknown>, hostInLobby = true) {
  const calls = vi.fn(invoke);
  const connection = { state: HubConnectionState.Connected, invoke: calls } as unknown as HubConnection;
  const connectionRef = { current: connection };
  const roomCodeRef = { current: 'QZS6' };
  const hook = renderHook(
    ({ active, credential }) => {
      const getCredential = useCallback(() => credential, [credential]);
      return useStoryMaker(connectionRef, roomCodeRef, active, getCredential);
    },
    { initialProps: { active: hostInLobby, credential: null as string | null } },
  );
  return { ...hook, calls };
}

it('asks only for the host in the lobby, and forgets when they leave it', async () => {
  const { result, rerender, calls } = setUp(async () => OPEN, false);
  expect(calls).not.toHaveBeenCalled();

  rerender({ active: true, credential: null });
  await waitFor(() => expect(result.current.info.state).toBe('open'));

  rerender({ active: false, credential: null });
  expect(result.current.info.state).toBe('off');
});

it('asks again with the new sign-in when a grown-up signs in after connecting', async () => {
  const { rerender, calls } = setUp(async () => OPEN);
  await waitFor(() => expect(calls).toHaveBeenLastCalledWith('GetStoryMaker', 'QZS6', null));

  rerender({ active: true, credential: 'signed-in' });
  await waitFor(() => expect(calls).toHaveBeenLastCalledWith('GetStoryMaker', 'QZS6', 'signed-in'));
});

it('stays off when the server does not know the feature', async () => {
  const { result, calls } = setUp(async () => {
    throw new Error('Method does not exist.');
  });
  await waitFor(() => expect(calls).toHaveBeenCalled());
  expect(result.current.info.state).toBe('off');
});

it('keeps a refusal that arrives before the reply to the request', async () => {
  let answer: (info: StoryMakerInfo) => void = () => {};
  const { result } = setUp((method) =>
    method === 'MakeStory' ? new Promise((resolve) => (answer = resolve)) : Promise.resolve(OPEN),
  );
  await waitFor(() => expect(result.current.info.state).toBe('open'));

  await act(async () => {
    const making = result.current.make('our dog');
    result.current.receive({ ...OPEN, message: 'Try a different one!' });
    answer({ ...OPEN, state: 'making' });
    await making;
  });

  expect(result.current.info).toEqual({ ...OPEN, message: 'Try a different one!' });
});

it('says so when a request cannot be sent, and when a report was not received', async () => {
  const { result } = setUp((method) => (method === 'GetStoryMaker' ? Promise.resolve(OPEN) : Promise.reject(new Error('gone'))));
  await waitFor(() => expect(result.current.info.state).toBe('open'));

  await act(() => result.current.make('our dog'));
  expect(result.current.info).toMatchObject({ state: 'open', message: expect.stringContaining('not connected') });

  await act(async () => expect(await result.current.report('asked-1')).toBe(false));
});
