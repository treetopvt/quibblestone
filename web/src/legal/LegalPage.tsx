// ----------------------------------------------------------------------------
//  LegalPage - renders one legal document (/privacy or /terms) from legalContent.ts.
//
//  Plain, readable text on the shared page shell. While LEGAL_IS_DRAFT is true a notice
//  at the top says the document is not final, so nobody can mistake it for one.
//
//  `children` is an optional slot after the text: /privacy puts the analytics switch
//  there, next to the words that promise it.
// ----------------------------------------------------------------------------

import { useEffect, type ReactNode } from 'react';
import { Alert, Box, Stack, Typography } from '@mui/material';
import { AppBar } from '../components';
import { LEGAL_IS_DRAFT, type LegalDocument, type LegalSection } from './legalContent';

export interface LegalPageProps {
  document: LegalDocument;
  onBack: () => void;
  children?: ReactNode;
}

function Section({ heading, paragraphs, bullets }: LegalSection) {
  return (
    <Box component="section">
      <Typography component="h2" sx={{ fontWeight: 800, fontSize: 17, color: 'text.primary', mb: 1 }}>
        {heading}
      </Typography>
      {paragraphs?.map((text) => (
        <Typography key={text} variant="body2" sx={{ mb: 1 }}>
          {text}
        </Typography>
      ))}
      {bullets && (
        <Box component="ul" sx={{ m: 0, pl: 5 }}>
          {bullets.map((text) => (
            <Typography key={text} component="li" variant="body2" sx={{ mb: 1 }}>
              {text}
            </Typography>
          ))}
        </Box>
      )}
    </Box>
  );
}

export function LegalPage({ document, onBack, children }: LegalPageProps) {
  // Opened from a link low on another page, so start at the top, not where that page was.
  // Braces matter: an effect may only return a cleanup function, never scrollTo's own result.
  useEffect(() => {
    window.scrollTo(0, 0);
  }, []);

  return (
    <Box sx={{ position: 'relative', minHeight: '100dvh', maxWidth: 640, mx: 'auto' }}>
      <AppBar title={document.title} leftAction={{ icon: 'arrow-left', label: 'Back to home', onClick: onBack }} />
      <Stack spacing={4} sx={{ px: 5.5, pt: 3, pb: 6 }}>
        {LEGAL_IS_DRAFT && (
          <Alert severity="warning" icon={false}>
            Draft. A lawyer has not reviewed this yet, and the parts in [brackets] are not filled in.
          </Alert>
        )}
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          Last updated: {document.updated}
        </Typography>
        {document.sections.map((section) => (
          <Section key={section.heading} {...section} />
        ))}
        {children}
      </Stack>
    </Box>
  );
}
