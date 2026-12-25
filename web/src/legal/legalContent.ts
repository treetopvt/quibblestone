// ----------------------------------------------------------------------------
//  legalContent.ts - the DRAFT privacy policy and terms of use, as data.
//
//  *** DRAFT. NOT LEGAL ADVICE. A LAWYER MUST REVIEW BOTH BEFORE PUBLIC LAUNCH. ***
//  Square brackets mark facts only the owner or the lawyer can supply. The page shows
//  a draft notice for as long as LEGAL_IS_DRAFT is true; a test fails if that flag is
//  turned off while any bracket is still here.
//
//  WHY DATA AND NOT JSX: the lawyer's edits are then plain text changes, and one page
//  component (LegalPage.tsx) renders both documents.
//
//  KEEP IT TRUE: the privacy policy describes what the code does. If you change what is
//  collected, how long it is kept, or who receives it, change it here in the same pull
//  request. Where each claim comes from:
//    - public link life: PublishedTalesController.TaleTtlDays (30 days)
//    - play and thumbs records: TableStorageTelemetrySink.RetentionDays (12 months)
//    - saved stories: gallery/keepTale.ts (device first) and vault/onlineSaving.ts (the choice)
//    - online keepsakes: VaultTale.TtlDays (90 days) and RestoreWindowDays (30 days)
//    - sign-in and device links: PurchaserCredentialService, FamilyDeviceLinkService
//    - usage records: ITelemetrySink, UsageTelemetry, infra/main.bicep (30-day logs)
//    - analytics: web/src/telemetry/analytics.ts
//    - daily totals of game steps: api/src/StepCounts (analytics/02)
//    - deletion: AccountDeletionService (accounts-identity/11)
// ----------------------------------------------------------------------------

/** True until a lawyer has approved both documents. Drives the on-page notice. */
export const LEGAL_IS_DRAFT = true;

/** One titled part of a legal document: paragraphs, then an optional bullet list. */
export interface LegalSection {
  heading: string;
  paragraphs?: readonly string[];
  bullets?: readonly string[];
}

export interface LegalDocument {
  title: string;
  updated: string;
  sections: readonly LegalSection[];
}

const CONTACT = '[LEGAL NAME], [POSTAL ADDRESS], [PHONE], [PRIVACY EMAIL]';

export const PRIVACY_POLICY: LegalDocument = {
  title: 'Privacy',
  updated: '[EFFECTIVE DATE]',
  sections: [
    {
      heading: 'The short version',
      bullets: [
        'You can play without an account, an email, or a real name.',
        'We show no ads and we do not sell personal information.',
        'Google Analytics and Microsoft Clarity stay off unless someone allows them on this device.',
        'Saved stories stay on the device, unless a grown-up chooses to save them online.',
        'A grown-up can delete a family account at any time, from the Account page.',
      ],
    },
    {
      heading: 'Who we are',
      paragraphs: [`QuibbleStone is run by ${CONTACT}. Contact us with any question about a child\'s information.`],
    },
    {
      heading: 'What we collect when someone plays',
      bullets: [
        'The nickname and Guardian a player picks. Please use a made-up name.',
        'The words a player types, and the story they make. Everyone in the same game can see them.',
        'Reactions, and thumbs up or down on a story.',
        'Tapping "Save image" keeps the story on that device. We receive a copy, with its words and nicknames, only if a signed-in grown-up has turned on online saving there.',
        'Random ids that we create for a device. They let us bring back tales saved online, reconnect to a game, limit misuse, and count roughly how many devices play. They are not linked to a name.',
        'Basic usage facts, such as which game mode was played and for how long, and error reports. These leave out nicknames, typed words, and internet addresses.',
        'Daily totals of how many invites were opened, how many games got to each step, and why joins were turned away. These are only numbers and are not linked to a player, a game, or a device.',
        'An internet address, which our servers need in order to answer a device and to limit misuse.',
      ],
    },
    {
      heading: 'What we collect from a grown-up with an account',
      bullets: [
        'An email address, used to send sign-in links.',
        'Saved players (a nickname and a Guardian), linked devices, and stories saved to the account.',
        'What was bought. Stripe takes the payment. We never see a full card number.',
        'If someone sends a game invite by email, we use that address once to send it, and we do not keep it.',
      ],
    },
    {
      heading: 'How we use it',
      paragraphs: [
        'We use it to run the game, save and share stories when asked, keep the game safe, fix problems, and learn which stories people enjoy. We do not use it to advertise or to build a profile of a child.',
      ],
    },
    {
      heading: 'What other people can see',
      paragraphs: [
        'Players in a game see each other\'s nicknames, words, and reactions. If a player makes a public link to a story, anyone with the link can read the story and the nicknames on it. A word filter blocks many unsuitable words, phone numbers, and addresses, but no filter catches everything.',
      ],
    },
    {
      heading: 'Who helps us run the game',
      bullets: [
        'Microsoft Azure hosts the game, stores its data, and sends its email.',
        'Microsoft Azure OpenAI makes some word suggestions. We send it the kind of word needed and recent suggestions, not nicknames.',
        'When story awards are turned on, the words players typed are also sent to Microsoft Azure OpenAI to pick the winners. Nicknames are not sent.',
        'Stripe handles payments.',
        'Google Analytics and Microsoft Clarity, only on a device where someone has allowed them. Clarity records taps and movement on the page, with text hidden.',
      ],
    },
    {
      heading: 'How long we keep it',
      bullets: [
        'A game room: until the game ends or everyone leaves.',
        'A public story link: 30 days.',
        'A story saved only on a device: until its browser data is cleared, or 100 newer stories have been saved there. We cannot get it back if the device is lost.',
        'A story saved online to a family account: until the account is deleted.',
        'A story that was saved online from a device before online saving became a choice: 90 days, unless a family account claims it.',
        'A story you delete from a claimed collection: up to 30 more days, so it can be restored.',
        'A family account and what is in it: until it is deleted.',
        'Usage and error logs: 30 days.',
        'Which stories were played, and thumbs up or down: 12 months.',
        'Daily totals of game steps: no limit, because they hold nothing about any person.',
        'Payment records: as long as tax and accounting law requires.',
      ],
    },
    {
      heading: 'Children and parents',
      paragraphs: [
        '[LAWYER TO COMPLETE: whether QuibbleStone is directed to children under 13 or to a mixed audience, how a parent gives verifiable consent, and what is collected before that consent.]',
        'A parent can ask us to show, correct, or delete what we hold about their child, and can refuse any further collection. We may ask a question or two to find the right records, because most play is anonymous.',
      ],
    },
    {
      heading: 'Your choices',
      bullets: [
        'Turn analytics on or off at the bottom of this page.',
        'Delete a family account from the Account page. That also ends any subscription.',
        'Turn online saving off at any time on the "Tales we\'ve carved" page. Stories already online stay until the account is deleted.',
        'Clear this site\'s data in the browser to remove stories saved on a device.',
        '[LAWYER TO COMPLETE: rights under state law and, if offered there, under UK and EU law.]',
      ],
    },
    {
      heading: 'Changes',
      paragraphs: [
        'If we change this policy we will update the date at the top. If a change matters to a child\'s information, we will ask a parent first where the law requires it.',
      ],
    },
  ],
};

export const TERMS_OF_USE: LegalDocument = {
  title: 'Terms',
  updated: '[EFFECTIVE DATE]',
  sections: [
    {
      heading: 'Who these terms are with',
      paragraphs: [
        `These terms are between you and ${CONTACT}. By playing you agree to them. If you are under 18, a parent or guardian must agree for you.`,
      ],
    },
    {
      heading: 'Playing nicely',
      bullets: [
        'Use a made-up nickname, and keep real names, addresses, and phone numbers out of the game.',
        'Do not use the game to bully, threaten, or upset anyone.',
        'Do not try to get around the safety filter, break the game, or use someone else\'s account.',
      ],
    },
    {
      heading: 'Your stories',
      paragraphs: [
        'The words you type are yours. You let us store and show them so that the game, saved tales, and links you share can work. We may take down a shared story that breaks these terms or that someone reports.',
      ],
    },
    {
      heading: 'Our game',
      paragraphs: [
        'QuibbleStone, its characters, and its story templates belong to us. You may share the stories you make for personal, non-commercial fun.',
      ],
    },
    {
      heading: 'Purchases',
      paragraphs: [
        'Only an adult may buy. The price and what you get are shown before you pay. A subscription renews until you cancel it, and canceling stops the next payment.',
        '[OWNER AND LAWYER TO COMPLETE: refund policy, trial terms, and renewal notices.]',
      ],
    },
    {
      heading: 'Computer-made words',
      paragraphs: [
        'Some suggestions are made by artificial intelligence. We filter them, but they can still be odd or wrong.',
      ],
    },
    {
      heading: 'Ending an account',
      paragraphs: [
        'You can delete your account at any time from the Account page. We may close an account that breaks these terms.',
      ],
    },
    {
      heading: 'The legal bits',
      paragraphs: [
        '[LAWYER TO COMPLETE: warranty disclaimer, limit of liability, governing law, and how disputes are settled.]',
      ],
    },
  ],
};
