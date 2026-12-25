// ----------------------------------------------------------------------------
//  storyFactoryClient.ts - the admin console's REST client for AI story batches
//  (ai-content-factory/01-02). A thin wrapper over /api/admin/story-candidates: every
//  rule (the switch, moderation, the spend cap, who may approve) lives on the server.
//
//  Part of the separate admin bundle, so it imports nothing from the kid app. Calls
//  never throw: a network fault or an unexpected body becomes a friendly message. A
//  refusal from the server carries its own readable message, which is passed through.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

/** One piece of a story preview: an example word, or the text around it. */
export interface StoryPreviewPart {
  isWord: boolean;
  text: string;
}

/** A generated story waiting for a decision. */
export interface StoryCandidate {
  id: string;
  title: string;
  /** True for all-ages, false for teen-plus. */
  familySafe: boolean;
  themes: string[];
  blankCount: number;
  /** The story filled in with its own example words. */
  preview: StoryPreviewPart[];
  /** The editable source text. */
  script: string;
}

/** An approved story, listed so it can be taken back out of the game. */
export interface ApprovedStory {
  id: string;
  title: string;
  familySafe: boolean;
}

/** Progress of the latest batch. */
export interface StoryBatch {
  requested: number;
  written: number;
  discarded: number;
  running: boolean;
  /** Why the batch fell short, or null. */
  message: string | null;
}

/** Everything the story queue shows. */
export interface StoryQueue {
  switchedOn: boolean;
  safetyReady: boolean;
  aiAvailable: boolean;
  batch: StoryBatch | null;
  stories: StoryCandidate[];
  /** Whether approved stories are being dealt to players. */
  inPlay: boolean;
  approved: ApprovedStory[];
  /** Stories made on request that a player reported. They can be read and deleted, nothing else. */
  reported: StoryCandidate[];
}

/** The outcome of an action, with a message fit to show. */
export interface StoryActionResult {
  ok: boolean;
  message: string;
}

const UNAVAILABLE_MESSAGE = 'We could not reach the story queue just now - please try again in a moment.';

const BASE_URL = `${import.meta.env.VITE_API_BASE_URL}/api/admin/story-candidates`;

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

function asPreviewPart(value: unknown): StoryPreviewPart | null {
  if (!isRecord(value) || typeof value.isWord !== 'boolean' || typeof value.text !== 'string') return null;
  return { isWord: value.isWord, text: value.text };
}

/** Narrows a whole preview, or null when any part is unreadable. */
export function asPreview(value: unknown): StoryPreviewPart[] | null {
  if (!Array.isArray(value)) return null;
  const parts = value.map(asPreviewPart).filter((part): part is StoryPreviewPart => part !== null);
  return parts.length === value.length ? parts : null;
}

/** Narrows one story. A story with any missing field is dropped: it could not be judged fairly. */
function asStory(value: unknown): StoryCandidate | null {
  if (!isRecord(value)) return null;
  const { id, title, familySafe, themes, blankCount, preview, script } = value;
  if (typeof id !== 'string' || typeof title !== 'string' || typeof script !== 'string') return null;
  if (typeof familySafe !== 'boolean' || typeof blankCount !== 'number') return null;
  if (!Array.isArray(themes)) return null;
  const parts = asPreview(preview);
  if (parts === null) return null;
  return {
    id,
    title,
    familySafe,
    themes: themes.filter((theme): theme is string => typeof theme === 'string'),
    blankCount,
    preview: parts,
    script,
  };
}

function asApproved(value: unknown): ApprovedStory | null {
  if (!isRecord(value)) return null;
  const { id, title, familySafe } = value;
  if (typeof id !== 'string' || typeof title !== 'string' || typeof familySafe !== 'boolean') return null;
  return { id, title, familySafe };
}

function asBatch(value: unknown): StoryBatch | null {
  if (!isRecord(value)) return null;
  const { requested, written, discarded, running, message } = value;
  if (typeof requested !== 'number' || typeof written !== 'number' || typeof discarded !== 'number') return null;
  if (typeof running !== 'boolean') return null;
  return { requested, written, discarded, running, message: typeof message === 'string' ? message : null };
}

/** Narrows the queue response, or null when it is not one. */
export function asStoryQueue(value: unknown): StoryQueue | null {
  if (!isRecord(value) || !Array.isArray(value.stories)) return null;
  const { switchedOn, safetyReady, aiAvailable } = value;
  if (typeof switchedOn !== 'boolean' || typeof safetyReady !== 'boolean' || typeof aiAvailable !== 'boolean') return null;
  return {
    switchedOn,
    safetyReady,
    aiAvailable,
    batch: asBatch(value.batch),
    stories: value.stories.map(asStory).filter((story): story is StoryCandidate => story !== null),
    inPlay: value.inPlay === true,
    approved: Array.isArray(value.approved)
      ? value.approved.map(asApproved).filter((story): story is ApprovedStory => story !== null)
      : [],
    reported: Array.isArray(value.reported)
      ? value.reported.map(asStory).filter((story): story is StoryCandidate => story !== null)
      : [],
  };
}

/** Sends one authenticated request. The bearer covers cross-origin deployments; the cookie covers same-site ones. */
function send(path: string, method: string, credential: string | null, body?: unknown): Promise<Response> {
  return fetch(`${BASE_URL}${path}`, {
    method,
    headers: {
      ...(credential ? { Authorization: `Bearer ${credential}` } : {}),
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
    },
    credentials: 'include',
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

/** Loads the queue, or null when it cannot be reached. */
export async function loadStoryQueue(credential: string | null): Promise<StoryQueue | null> {
  try {
    const response = await send('', 'GET', credential);
    return response.ok ? asStoryQueue(await response.json()) : null;
  } catch {
    return null;
  }
}

/** Runs one action and turns whatever comes back into a message. */
async function act(path: string, method: string, credential: string | null, body?: unknown): Promise<StoryActionResult> {
  try {
    const response = await send(path, method, credential, body);
    const payload: unknown = await response.json().catch(() => null);
    const message = isRecord(payload) && typeof payload.message === 'string' ? payload.message : '';
    return { ok: response.ok, message: message || (response.ok ? '' : UNAVAILABLE_MESSAGE) };
  } catch {
    return { ok: false, message: UNAVAILABLE_MESSAGE };
  }
}

/** Starts a batch. */
export function startStoryBatch(
  batch: { count: number; theme: string; familySafe: boolean },
  credential: string | null,
): Promise<StoryActionResult> {
  return act('/batches', 'POST', credential, batch);
}

/** Saves an edited story. It still needs approval afterwards. */
export function saveStory(id: string, script: string, credential: string | null): Promise<StoryActionResult> {
  return act(`/${encodeURIComponent(id)}`, 'PUT', credential, { script });
}

/** Approves or rejects a waiting story, or withdraws an approved one (back to waiting). */
export function decideStory(
  id: string,
  decision: 'approve' | 'reject' | 'withdraw',
  credential: string | null,
): Promise<StoryActionResult> {
  return act(`/${encodeURIComponent(id)}/${decision}`, 'POST', credential);
}

/** Deletes a reported story for good. */
export function deleteReportedStory(id: string, credential: string | null): Promise<StoryActionResult> {
  return act(`/${encodeURIComponent(id)}`, 'DELETE', credential);
}
