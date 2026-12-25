// Pins the one rule that matters commercially and for the player: a delivered story can be
// rendered but never joins the solo pool, an owned one does both.
import { beforeEach, describe, expect, it } from 'vitest';
import { blank, text, type Template } from '../engine/template';
import { asTemplate, findStory, playableStories, rememberDeliveredStory, setExtraStories, setOwnedStories } from './storyRegistry';
import { seedLibrary } from './seedLibrary';

const story = (id: string): Template => ({
  id,
  title: `Title of ${id}`,
  body: [
    text('Once there was a '),
    blank({
      id: 'b1',
      category: 'noun',
      categoryLabel: 'NOUN',
      prompt: 'Name a thing',
      subHint: 'Anything',
      sparkWords: ['hat', 'boat', 'sock'],
    }),
  ],
  tags: { familySafe: true, ageRating: 'all-ages', themes: [] },
});

describe('storyRegistry', () => {
  beforeEach(() => {
    setOwnedStories([]);
    setExtraStories([]);
  });

  it('finds bundled stories and nothing unknown', () => {
    expect(findStory(seedLibrary[0].id)).toBe(seedLibrary[0]);
    expect(findStory('no-such-story')).toBeUndefined();
    expect(playableStories()).toHaveLength(seedLibrary.length);
  });

  it('renders a delivered story without adding it to the solo pool', () => {
    rememberDeliveredStory(story('guest-tale'));
    expect(findStory('guest-tale')?.title).toBe('Title of guest-tale');
    expect(playableStories().some((s) => s.id === 'guest-tale')).toBe(false);
  });

  it('adds owned stories to the solo pool and removes them when the plan ends', () => {
    setOwnedStories([story('owned-tale')]);
    expect(playableStories().some((s) => s.id === 'owned-tale')).toBe(true);
    setOwnedStories([]);
    expect(playableStories()).toHaveLength(seedLibrary.length);
    expect(findStory('owned-tale')).toBeUndefined();
  });

  it('adds extra free stories to the solo pool next to owned ones', () => {
    setExtraStories([story('ai-tale'), story(seedLibrary[0].id)]);
    setOwnedStories([story('owned-tale')]);
    expect(findStory('ai-tale')?.title).toBe('Title of ai-tale');
    // The copy of a bundled story is ignored, so nothing is dealt twice.
    expect(playableStories()).toHaveLength(seedLibrary.length + 2);
  });

  it('ignores a malformed payload', () => {
    for (const bad of [undefined, null, 'x', {}, { id: 'a', title: 'b' }, { ...story('c'), body: [{ type: 'blank' }] }]) {
      expect(asTemplate(bad)).toBeNull();
      expect(() => rememberDeliveredStory(bad)).not.toThrow();
    }
  });

  it('never lets the server replace a bundled story', () => {
    rememberDeliveredStory(story(seedLibrary[0].id));
    expect(findStory(seedLibrary[0].id)).toBe(seedLibrary[0]);
  });
});
