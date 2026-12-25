// ----------------------------------------------------------------------------
//  DeleteAccountSection - the "Delete my account" control at the bottom of the
//  signed-in Account page (accounts-identity/11).
//
//  A quiet text button opens a dialog that says plainly what goes, what does not, and
//  that it cannot be undone. The final button stays disabled until the holder types the
//  account's email. The server checks the same thing; this is only the friendly half.
//
//  Lives beside the other signed-in sections because that is where the credential is in
//  scope, so an anonymous player can never reach it.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import {
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { deleteAccount, type DeleteAccountOutcome } from './deleteAccountClient';

export interface DeleteAccountSectionProps {
  /** The signed-in session credential. */
  credential: string;
  /** The signed-in account's email, which the holder must type to confirm. */
  email: string;
  /** Called once the server confirms everything is gone. */
  onDeleted: () => void;
}

const FAILURE_MESSAGES: Record<Exclude<DeleteAccountOutcome, 'deleted'>, string> = {
  'signed-out': 'Your sign-in expired. Sign in again, then delete your account.',
  'email-mismatch': 'That email does not match this account.',
  failed: 'We could not finish deleting your account. Please try again in a moment.',
};

export function DeleteAccountSection({ credential, email, onDeleted }: DeleteAccountSectionProps) {
  const [open, setOpen] = useState(false);
  const [typedEmail, setTypedEmail] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const confirmed = typedEmail.trim().toLowerCase() === email.trim().toLowerCase();

  const handleClose = () => {
    if (busy) return;
    setOpen(false);
    setTypedEmail('');
    setError(null);
  };

  const handleDelete = async () => {
    setBusy(true);
    setError(null);
    const outcome = await deleteAccount(credential, typedEmail);
    setBusy(false);
    if (outcome === 'deleted') {
      onDeleted();
    } else {
      setError(FAILURE_MESSAGES[outcome]);
    }
  };

  return (
    <>
      <Button
        variant="text"
        color="error"
        onClick={() => setOpen(true)}
        startIcon={<FontAwesomeIcon icon="trash" style={{ width: 14, height: 14 }} />}
        sx={{ minHeight: 48, fontWeight: 800, fontSize: 13 }}
      >
        Delete my account
      </Button>

      <Dialog open={open} onClose={handleClose} aria-labelledby="delete-account-title" fullWidth maxWidth="xs">
        <DialogTitle id="delete-account-title">Delete your account?</DialogTitle>
        <DialogContent>
          <Stack spacing={3}>
            <Typography variant="body2">
              This permanently deletes your email, your cloud gallery, the keepsakes you claimed, your saved
              players, and your linked devices. It cannot be undone.
            </Typography>
            <Typography variant="body2">
              A subscription ends right away, and anything you bought is lost. Deleting does not refund past
              payments.
            </Typography>
            <Typography variant="body2">
              Tales saved on a phone or tablet stay there until you remove them, and links you already shared
              keep working.
            </Typography>
            <TextField
              label="Type your email to confirm"
              helperText={email}
              value={typedEmail}
              onChange={(event) => setTypedEmail(event.target.value)}
              autoComplete="off"
              inputMode="email"
              fullWidth
              disabled={busy}
              sx={{ pt: 2 }}
            />
            {error && (
              <Typography role="alert" variant="body2" sx={{ color: 'error.main', fontWeight: 700 }}>
                {error}
              </Typography>
            )}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button variant="text" onClick={handleClose} disabled={busy} sx={{ fontSize: 15 }}>
            Keep my account
          </Button>
          <Button
            variant="text"
            color="error"
            onClick={() => void handleDelete()}
            disabled={!confirmed || busy}
            sx={{ fontSize: 15 }}
          >
            {busy ? 'Deleting...' : 'Delete forever'}
          </Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
