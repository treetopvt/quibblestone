// @vitest-environment jsdom
// The age rule and the one-day lock behind the party-room age question (child-safety/05).
import { beforeEach, describe, expect, it } from 'vitest';
import { birthYears, isAdult, isAgeCheckLocked, lockAgeCheck } from './ageCheck';

const today = new Date(2027, 2, 15); // 15 March 2027

describe('isAdult', () => {
  it.each([
    [1980, 6, true],
    [2009, 2, true], // turned 18 last month
    [2009, 3, false], // turns 18 some day this month: not certain yet
    [2009, 4, false],
    [2015, 1, false],
    [2027, 1, false],
  ])('born %i-%i: %s', (year, month, expected) => {
    expect(isAdult(year, month, today)).toBe(expected);
  });
});

describe('birthYears', () => {
  it('starts at this year, so the list does not hint at a minimum age', () => {
    expect(birthYears(today)[0]).toBe(2027);
    expect(birthYears(today)).toContain(1930);
  });
});

describe('the lock after a too-young answer', () => {
  const now = today.getTime();
  const hours = (count: number) => count * 60 * 60 * 1000;
  beforeEach(() => localStorage.clear());

  it('is open until someone answers that they are too young', () => {
    expect(isAgeCheckLocked(now)).toBe(false);
  });

  it('holds for a day, then opens again', () => {
    lockAgeCheck(now);
    expect(isAgeCheckLocked(now + hours(23))).toBe(true);
    expect(isAgeCheckLocked(now + hours(25))).toBe(false);
  });

  it('ignores a stored value it could not have written', () => {
    localStorage.setItem('quibblestone.ageCheck.lockedUntil', String(now + hours(1000)));
    expect(isAgeCheckLocked(now)).toBe(false);
  });

  it('stores nothing about the birth date', () => {
    lockAgeCheck(now);
    expect(Object.keys(localStorage)).toEqual(['quibblestone.ageCheck.lockedUntil']);
  });
});
