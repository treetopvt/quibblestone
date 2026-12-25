// ----------------------------------------------------------------------------
//  storyRegistry.ts - every story this device can render, wherever it came from.
//
//  Four sources, one lookup:
//    - BUNDLED   : seedLibrary, always there (the free library).
//    - EXTRA     : free stories the server holds, such as approved AI stories
//                  (useExtraStories.ts). These join the solo pool for everyone.
//    - OWNED     : paid pack stories, fetched for a family that unlocked them
//                  (usePackShelf.ts). These join the pool solo play draws from.
//    - DELIVERED : a story the hub sent with a round. A guest in a paying host's room gets
//                  one, can play it, reveal it and see its title, but does not own it, so
//                  it never enters the solo pool.
//
//  WHY A SMALL MODULE STORE: SignalR handlers, pages and pure helpers all need the lookup,
//  and it only ever grows. No state library is needed for that; components that must
//  re-render when stories arrive use useStoryRegistry().
//
//  MEMORY ONLY. Paid text is never written to device storage.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useSyncExternalStore } from 'react';
import { getBlanks, type Template } from '../engine/template';
import { seedLibrary } from './seedLibrary';

const bundled = new Map(seedLibrary.map((story) => [story.id, story]));
let delivered = new Map<string, Template>();
let owned: readonly Template[] = [];
let extra: readonly Template[] = [];
let playable: readonly Template[] = seedLibrary;

const listeners = new Set<() => void>();

function changed(): void {
  // A new array identity on every change is what lets useSyncExternalStore notice.
  playable = [...seedLibrary, ...extra, ...owned];
  listeners.forEach((listener) => listener());
}

/**
 * Narrows a story from the server. A light shape check: enough that a malformed payload
 * is ignored instead of crashing the round screen.
 */
export function asTemplate(value: unknown): Template | null {
  if (typeof value !== 'object' || value === null) return null;
  const story = value as Partial<Template>;
  if (typeof story.id !== 'string' || typeof story.title !== 'string') return null;
  if (!Array.isArray(story.body) || typeof story.tags?.familySafe !== 'boolean') return null;
  const template = story as Template;
  const wellFormed = getBlanks(template).every(
    (blank) => typeof blank?.id === 'string' && Array.isArray(blank.sparkWords),
  );
  return wellFormed ? template : null;
}

/** Remembers a story the hub sent with a round, so every later lookup by id finds it. */
export function rememberDeliveredStory(value: unknown): void {
  const story = asTemplate(value);
  if (!story || bundled.has(story.id)) return;
  delivered = new Map(delivered).set(story.id, story);
  changed();
}

/** Replaces the stories this family owns (an empty list after a plan ends or a sign-out). */
export function setOwnedStories(stories: readonly Template[]): void {
  owned = stories.filter((story) => !bundled.has(story.id));
  changed();
}

/** Replaces the free stories that came from the server rather than the bundle. */
export function setExtraStories(stories: readonly Template[]): void {
  extra = stories.filter((story) => !bundled.has(story.id));
  changed();
}

/** Any story this device can render, or undefined. */
export function findStory(id: string): Template | undefined {
  return bundled.get(id) ?? [...extra, ...owned].find((story) => story.id === id) ?? delivered.get(id);
}

/** The stories solo play may draw from: the free library, extra free stories and owned packs. */
export function playableStories(): readonly Template[] {
  return playable;
}

/** The playable stories, re-rendering the caller when stories arrive or go. */
export function useStoryRegistry(): readonly Template[] {
  return useSyncExternalStore((listener) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  }, playableStories);
}
