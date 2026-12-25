// ----------------------------------------------------------------------------
//  StoryTrial - the Content tab's "Try story ideas" section (ai-on-demand-generation/01).
//  An operator types ideas the way a family would, and reads the stories, or which check
//  stopped each one. It works while "Make us a story" is switched off for families.
//
//  RESULTS ARE KEPT ONLY IN THE SERVER'S MEMORY, so the section offers to copy them all.
//
//  POLLS ONLY WHILE A TRIAL RUNS, like StoryFactory.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Button, Checkbox, FormControlLabel, LinearProgress, Stack, TextField, Typography } from '@mui/material';
import { StoryText } from './StoryText';
import {
  loadStoryTrials,
  MAX_TRIAL_IDEAS,
  SAMPLE_IDEAS,
  startStoryTrial,
  trialAsText,
  type StoryTrial as Trial,
  type StoryTrialItem,
  type StoryTrials,
} from './storyTrialClient';

const POLL_MS = 3000;

/** One idea: its story, or what stopped it. */
function TrialItem({ item }: { item: StoryTrialItem }) {
  return (
    <Stack component="article" spacing={1} sx={{ p: 3, borderRadius: '24px', bgcolor: 'card.main' }}>
      <Typography sx={{ fontWeight: 700, fontSize: 14, color: 'text.secondary' }}>
        "{item.idea}" ({item.seconds} seconds)
      </Typography>
      {item.outcome === 'made' ? (
        <>
          <Typography component="h4" sx={{ fontWeight: 800, color: 'text.primary' }}>
            {item.title}
          </Typography>
          <StoryText preview={item.preview} />
        </>
      ) : (
        <Typography sx={{ fontWeight: 700, color: 'text.primary' }}>
          {item.outcome === 'refused' ? 'Refused' : 'No answer'}. Stopped by {item.stoppedBy ?? 'an unknown check'}.
        </Typography>
      )}
    </Stack>
  );
}

/** The summary line, the copy button and every result. */
function TrialResults({ trial }: { trial: Trial }) {
  const [copied, setCopied] = useState(false);
  const made = trial.items.filter((item) => item.outcome === 'made').length;

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(trialAsText(trial));
      setCopied(true);
    } catch {
      setCopied(false);
    }
  };

  return (
    <Stack spacing={2}>
      <Typography role="status" sx={{ fontWeight: 700, fontSize: 14, color: 'text.primary' }}>
        {trial.running
          ? `Trying ideas: ${trial.items.length} of ${trial.requested} done`
          : `${made} of ${trial.requested} ideas became stories. Estimated AI cost: ${
              trial.costUsd === null ? 'unknown' : `$${trial.costUsd.toFixed(4)}`
            }`}
      </Typography>
      {trial.running ? (
        <LinearProgress variant="determinate" value={(trial.items.length / trial.requested) * 100} />
      ) : (
        <Button variant="outlined" onClick={() => void copy()} startIcon={<FontAwesomeIcon icon="clipboard-list" />}>
          {copied ? 'Copied' : 'Copy all results'}
        </Button>
      )}
      {trial.items.map((item, index) => (
        <TrialItem key={index} item={item} />
      ))}
    </Stack>
  );
}

export function StoryTrial({ credential }: { credential: string | null }) {
  const [state, setState] = useState<StoryTrials | null>(null);
  const [ideas, setIdeas] = useState(SAMPLE_IDEAS.join('\n'));
  const [thinkFirst, setThinkFirst] = useState(false);
  const [starting, setStarting] = useState(false);
  const [error, setError] = useState('');

  const refresh = useCallback(async () => {
    const next = await loadStoryTrials(credential);
    // Keep the last good results through a passing network fault.
    setState((current) => next ?? current);
  }, [credential]);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const running = state?.trial?.running ?? false;
  useEffect(() => {
    if (!running) return;
    const timer = setInterval(() => void refresh(), POLL_MS);
    return () => clearInterval(timer);
  }, [running, refresh]);

  const start = async () => {
    setStarting(true);
    const result = await startStoryTrial(ideas, thinkFirst, credential);
    setError(result.message);
    await refresh();
    setStarting(false);
  };

  if (!state) return null;

  return (
    <Stack spacing={3} sx={{ maxWidth: 560, mx: 'auto', width: '100%', px: { xs: 3, sm: 5 }, pt: 6 }}>
      <Typography component="h2" sx={{ fontWeight: 800, fontSize: 20, color: 'text.primary' }}>
        Try story ideas
      </Typography>
      <Typography sx={{ fontWeight: 600, fontSize: 14, color: 'text.secondary' }}>
        See what "Make us a story" would do with an idea. Players never see these. Leave this page open while it runs.
      </Typography>
      {state.problem ? (
        <Typography sx={{ fontWeight: 600, color: 'text.secondary' }}>{state.problem}</Typography>
      ) : (
        <Stack spacing={2}>
          <TextField
            multiline
            fullWidth
            minRows={5}
            label={`Ideas, one on each line (up to ${MAX_TRIAL_IDEAS})`}
            value={ideas}
            onChange={(event) => setIdeas(event.target.value)}
          />
          <FormControlLabel
            control={<Checkbox checked={thinkFirst} onChange={(event) => setThinkFirst(event.target.checked)} />}
            label="Let the AI think first (slower, costs more, for comparison only)"
          />
          <Button
            variant="contained"
            disabled={starting || running}
            onClick={() => void start()}
            startIcon={<FontAwesomeIcon icon="wand-magic-sparkles" />}
          >
            Try these ideas
          </Button>
        </Stack>
      )}
      {error && (
        <Typography role="alert" sx={{ fontWeight: 700, fontSize: 14, color: 'coral.main' }}>
          {error}
        </Typography>
      )}
      {state.trial && <TrialResults trial={state.trial} />}
    </Stack>
  );
}
