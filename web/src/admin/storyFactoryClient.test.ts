// ----------------------------------------------------------------------------
//  storyFactoryClient.test.ts - the story queue client never throws, passes the
//  server's own refusal messages through, and drops stories it cannot show in full.
// ----------------------------------------------------------------------------

import { afterEach, describe, expect, it, vi } from 'vitest';
import { asStoryQueue, decideStory, loadStoryQueue, startStoryBatch } from './storyFactoryClient';

const story = {
  id: 'ai-1',
  title: 'The Runaway Pancake',
  familySafe: true,
  themes: ['breakfast'],
  blankCount: 4,
  preview: [
    { isWord: false, text: 'A ' },
    { isWord: true, text: 'giant' },
  ],
  script: 'TITLE: The Runaway Pancake',
};
const queue = { switchedOn: true, safetyReady: true, aiAvailable: true, batch: null, stories: [story], inPlay: true, approved: [{ id: 'ai-2', title: 'Loud Soup', familySafe: true }], reported: [{ ...story, id: 'asked-1' }] };

function stubFetch(status: number, body: unknown) {
  const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(body), { status }));
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

afterEach(() => vi.unstubAllGlobals());

describe('asStoryQueue', () => {
  it('reads a complete queue', () => {
    expect(asStoryQueue(queue)).toEqual(queue);
  });

  it('drops a story with a missing age tier or a broken preview', () => {
    const noTier = { ...story, familySafe: undefined };
    const badPreview = { ...story, preview: [{ text: 'A ' }] };
    expect(asStoryQueue({ ...queue, stories: [noTier, badPreview, story] })?.stories).toEqual([story]);
  });

  it('treats missing or broken approved and reported data as nothing', () => {
    const read = asStoryQueue({ ...queue, inPlay: undefined, approved: [{ id: 'ai-2' }], reported: 'oops' });
    expect(read).toMatchObject({ inPlay: false, approved: [], reported: [] });
  });

  it('refuses a body that is not a queue', () => {
    expect(asStoryQueue({ stories: [] })).toBeNull();
    expect(asStoryQueue(null)).toBeNull();
  });
});

describe('requests', () => {
  it('sends the batch with the operator credential', async () => {
    const fetchMock = stubFetch(202, {});
    const result = await startStoryBatch({ count: 3, theme: 'space', familySafe: true }, 'token');

    expect(result.ok).toBe(true);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain('/api/admin/story-candidates/batches');
    expect(init.headers.Authorization).toBe('Bearer token');
    expect(JSON.parse(init.body)).toEqual({ count: 3, theme: 'space', familySafe: true });
  });

  it("passes the server's refusal through", async () => {
    stubFetch(409, { message: 'A batch is already running.' });
    expect(await decideStory('ai-1', 'approve', null)).toEqual({ ok: false, message: 'A batch is already running.' });
  });

  it('turns a network fault into a friendly message', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
    expect(await loadStoryQueue(null)).toBeNull();
    expect((await decideStory('ai-1', 'reject', null)).message).toContain('try again');
  });
});
