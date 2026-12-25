// ----------------------------------------------------------------------------
//  ReportStory - tells players that an AI wrote this story, and lets any of them report
//  it (ai-on-demand-generation/01). Shown wherever a requested story is on screen.
//
//  Reporting ends the story for the whole room, so it takes a second tap to confirm.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { Button, Stack, Typography } from '@mui/material';
import { FriendlyNote } from './FriendlyNote';

export interface ReportStoryProps {
  /** Resolves false when the report did not reach the server. */
  onReport: () => Promise<boolean>;
}

export function ReportStory({ onReport }: ReportStoryProps) {
  const [step, setStep] = useState<'closed' | 'asking' | 'sending' | 'failed'>('closed');

  const send = async () => {
    setStep('sending');
    // On success the story leaves everyone's screen, and this with it.
    setStep((await onReport()) ? 'closed' : 'failed');
  };

  if (step === 'closed') {
    return (
      <Stack alignItems="center">
        <Typography sx={{ fontSize: 14, fontWeight: 600, color: 'text.secondary' }}>An AI wrote this story.</Typography>
        <Button variant="text" onClick={() => setStep('asking')} sx={{ minHeight: 44, fontSize: 15 }}>
          Something wrong? Report it
        </Button>
      </Stack>
    );
  }

  return (
    <Stack spacing={2}>
      <Typography role="status" sx={{ fontSize: 16, fontWeight: 700, textAlign: 'center' }}>
        Report this story? It goes away for everyone in the room, and we read it.
      </Typography>
      {step === 'failed' && <FriendlyNote tone="problem">That did not send. Please try again.</FriendlyNote>}
      <Stack direction="row" spacing={2}>
        <Button variant="outlined" fullWidth disabled={step === 'sending'} onClick={() => setStep('closed')}>
          Keep it
        </Button>
        <Button variant="outlined" fullWidth disabled={step === 'sending'} onClick={() => void send()}>
          Report
        </Button>
      </Stack>
    </Stack>
  );
}
