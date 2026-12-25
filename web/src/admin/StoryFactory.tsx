// ----------------------------------------------------------------------------
//  StoryFactory - the Content tab's AI story section (ai-content-factory/01-03): start
//  a batch, watch it run, approve, edit or reject each story, and take an approved one
//  back out of the game.
//
//  SHOWS WHY IT IS OFF: the feature needs an operator switch, a strong enough safety
//  filter, and working AI. When any is missing the section says which one instead of
//  offering a button that would be refused.
//
//  REPORTED STORIES come first: a player asked us to look at one that was made on request
//  (ai-on-demand-generation/01). It can only be read and deleted.
//
//  POLLS ONLY WHILE A BATCH RUNS, so an idle console makes no background requests.
//
//  Part of the separate admin bundle: theme and FontAwesome only, nothing from the kid
//  app. Plain and utilitarian, matching ReviewQueue.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import {
  Box,
  Button,
  Chip,
  LinearProgress,
  MenuItem,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import {
  decideStory,
  deleteReportedStory,
  loadStoryQueue,
  saveStory,
  startStoryBatch,
  type ApprovedStory,
  type StoryActionResult,
  type StoryBatch,
  type StoryCandidate,
  type StoryQueue,
} from './storyFactoryClient';

const POLL_MS = 3000;
const BATCH_SIZES = [1, 3, 5, 10] as const;

/** Runs an action, shows its message, and refreshes the queue. */
type RunAction = (action: () => Promise<StoryActionResult>) => Promise<boolean>;

/** The reason no batch can start, or null when one can. */
function offReason(queue: StoryQueue): string | null {
  if (!queue.switchedOn) return 'AI stories are switched off (setting: ai.stories.enabled).';
  if (!queue.safetyReady) return 'AI stories are paused until the word filter is strengthened.';
  if (!queue.aiAvailable) return 'AI is not set up or is switched off, so no new batch can start.';
  return null;
}

/** The form that starts a batch. */
function BatchForm({ busy, credential, run }: { busy: boolean; credential: string | null; run: RunAction }) {
  const [count, setCount] = useState<number>(5);
  const [theme, setTheme] = useState('');
  const [tier, setTier] = useState<'all-ages' | 'teen-plus'>('all-ages');

  return (
    <Stack spacing={2}>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
        <TextField select fullWidth label="Stories" value={count} onChange={(event) => setCount(Number(event.target.value))}>
          {BATCH_SIZES.map((size) => (
            <MenuItem key={size} value={size}>
              {size}
            </MenuItem>
          ))}
        </TextField>
        <TextField
          select
          fullWidth
          label="Audience"
          value={tier}
          onChange={(event) => setTier(event.target.value === 'teen-plus' ? 'teen-plus' : 'all-ages')}
        >
          <MenuItem value="all-ages">All ages</MenuItem>
          <MenuItem value="teen-plus">Teens and adults</MenuItem>
        </TextField>
      </Stack>
      <TextField
        fullWidth
        label="Theme (optional)"
        placeholder="space camping"
        value={theme}
        onChange={(event) => setTheme(event.target.value)}
        slotProps={{ htmlInput: { maxLength: 40 } }}
      />
      <Button
        variant="contained"
        disabled={busy}
        onClick={() => void run(() => startStoryBatch({ count, theme, familySafe: tier === 'all-ages' }, credential))}
        startIcon={<FontAwesomeIcon icon="wand-magic-sparkles" />}
      >
        Write stories
      </Button>
    </Stack>
  );
}

/** Progress of the latest batch, and why it fell short if it did. */
function BatchStatus({ batch }: { batch: StoryBatch }) {
  const discarded = batch.discarded > 0 ? `, ${batch.discarded} thrown away` : '';
  return (
    <Stack spacing={1} role="status">
      <Typography sx={{ fontWeight: 700, fontSize: 14, color: 'text.primary' }}>
        {batch.running ? 'Writing' : 'Last batch'}: {batch.written} of {batch.requested} ready{discarded}
      </Typography>
      {batch.running && <LinearProgress variant="determinate" value={(batch.written / batch.requested) * 100} />}
      {batch.message && (
        <Typography sx={{ fontWeight: 600, fontSize: 13.5, color: 'text.secondary' }}>{batch.message}</Typography>
      )}
    </Stack>
  );
}

/** A story filled in with its example words, which stand out. */
function StoryText({ story }: { story: StoryCandidate }) {
  return (
    <Typography sx={{ fontWeight: 600, fontSize: 15.5, lineHeight: 1.7, color: 'text.primary' }}>
      {story.preview.map((part, index) => (
        <Box key={index} component="span" sx={part.isWord ? { color: 'coral.main', fontWeight: 800 } : undefined}>
          {part.text}
        </Box>
      ))}
    </Typography>
  );
}

/** Stories players reported, to read and then delete. */
function ReportedStories({
  stories,
  busy,
  credential,
  run,
}: {
  stories: StoryCandidate[];
  busy: boolean;
  credential: string | null;
  run: RunAction;
}) {
  return (
    <Stack spacing={2}>
      <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18, color: 'text.primary' }}>
        Reported by players ({stories.length})
      </Typography>
      <Typography sx={{ fontWeight: 600, fontSize: 14, color: 'text.secondary' }}>
        Made on request and already gone from the game. If one is unsafe, turn requests off (setting:
        ai.stories.requests.enabled). Delete each one after reading it: it may hold a child's first name.
      </Typography>
      {stories.map((story) => (
        <Stack key={story.id} component="article" spacing={1.5} sx={{ p: 3, borderRadius: '24px', bgcolor: 'card.main' }}>
          <Typography component="h4" sx={{ fontWeight: 800, color: 'text.primary' }}>
            {story.title}
          </Typography>
          <StoryText story={story} />
          <Button
            variant="outlined"
            disabled={busy}
            onClick={() => void run(() => deleteReportedStory(story.id, credential))}
            startIcon={<FontAwesomeIcon icon="trash-can" />}
          >
            Delete
          </Button>
        </Stack>
      ))}
    </Stack>
  );
}

/** One story: its preview, or its source while being edited, plus the decisions. */
function StoryCard({
  story,
  busy,
  credential,
  run,
}: {
  story: StoryCandidate;
  busy: boolean;
  credential: string | null;
  run: RunAction;
}) {
  const theme = useTheme();
  // The working copy while editing, or null when showing the preview.
  const [draft, setDraft] = useState<string | null>(null);

  const save = async () => {
    if (draft === null) return;
    // Keep the editor open on a refusal, so nothing typed is lost.
    if (await run(() => saveStory(story.id, draft, credential))) setDraft(null);
  };

  return (
    <Stack
      component="article"
      spacing={2}
      sx={{
        p: 3,
        borderRadius: '24px',
        bgcolor: 'card.main',
        boxShadow: `0 10px 24px -16px ${alpha(theme.palette.stoneEdge.main, 0.6)}`,
      }}
    >
      <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18, color: 'text.primary' }}>
        {story.title}
      </Typography>
      <Stack direction="row" useFlexGap flexWrap="wrap" spacing={1}>
        <Chip size="small" color="primary" label={story.familySafe ? 'All ages' : 'Teens and adults'} />
        <Chip size="small" label={`${story.blankCount} blanks`} />
        {story.themes.map((tag) => (
          <Chip key={tag} size="small" variant="outlined" label={tag} />
        ))}
      </Stack>

      {draft === null ? (
        <StoryText story={story} />
      ) : (
        <TextField
          multiline
          fullWidth
          minRows={12}
          label="Story source"
          value={draft}
          onChange={(event) => setDraft(event.target.value)}
        />
      )}

      {draft === null ? (
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
          <Button
            variant="contained"
            fullWidth
            disabled={busy}
            onClick={() => void run(() => decideStory(story.id, 'approve', credential))}
            startIcon={<FontAwesomeIcon icon="circle-check" />}
          >
            Approve
          </Button>
          <Button
            variant="outlined"
            fullWidth
            disabled={busy}
            onClick={() => setDraft(story.script)}
            startIcon={<FontAwesomeIcon icon="pen" />}
          >
            Edit
          </Button>
          <Button
            variant="outlined"
            fullWidth
            disabled={busy}
            onClick={() => void run(() => decideStory(story.id, 'reject', credential))}
            startIcon={<FontAwesomeIcon icon="trash-can" />}
          >
            Reject
          </Button>
        </Stack>
      ) : (
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
          <Button variant="contained" fullWidth disabled={busy} onClick={() => void save()}>
            Save changes
          </Button>
          <Button variant="outlined" fullWidth disabled={busy} onClick={() => setDraft(null)}>
            Cancel
          </Button>
        </Stack>
      )}
    </Stack>
  );
}

/** The approved stories, each with a way back out. */
function ApprovedStories({
  stories,
  inPlay,
  busy,
  credential,
  run,
}: {
  stories: ApprovedStory[];
  inPlay: boolean;
  busy: boolean;
  credential: string | null;
  run: RunAction;
}) {
  return (
    <Stack spacing={1.5}>
      <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18, color: 'text.primary' }}>
        Approved stories ({stories.length})
      </Typography>
      <Typography sx={{ fontWeight: 600, fontSize: 14, color: 'text.secondary' }}>
        {inPlay
          ? 'Players can get these in solo and group games.'
          : 'Players do not get these yet (setting: ai.stories.play.enabled).'}
      </Typography>
      {stories.map((story) => (
        <Stack key={story.id} direction="row" spacing={2} alignItems="center" justifyContent="space-between">
          <Box sx={{ minWidth: 0 }}>
            <Typography sx={{ fontWeight: 700, color: 'text.primary' }}>{story.title}</Typography>
            <Typography sx={{ fontWeight: 600, fontSize: 13.5, color: 'text.secondary' }}>
              {story.familySafe ? 'All ages' : 'Teens and adults'}
            </Typography>
          </Box>
          <Button
            variant="outlined"
            disabled={busy}
            aria-label={`Withdraw ${story.title}`}
            onClick={() => void run(() => decideStory(story.id, 'withdraw', credential))}
            startIcon={<FontAwesomeIcon icon="rotate-left" />}
            sx={{ flexShrink: 0 }}
          >
            Withdraw
          </Button>
        </Stack>
      ))}
    </Stack>
  );
}

export function StoryFactory({ credential }: { credential: string | null }) {
  const [queue, setQueue] = useState<StoryQueue | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<StoryActionResult | null>(null);

  const refresh = useCallback(async () => {
    const next = await loadStoryQueue(credential);
    // Keep showing the last good queue through a passing network fault.
    setQueue((current) => next ?? current);
    setLoading(false);
  }, [credential]);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const batchRunning = queue?.batch?.running ?? false;
  useEffect(() => {
    if (!batchRunning) return;
    const timer = setInterval(() => void refresh(), POLL_MS);
    return () => clearInterval(timer);
  }, [batchRunning, refresh]);

  const run: RunAction = async (action) => {
    setBusy(true);
    setNotice(null);
    const result = await action();
    await refresh();
    setNotice(result.message ? result : null);
    setBusy(false);
    return result.ok;
  };

  const reason = queue ? offReason(queue) : null;

  return (
    <Stack spacing={3} sx={{ maxWidth: 560, mx: 'auto', width: '100%', px: { xs: 3, sm: 5 }, pt: 6 }}>
      <Typography component="h2" sx={{ fontWeight: 800, fontSize: 20, color: 'text.primary' }}>
        AI stories
      </Typography>

      {loading && <LinearProgress />}
      {!loading && !queue && (
        <Stack spacing={2} alignItems="flex-start">
          <Typography sx={{ fontWeight: 600, color: 'text.secondary' }}>We could not load the story queue.</Typography>
          <Button variant="outlined" onClick={() => void refresh()}>
            Try again
          </Button>
        </Stack>
      )}

      {queue && (
        <>
          {queue.reported.length > 0 && (
            <ReportedStories stories={queue.reported} busy={busy} credential={credential} run={run} />
          )}
          {reason ? (
            <Typography sx={{ fontWeight: 600, color: 'text.secondary' }}>{reason}</Typography>
          ) : (
            <BatchForm busy={busy || batchRunning} credential={credential} run={run} />
          )}
          {queue.batch && <BatchStatus batch={queue.batch} />}
          {notice && (
            <Typography role="status" sx={{ fontWeight: 700, fontSize: 14, color: notice.ok ? 'teal.dark' : 'coral.main' }}>
              {notice.message}
            </Typography>
          )}
          {queue.stories.length > 0 && (
            <Typography sx={{ fontWeight: 700, fontSize: 14, color: 'text.secondary' }}>
              {queue.stories.length} waiting for your approval. Example words are filled in.
            </Typography>
          )}
          {queue.stories.map((story) => (
            <StoryCard key={story.id} story={story} busy={busy} credential={credential} run={run} />
          ))}
          {queue.approved.length > 0 && (
            <ApprovedStories stories={queue.approved} inPlay={queue.inPlay} busy={busy} credential={credential} run={run} />
          )}
        </>
      )}
    </Stack>
  );
}
