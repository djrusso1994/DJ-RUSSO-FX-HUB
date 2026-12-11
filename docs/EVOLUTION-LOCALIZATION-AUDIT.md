# Evolution localization and release content audit

Scope: v0.9.0 development channel (TEST 28). Public Winter Update is unchanged.

- Supported locale order: EN, IT, ES, FR, DE. Analyzer now receives the selected HUB locale.
- 54 manual translation blocks (319 rows) matched the generated HTML source section counts. The CI validator repeats this structural check; semantic accuracy and visual review still require manual testing.
- Analyzer: 133 unique existing bilingual messages expanded to five languages; 14 launcher messages localized. Report summary and live status controls use the same locale. Windows-native dialogs and raw telemetry field names may retain system language or technical English.
- Release notes: removed generic per-package modular migration entries and obsolete build-specific announcements. Consolidated implemented HUB changes and documented Vocal Remover X features. Actual package update notifications still depend on version comparison. Do not invent feature changes for an unchanged binary.
- The current content feed and package delivery are still isolated to the development channel. Before a public release, validate the public catalog, package availability, verified release dates and changelogs, and the absence of development labels.
- Runtime review remaining: change through all five languages, open every HUB section, notification popup, guide and generated HTML manual, confirm layout, controls and localized errors. Run Analyzer automatic/manual workflow and review the exported report. Do not claim a visual or complete semantic pass from static checks.

Next project after HUB stabilization: METER X, preserving measurement behavior and user settings while adopting the established shared visual system (Liquid Glass, Particular, vector icons and performance profiles).
