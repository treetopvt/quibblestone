// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  Home.test.tsx - the promises Home makes to a newcomer (design-system/06): the example
//  is consistent with itself, and a solo round never waits for the connection.
//  Layout is covered in a real browser by tests/home.spec.ts.
// ----------------------------------------------------------------------------

import { cleanup, fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { ThemeProvider } from '@mui/material';
import { afterEach, describe, expect, it, vi } from 'vitest';
import '../fontawesome';
import { theme } from '../theme';
import type { ConnectionStatus } from '../signalr/useGameHub';
import { Home } from './Home';

function renderHome(connectionStatus: ConnectionStatus) {
  const actions = {
    onPlaySolo: vi.fn(),
    onCreateGame: vi.fn(),
    onJoinGame: vi.fn(),
    onFavorites: vi.fn(),
    onGallery: vi.fn(),
    onAccount: vi.fn(),
    onGetMore: vi.fn(),
    onSupport: vi.fn(),
    onRetryConnection: vi.fn(),
  };
  render(
    <MemoryRouter>
      <ThemeProvider theme={theme}>
        <Home connectionStatus={connectionStatus} {...actions} />
      </ThemeProvider>
    </MemoryRouter>,
  );
  return actions;
}

const button = (name: string) => screen.getByRole<HTMLButtonElement>('button', { name });

afterEach(cleanup);

describe('Home', () => {
  it('shows the words a player gives, then the same words in the story', () => {
    renderHome('connected');
    const [words, story] = within(screen.getByRole('list', { name: 'How to play' })).getAllByRole('listitem');

    expect(story.textContent).toContain('The bride rode in on a wobbly llama and threw her meatballs to the crowd.');
    for (const word of ['wobbly', 'llama', 'meatballs']) {
      expect(within(words).getByText(word)).toBeTruthy();
    }
  });

  it.each(['connecting', 'disconnected'] as const)('lets someone play solo while %s', (status) => {
    const { onPlaySolo } = renderHome(status);

    fireEvent.click(button('Play solo right now'));

    expect(onPlaySolo).toHaveBeenCalledOnce();
    expect(button('Create a game').disabled).toBe(true);
    expect(button('Join a game').disabled).toBe(true);
  });

  it('offers a retry only once connecting has failed', () => {
    renderHome('connecting');
    expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull();
    cleanup();

    const { onRetryConnection } = renderHome('disconnected');
    fireEvent.click(button('Try again'));
    expect(onRetryConnection).toHaveBeenCalledOnce();
  });

  it('opens every way into a game once connected', () => {
    const { onCreateGame, onJoinGame } = renderHome('connected');

    fireEvent.click(button('Create a game'));
    fireEvent.click(button('Join a game'));

    expect(onCreateGame).toHaveBeenCalledOnce();
    expect(onJoinGame).toHaveBeenCalledOnce();
  });
});
