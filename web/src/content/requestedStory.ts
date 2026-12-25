// ----------------------------------------------------------------------------
//  requestedStory.ts - facts about stories a family asked for
//  (ai-on-demand-generation/01).
//
//  These exist only while their room is open, so a star on one would lead nowhere later,
//  and no person checked them, so they get no public link. The id says which they are.
// ----------------------------------------------------------------------------

/** Mirrors StoryMakerService.IdPrefix on the server. */
const REQUESTED_PREFIX = 'asked-';

/** Mirrors StoryWish.MaxLength on the server. */
export const MAX_IDEA_LENGTH = 120;

/** Whether a story was made on request for one room. */
export function isRequestedStory(templateId: string): boolean {
  return templateId.startsWith(REQUESTED_PREFIX);
}
