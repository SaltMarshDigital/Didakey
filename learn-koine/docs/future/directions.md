# Product direction

## Account-based learning progress

**Status:** Agreed goal; partly built. Tracked as workstream A in the [master plan](../../../PLAN.md).

DidaKey should eventually support a learner account with sign-in and registration, a learner profile, and progress that stays associated with that learner's account. This would let learners return to their study activity across sessions without relying only on progress stored in one browser.

This direction supports the app's purpose by making ongoing vocabulary and parsing practice easier to continue over time.

### One account, every frontend

**Status:** Agreed requirement.

An account must hold the same state no matter which frontend reaches it: the website, the native iOS and Android apps, or a learner's AI agent. Anything that matters to the learner (progress, scores, study settings) is stored with the account behind the API, not only in one client.

### Passkey sign-in

**Status:** Agreed goal; not started. Tracked as A7 in the [master plan](../../../PLAN.md).

Learners should be able to sign in with a passkey, on the web and in the native apps. Whether passkeys sit alongside passwords or replace them for new accounts, and how recovery works, are not decided.

## Current state

Production (didakey.net) runs in guest mode, with progress and preferences stored in browser local storage. The staging site runs the full stack: sign-in, registration and verse high scores are stored in PostgreSQL. Vocabulary progress, resume location and verb settings are still stored only in the browser. Status of each piece is tracked in the [master plan](../../../PLAN.md). See the [App map](../app-map.md) for the code paths.

## Move learning content to data storage

**Status:** Agreed direction and the next workstream. The main decisions (database as source of truth, guests served by the API, grammar reference data included, versioned responses for caching) are recorded under workstream C in the [master plan](../../../PLAN.md); the schema itself is not yet designed.

The app should become more data driven so updates to learning content do not require a code release.

### Verse text

Move New Testament verses into the database and away from the large Greek text file bundled with the frontend. Each verse should be represented as a database entry with:

- a unique record ID;
- a verse number code;
- the verse number;
- the book;
- the verse text.

This should make verse content easier to maintain and update independently from application code. The exact field names, relationships, text encoding, and import process remain to be designed.

### Vocabulary and grammar

Store vocabulary and grammar content in the database as well. Definitions and spelling corrections should be maintainable as data changes without requiring a frontend code release. The content model and editing workflow have not yet been decided.

## MCP access for learners' AI agents

**Status:** Agreed long-term goal, and the largest one. Tracked as workstream M in the [master plan](../../../PLAN.md).

Offer DidaKey through the Model Context Protocol so students can connect their own AI harness and interact with the system: quizzes, tests, study work and their own progress. This depends on content being served by the API and on progress living in the account.

Not decided: the exact tools, whether agents record progress from the start, how answers are checked so an agent cannot mark its own work, and usage limits or pricing.

## Native iOS and Android apps

**Status:** Agreed goal; approach not chosen. Tracked as workstream N in the [master plan](../../../PLAN.md).

DidaKey should be available as installable apps on the App Store and Google Play, sharing accounts and progress with the website.

## Settings as data

**Status:** Question to investigate.

Consider whether user settings, shared application settings, or both should use a data-driven storage solution. The right scope and storage location are open questions; settings should not be moved until the kinds of settings, ownership, and expected behavior are understood.

## Not decided yet

For account support, this direction does not define profile fields, which kinds of progress will sync, account recovery, or the production hosting setup. For content storage, it does not define the database schema, source import or editing process, change review, or behavior when the service is unavailable. For settings, it does not decide which settings belong to an account, stay in the browser, or apply globally. These details need product and technical decisions before implementation is planned.

## Related guides

- [Product purpose](../product-purpose.md)
- [App map](../app-map.md)
- [Future planning index](README.md)
