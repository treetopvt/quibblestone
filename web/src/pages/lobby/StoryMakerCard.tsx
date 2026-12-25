// ----------------------------------------------------------------------------
//  StoryMakerCard - the host's "Make us a story" row in the waiting room, and the dialog
//  behind it (ai-on-demand-generation/01).
//
//  FOUR VIEWS, picked by the server's answer:
//    needs-grown-up : says who can ask, with nothing to type into
//    open           : the idea box, with what not to put in it
//    making         : a progress bar. Closing the dialog is fine, the row says when it is ready
//    a story waits  : read it first, play it, or make a different one
//
//  READ IT FIRST matters: no person has checked the story, so the grown-up gets the chance
//  before the room does. It sits above the play button on purpose.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Button, Dialog, LinearProgress, Stack, TextField, Typography } from '@mui/material';
import { FriendlyNote, ReportStory } from '../../components';
import { MAX_IDEA_LENGTH } from '../../content/requestedStory';
import type { MadeStory, StoryMaker, StoryMakerInfo } from '../../signalr/useStoryMaker';

const MIN_IDEA_LENGTH = 3;

export interface StoryMakerCardProps {
  maker: StoryMaker;
  /** True until someone else joins: a round needs two people. */
  alone: boolean;
  /** Starts a round with the story. Resolves with a friendly reason when it could not start, else null. */
  onPlay: (storyId: string) => Promise<string | null>;
}

/** The line under "Make us a story" on the row. */
function rowSummary({ state, story, left }: StoryMakerInfo): string {
  if (state === 'needs-grown-up') return 'A signed-in grown-up can ask for one';
  if (state === 'making') return 'Writing your story...';
  if (story) return 'Your story is ready!';
  return left > 0 ? 'Tell us your idea and AI writes it' : 'More tomorrow';
}

/** The box a family types its idea into. */
function IdeaForm({ left, onMake }: { left: number; onMake: (idea: string) => void }) {
  const [idea, setIdea] = useState('');
  const ready = left > 0 && idea.trim().length >= MIN_IDEA_LENGTH;

  return (
    <Stack component="form" spacing={3} onSubmit={(event) => { event.preventDefault(); if (ready) onMake(idea); }}>
      <TextField
        multiline
        minRows={2}
        fullWidth
        autoFocus
        label="What should it be about?"
        placeholder="Our dog Biscuit goes to space"
        value={idea}
        onChange={(event) => setIdea(event.target.value)}
        helperText={`${idea.length} of ${MAX_IDEA_LENGTH}`}
        slotProps={{ htmlInput: { maxLength: MAX_IDEA_LENGTH } }}
      />
      <Typography sx={{ fontSize: 15, fontWeight: 600, color: 'text.secondary' }}>
        First names are fine. Please leave out last names, schools and addresses: what you type is sent to an AI service.
      </Typography>
      <Button type="submit" variant="contained" fullWidth disabled={!ready}>
        <FontAwesomeIcon icon="wand-magic-sparkles" style={{ width: 20, height: 20 }} />
        Make our story
      </Button>
      <Typography sx={{ fontSize: 14, fontWeight: 600, textAlign: 'center', color: 'text.secondary' }}>
        {left === 1 ? '1 story left today' : `${left} stories left today`}
      </Typography>
    </Stack>
  );
}

/** A finished story: read it, play it, or drop it. */
function ReadyStory({ story, alone, maker, onPlay }: StoryMakerCardProps & { story: MadeStory }) {
  const theme = useTheme();
  const [reading, setReading] = useState(false);
  const [starting, setStarting] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  const play = async () => {
    setStarting(true);
    setProblem(await onPlay(story.id));
    setStarting(false);
  };

  return (
    <Stack spacing={3}>
      <Typography component="h3" sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 21, textAlign: 'center' }}>
        {story.title}
      </Typography>
      {reading ? (
        <Typography
          sx={{ p: 3, borderRadius: '18px', bgcolor: alpha(theme.palette.stoneEdge.main, 0.1), fontSize: 16, fontWeight: 600, lineHeight: 1.6 }}
        >
          {story.preview.map((part, index) => (
            <Box key={index} component="span" sx={part.isWord ? { color: 'primary.main', fontWeight: 800 } : undefined}>
              {part.text}
            </Box>
          ))}
        </Typography>
      ) : (
        <Button variant="outlined" fullWidth onClick={() => setReading(true)}>
          <FontAwesomeIcon icon="book-open" style={{ width: 18, height: 18 }} />
          Read it first
        </Button>
      )}
      <Typography sx={{ fontSize: 14, fontWeight: 600, textAlign: 'center', color: 'text.secondary' }}>
        {reading ? 'Example words are filled in. Your crew picks the real ones.' : 'Reading it gives the surprise away, but only to you.'}
      </Typography>
      {problem && <FriendlyNote tone="problem">{problem}</FriendlyNote>}
      <Button variant="contained" fullWidth disabled={alone || starting} onClick={() => void play()}>
        {alone ? 'Waiting for players' : 'Play this story'}
      </Button>
      <Button variant="text" fullWidth onClick={() => void maker.throwAway()} sx={{ minHeight: 44 }}>
        Make a different one
      </Button>
      <ReportStory onReport={() => maker.report(story.id)} />
    </Stack>
  );
}

/** The dialog's content for the current state. */
function StoryMakerBody(props: StoryMakerCardProps) {
  const { maker } = props;
  const { state, story, left } = maker.info;
  if (state === 'needs-grown-up') {
    return (
      <Typography sx={{ fontSize: 17, fontWeight: 600, textAlign: 'center' }}>
        A grown-up can ask for a story made just for you. They need to sign in from the home screen first, then host the
        game.
      </Typography>
    );
  }
  if (state === 'making') {
    return (
      <Stack spacing={3} role="status">
        <LinearProgress />
        <Typography sx={{ fontSize: 17, fontWeight: 600, textAlign: 'center' }}>
          Writing your story. This can take a minute or two, so feel free to close this.
        </Typography>
      </Stack>
    );
  }
  return story ? (
    <ReadyStory key={story.id} {...props} story={story} />
  ) : (
    <IdeaForm left={left} onMake={(idea) => void maker.make(idea)} />
  );
}

export function StoryMakerCard(props: StoryMakerCardProps) {
  const theme = useTheme();
  const [open, setOpen] = useState(false);
  const { info } = props.maker;

  // Also closes the dialog for a host whose room is switched off or handed on.
  if (info.state === 'off') return null;

  return (
    <>
      <Button
        variant="outlined"
        fullWidth
        onClick={() => setOpen(true)}
        aria-haspopup="dialog"
        sx={{ justifyContent: 'flex-start', textAlign: 'left', gap: 2, px: 3, py: 2.5, height: 'auto', borderRadius: '20px', bgcolor: 'card.main' }}
      >
        <FontAwesomeIcon icon="wand-magic-sparkles" color={theme.palette.primary.main} style={{ width: 22, height: 22, flexShrink: 0 }} />
        <Box component="span" sx={{ minWidth: 0 }}>
          <Box component="span" sx={{ display: 'block', fontSize: 16.5, color: 'text.primary' }}>
            Make us a story
          </Box>
          <Box
            component="span"
            sx={{ display: 'block', fontFamily: '"Nunito", sans-serif', fontWeight: 700, fontSize: 14.5, color: 'text.secondary' }}
          >
            {rowSummary(info)}
          </Box>
        </Box>
      </Button>
      <Dialog
        open={open}
        onClose={() => setOpen(false)}
        fullWidth
        aria-labelledby="story-maker-title"
        slotProps={{ paper: { sx: { bgcolor: 'card.main', borderRadius: '26px', m: 4, maxWidth: 440 } } }}
      >
        <Stack spacing={3} sx={{ p: 5 }}>
          <Typography
            id="story-maker-title"
            component="h2"
            sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 24, textAlign: 'center' }}
          >
            Make us a story
          </Typography>
          {info.message && <FriendlyNote tone="problem">{info.message}</FriendlyNote>}
          <StoryMakerBody {...props} />
          <Button variant="text" fullWidth onClick={() => setOpen(false)} sx={{ minHeight: 44 }}>
            Close
          </Button>
        </Stack>
      </Dialog>
    </>
  );
}
