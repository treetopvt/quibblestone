// ----------------------------------------------------------------------------
//  AnalyticsChoice - the switch on /privacy that turns analytics on or off for this
//  device after the one-time banner is gone (analytics/01, AC-05).
//
//  Renders nothing when no analytics is configured, because there is nothing to choose.
//  Turning it off reloads the page (see setAnalyticsConsent) so recording stops at once.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { FormControlLabel, Switch } from '@mui/material';
import { analyticsConfigured, setAnalyticsConsent } from '../telemetry/analytics';
import { effectiveConsent, loadConsent } from '../telemetry/consent';

export function AnalyticsChoice() {
  const [allowed, setAllowed] = useState(() => effectiveConsent(loadConsent()) === 'granted');

  if (!analyticsConfigured) {
    return null;
  }

  const handleChange = (next: boolean) => {
    setAllowed(next);
    setAnalyticsConsent(next);
  };

  return (
    <FormControlLabel
      control={<Switch checked={allowed} onChange={(_event, next) => handleChange(next)} />}
      label="Allow Google Analytics and Microsoft Clarity on this device"
    />
  );
}
