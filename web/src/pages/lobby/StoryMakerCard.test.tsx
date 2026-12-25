// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  StoryMakerCard.test - what a host can see and do in each state of "Make us a story"
//  (ai-on-demand-generation/01).
// ----------------------------------------------------------------------------

import { ThemeProvider } from '@mui/material';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { theme } from '../../theme';
import type { StoryMaker, StoryMakerInfo } from '../../signalr/useStoryMaker';
import { StoryMakerCard } from './StoryMakerCard';

afterEach(cleanup);

const STORY = {
  id: 'asked-1',
  title: 'Biscuit Goes Up',
  preview: [
    { isWord: false, text: 'Biscuit wore a ' },
    { isWord: true, text: 'wobbly' },
    { isWord: false, text: ' helmet.' },
  ],
};

function show(info: Partial<StoryMakerInfo>, alone = false) {
  const maker: StoryMaker = {
    info: { state: 'open', left: 5, story: null, message: null, ...info },
    make: vi.fn(async () => {}),
    throwAway: vi.fn(async () => {}),
    report: vi.fn(async () => true),
  };
  const onPlay = vi.fn(async (): Promise<string | null> => 'Not now.');
  render(
    <ThemeProvider theme={theme}>
      <StoryMakerCard maker={maker} alone={alone} onPlay={onPlay} />
    </ThemeProvider>,
  );
  const row = screen.queryByRole('button', { name: /Make us a story/ });
  if (row) fireEvent.click(row);
  return { maker, onPlay, row };
}

const button = (name: string) => screen.getByRole<HTMLButtonElement>('button', { name });

describe('StoryMakerCard', () => {
  it('shows nothing while the feature is off', () => {
    expect(show({ state: 'off' }).row).toBeNull();
  });

  it('tells a host who is not signed in who can ask, with nothing to type into', () => {
    show({ state: 'needs-grown-up' });
    expect(screen.getByText(/They need to sign in/)).toBeTruthy();
    expect(screen.queryByRole('textbox')).toBeNull();
  });

  it('sends the typed idea, after saying what to leave out', () => {
    const { maker } = show({});
    expect(screen.getByText(/leave out last names, schools and addresses/)).toBeTruthy();
    expect(button('Make our story').disabled).toBe(true);

    fireEvent.change(screen.getByRole('textbox'), { target: { value: 'our dog in space' } });
    fireEvent.click(button('Make our story'));

    expect(maker.make).toHaveBeenCalledWith('our dog in space');
  });

  it('cannot ask once all of today\'s stories are used up', () => {
    show({ left: 0 });
    fireEvent.change(screen.getByRole('textbox'), { target: { value: 'our dog in space' } });
    expect(button('Make our story').disabled).toBe(true);
  });

  it('lets the host read a finished story before anyone plays it', async () => {
    const { onPlay } = show({ story: STORY });
    expect(screen.queryByText('wobbly')).toBeNull();

    fireEvent.click(button('Read it first'));
    expect(screen.getByText('wobbly')).toBeTruthy();

    fireEvent.click(button('Play this story'));
    expect(onPlay).toHaveBeenCalledWith('asked-1');
    expect(await screen.findByText('Not now.')).toBeTruthy();
  });

  it('waits for a second player before a story can start', () => {
    show({ story: STORY }, true);
    expect(button('Waiting for players').disabled).toBe(true);
  });

  it('reports only after a second tap', () => {
    const { maker } = show({ story: STORY });
    fireEvent.click(button('Something wrong? Report it'));
    expect(maker.report).not.toHaveBeenCalled();

    fireEvent.click(button('Report'));
    expect(maker.report).toHaveBeenCalledWith('asked-1');
  });
});
