// ----------------------------------------------------------------------------
//  fonts.ts - the two brand fonts, bundled and served from our own site.
//
//  Fredoka is for headings and buttons, Nunito for everything else (theme.ts refers to
//  them by these family names). They used to load from Google Fonts, which sent every
//  visitor's internet address to Google. Do not add a font <link> back to the HTML.
//
//  Imported once by each entry point (main.tsx and admin/main.tsx). Each file covers
//  several alphabets, and the browser downloads only the ones a page actually uses.
// ----------------------------------------------------------------------------

import '@fontsource/fredoka/500.css';
import '@fontsource/fredoka/600.css';
import '@fontsource/fredoka/700.css';
import '@fontsource/nunito/400.css';
import '@fontsource/nunito/600.css';
import '@fontsource/nunito/600-italic.css';
import '@fontsource/nunito/700.css';
import '@fontsource/nunito/800.css';
