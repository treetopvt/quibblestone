// @vitest-environment jsdom
// The three steps of the party-room age question (child-safety/03).
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AgeCheckDialog } from './AgeCheckDialog';

const onConfirm = vi.fn();
const open = () => render(<AgeCheckDialog confirmLabel="Join the party" onConfirm={onConfirm} onClose={() => {}} />);
const answer = (year: number) => {
  fireEvent.change(screen.getByLabelText('Month'), { target: { value: '1' } });
  fireEvent.change(screen.getByLabelText('Year'), { target: { value: String(year) } });
  fireEvent.click(screen.getByText('Continue'));
};
const thisYear = new Date().getFullYear();

describe('AgeCheckDialog', () => {
  beforeEach(() => {
    localStorage.clear();
    onConfirm.mockClear();
  });
  afterEach(cleanup);

  it('does not hint at an age limit while asking', () => {
    open();
    expect(document.body.textContent).not.toMatch(/adult|grown|\b18\b/i);
  });

  it('tells an adult what the room is, and goes in only on their tap', () => {
    open();
    answer(thisYear - 30);
    expect(screen.getByText('Party room: adults only')).toBeTruthy();
    expect(onConfirm).not.toHaveBeenCalled();
    fireEvent.click(screen.getByText('Join the party'));
    expect(onConfirm).toHaveBeenCalledOnce();
  });

  it('refuses a child and stays closed when they open it again', () => {
    open();
    answer(thisYear - 12);
    expect(screen.getByText('This one is for grown-ups')).toBeTruthy();

    cleanup();
    open();
    expect(screen.queryByLabelText('Year')).toBeNull();
    expect(onConfirm).not.toHaveBeenCalled();
  });
});
