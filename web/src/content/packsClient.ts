// ----------------------------------------------------------------------------
//  packsClient.ts - reads the story-pack shelf (GET /api/packs).
//
//  The server decides what this family owns and sends the stories only for those packs.
//  Never throws: with no answer the shelf is simply empty and free play carries on.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import type { Template } from '../engine/template';
import { asTemplate } from './storyRegistry';

/** A pack on the shelf. `stories` is empty unless `owned`. */
export interface StoryPack {
  packId: string;
  title: string;
  description: string;
  storyCount: number;
  owned: boolean;
  stories: Template[];
}

/** Narrows one pack, or null when it is not one. */
export function asStoryPack(value: unknown): StoryPack | null {
  if (typeof value !== 'object' || value === null) return null;
  const p = value as Record<string, unknown>;
  if (
    typeof p.packId !== 'string' ||
    typeof p.title !== 'string' ||
    typeof p.description !== 'string' ||
    typeof p.storyCount !== 'number' ||
    typeof p.owned !== 'boolean'
  ) {
    return null;
  }
  const stories = Array.isArray(p.stories)
    ? p.stories.map(asTemplate).filter((story): story is Template => story !== null)
    : [];
  return { packId: p.packId, title: p.title, description: p.description, storyCount: p.storyCount, owned: p.owned, stories };
}

/**
 * Loads the shelf as this family sees it, or null when the server could not be reached
 * (so a caller can keep what it already has).
 * @param credential the purchaser credential or family-device token, or null.
 */
export async function fetchPacks(credential: string | null): Promise<StoryPack[] | null> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/packs`, {
      headers: credential ? { Authorization: `Bearer ${credential}` } : {},
    });
    if (!response.ok) return null;
    const body: unknown = await response.json();
    if (!Array.isArray(body)) return null;
    return body.map(asStoryPack).filter((pack): pack is StoryPack => pack !== null);
  } catch {
    return null;
  }
}
