// ----------------------------------------------------------------------------
//  useExtraStories.test.ts - the fetch behind the hook: it sends the credential the age
//  gate needs, drops broken stories, and answers null instead of throwing.
// ----------------------------------------------------------------------------

import { afterEach, describe, expect, it, vi } from 'vitest';
import { seedLibrary } from './seedLibrary';
import { fetchExtraStories } from './useExtraStories';

const story = { ...seedLibrary[0], id: 'ai-1' };

function stubFetch(status: number, body: unknown) {
  const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(body), { status }));
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

afterEach(() => vi.unstubAllGlobals());

describe('fetchExtraStories', () => {
  it('sends the credential and keeps only well-formed stories', async () => {
    const fetchMock = stubFetch(200, [story, { id: 'broken' }]);
    expect((await fetchExtraStories('token'))?.map((s) => s.id)).toEqual(['ai-1']);
    expect(fetchMock.mock.calls[0][1].headers.Authorization).toBe('Bearer token');
  });

  it('answers null when the server cannot help', async () => {
    stubFetch(500, {});
    expect(await fetchExtraStories(null)).toBeNull();
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
    expect(await fetchExtraStories(null)).toBeNull();
  });
});
