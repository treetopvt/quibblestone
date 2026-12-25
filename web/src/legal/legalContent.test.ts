// ----------------------------------------------------------------------------
//  legalContent.test.ts - stops an unfinished legal document from losing its draft
//  notice: LEGAL_IS_DRAFT may only become false once every [BRACKET] is filled in.
// ----------------------------------------------------------------------------

import { describe, expect, it } from 'vitest';
import { LEGAL_IS_DRAFT, PRIVACY_POLICY, TERMS_OF_USE } from './legalContent';

describe('legal documents', () => {
  it.each([PRIVACY_POLICY, TERMS_OF_USE])('$title keeps its draft notice while it has blanks', (document) => {
    const hasBlanks = /\[[A-Z]/.test(JSON.stringify(document));
    expect(LEGAL_IS_DRAFT || !hasBlanks).toBe(true);
  });

  it.each([PRIVACY_POLICY, TERMS_OF_USE])('$title has something under every heading', (document) => {
    for (const section of document.sections) {
      expect((section.paragraphs?.length ?? 0) + (section.bullets?.length ?? 0)).toBeGreaterThan(0);
    }
  });
});
