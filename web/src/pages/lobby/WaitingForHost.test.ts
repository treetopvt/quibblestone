// ----------------------------------------------------------------------------
//  WaitingForHost.test - the sentence a waiting guest reads (session-engine/14, AC-02).
// ----------------------------------------------------------------------------

import { expect, it } from 'vitest';
import { waitingMessage } from './WaitingForHost';

const host = { nickname: 'Mossy', variant: 'teal', isHost: true, connected: true };

it('names the person everyone is waiting for', () => {
  expect(waitingMessage(host, false)).toContain('Waiting for Mossy');
});

it('says when that person has dropped off', () => {
  expect(waitingMessage({ ...host, connected: false }, false)).toContain('Mossy stepped away');
});

it('tells a latecomer they are in the next story', () => {
  expect(waitingMessage(host, true)).toContain('next one');
});
