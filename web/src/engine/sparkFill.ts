// ----------------------------------------------------------------------------
//  sparkFill.ts - picks one curated spark word per blank (group-play/06).
//
//  When the host skips an idle player, the blanks that player owed are filled with
//  the template's OWN spark words so the tale still reads as a whole sentence. The
//  server holds no template prose (see api/src/Content/TemplateCatalog.cs), so the
//  host's client picks the words here and the server vets them like any other text.
//
//  Pure: no React, no hub. `random` is injectable so the choice is testable.
// ----------------------------------------------------------------------------

import { getBlanks, type Template } from './template';

/**
 * Returns one spark word per blank, in blank order. Avoids repeating a word while
 * the blank still has an unused one, since two blanks often share the same sparks.
 */
export function pickSparkWords(template: Template, random: () => number = Math.random): string[] {
  const used = new Set<string>();
  return getBlanks(template).map((blank) => {
    const unused = blank.sparkWords.filter((word) => !used.has(word));
    const choices = unused.length > 0 ? unused : blank.sparkWords;
    const word = choices[Math.floor(random() * choices.length)] ?? '';
    used.add(word);
    return word;
  });
}
