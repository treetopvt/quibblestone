// ----------------------------------------------------------------------------
//  ageCheck.ts - the rules behind the age question for adults-only party rooms
//  (child-safety/03). The screen is ./AgeCheckDialog.tsx.
//
//  WHY A BIRTH DATE AND NOT "ARE YOU 18?": a yes/no question tells a child which button to
//  press. Asking when someone was born does not give the answer away. For the same reason,
//  a "too young" answer is remembered on this device for a day, so going back and picking
//  another year does not work.
//
//  WHAT IS KEPT: only the time until which the question stays closed. The birth month and
//  year are never saved, sent, or logged.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

const ADULT_AGE = 18;
const LOCKED_UNTIL_KEY = 'quibblestone.ageCheck.lockedUntil';
const LOCK_MS = 24 * 60 * 60 * 1000;

/**
 * True when someone born in the given month is certainly 18 today. The day is not asked, so
 * the birthday month itself still counts as 17.
 * @param birthMonth 1 to 12.
 */
export function isAdult(birthYear: number, birthMonth: number, today: Date): boolean {
  const months = (today.getFullYear() - birthYear) * 12 + (today.getMonth() + 1 - birthMonth);
  return months > ADULT_AGE * 12;
}

/** The years to offer, newest first. Recent years are included so the list gives no hint. */
export function birthYears(today: Date): number[] {
  return Array.from({ length: 110 }, (_, index) => today.getFullYear() - index);
}

/** Whether someone on this device recently answered that they are too young. */
export function isAgeCheckLocked(now: number = Date.now()): boolean {
  try {
    const until = Number(localStorage.getItem(LOCKED_UNTIL_KEY));
    // The upper bound ignores a time no lock could have set, such as after a clock change.
    return until > now && until <= now + LOCK_MS;
  } catch {
    return false;
  }
}

/** Closes the question on this device for a day. */
export function lockAgeCheck(now: number = Date.now()): void {
  try {
    localStorage.setItem(LOCKED_UNTIL_KEY, String(now + LOCK_MS));
  } catch {
    // Storage is blocked: this visit is still refused, only the memory of it is lost.
  }
}
