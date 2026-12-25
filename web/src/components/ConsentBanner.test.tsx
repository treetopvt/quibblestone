// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  ConsentBanner.test - where the analytics question may appear (analytics/01 AC-05,
//  session-engine/14). It floats over the bottom of the screen, so anywhere but the
//  home screen it would cover the Join, Create game or Start button.
// ----------------------------------------------------------------------------

import { ThemeProvider } from '@mui/material';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import { theme } from '../theme';
import { ConsentBanner } from './ConsentBanner';

vi.mock('../telemetry/analytics', () => ({
  setAnalyticsConsent: vi.fn(),
  shouldPromptConsent: () => true,
}));

afterEach(cleanup);

const renderAt = (path: string) =>
  render(
    <ThemeProvider theme={theme}>
      <MemoryRouter initialEntries={[path]}>
        <ConsentBanner />
      </MemoryRouter>
    </ThemeProvider>,
  );

it('asks on the home screen', () => {
  renderAt('/');
  expect(screen.getByRole('region', { name: 'Analytics notice' })).toBeTruthy();
});

it.each(['/join/QZS6', '/join', '/host', '/lobby', '/round', '/reveal'])('never covers the buttons on %s', (path) => {
  renderAt(path);
  expect(screen.queryByRole('region', { name: 'Analytics notice' })).toBeNull();
});
