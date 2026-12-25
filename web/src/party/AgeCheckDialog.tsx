// ----------------------------------------------------------------------------
//  AgeCheckDialog - the barrier in front of an adults-only party room (child-safety/05).
//  Shown to a guest who joins one and to a host who switches one on.
//
//  THREE STEPS:
//    ask      "When were you born?" It does not say why, so a child gets no hint about
//             which answer opens the door. The date stays in this component.
//    refused  Too young, or this device answered "too young" within the last day.
//    warn     Old enough: say plainly what kind of room this is, so nobody is surprised.
//             Going in takes one more deliberate tap.
//
//  The rules live in ./ageCheck.ts. A family device not marked as an adult's is refused by
//  the server whatever is answered here.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import {
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  InputLabel,
  NativeSelect,
  Stack,
  Typography,
} from '@mui/material';
import { birthYears, isAdult, isAgeCheckLocked, lockAgeCheck } from './ageCheck';

const MONTHS = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December',
];

export interface AgeCheckDialogProps {
  /** The button that goes through, e.g. "Join the party". */
  confirmLabel: string;
  /** The person passed the question and chose to go on. */
  onConfirm: () => void;
  /** The person backed out or was refused. */
  onClose: () => void;
}

interface DateSelectProps {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  options: readonly { value: number; label: string }[];
}

/** One half of the date. A native select opens the phone's own picker. */
function DateSelect({ id, label, value, onChange, options }: DateSelectProps) {
  return (
    <FormControl fullWidth variant="standard">
      <InputLabel htmlFor={id} shrink>
        {label}
      </InputLabel>
      <NativeSelect id={id} value={value} onChange={(event) => onChange(event.target.value)} sx={{ minHeight: 48, fontSize: 18 }}>
        <option value="" disabled />
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </NativeSelect>
    </FormControl>
  );
}

/** Mount it to open it: every opening starts from an empty question. */
export function AgeCheckDialog({ confirmLabel, onConfirm, onClose }: AgeCheckDialogProps) {
  const [step, setStep] = useState<'ask' | 'refused' | 'warn'>(() => (isAgeCheckLocked() ? 'refused' : 'ask'));
  const [month, setMonth] = useState('');
  const [year, setYear] = useState('');

  const answer = () => {
    if (isAdult(Number(year), Number(month), new Date())) {
      setStep('warn');
      return;
    }
    lockAgeCheck();
    setStep('refused');
  };

  return (
    <Dialog open onClose={onClose} maxWidth="xs" fullWidth aria-labelledby="age-check-title">
      {step === 'ask' && (
        <>
          <DialogTitle id="age-check-title">When were you born?</DialogTitle>
          <DialogContent>
            <Typography sx={{ mb: 5 }}>We use this once and never save it.</Typography>
            <Stack direction="row" spacing={4}>
              <DateSelect
                id="birth-month"
                label="Month"
                value={month}
                onChange={setMonth}
                options={MONTHS.map((name, index) => ({ value: index + 1, label: name }))}
              />
              <DateSelect
                id="birth-year"
                label="Year"
                value={year}
                onChange={setYear}
                options={birthYears(new Date()).map((option) => ({ value: option, label: String(option) }))}
              />
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 6, pb: 6 }}>
            <Button variant="contained" fullWidth disabled={month === '' || year === ''} onClick={answer}>
              Continue
            </Button>
          </DialogActions>
        </>
      )}

      {step === 'refused' && (
        <>
          <DialogTitle id="age-check-title">This one is for grown-ups</DialogTitle>
          <DialogContent>
            <Typography>Ask for a family game instead. There are plenty of silly stories there!</Typography>
          </DialogContent>
          <DialogActions sx={{ px: 6, pb: 6 }}>
            <Button variant="contained" fullWidth onClick={onClose}>
              OK
            </Button>
          </DialogActions>
        </>
      )}

      {step === 'warn' && (
        <>
          <DialogTitle id="age-check-title">Party room: adults only</DialogTitle>
          <DialogContent>
            <Typography>
              Expect innuendo and mild swearing, in the stories and from your friends. Keep the screen away from kids.
            </Typography>
          </DialogContent>
          <DialogActions sx={{ px: 6, pb: 6, flexDirection: 'column', gap: 2, '& > :not(style) ~ :not(style)': { ml: 0 } }}>
            <Button variant="contained" fullWidth onClick={onConfirm}>
              {confirmLabel}
            </Button>
            <Button variant="text" fullWidth onClick={onClose}>
              No thanks
            </Button>
          </DialogActions>
        </>
      )}
    </Dialog>
  );
}
