# Evolution TEST 31

- Adaptive short dialogs, scan results, notification bell and release notes; retain scrolling for genuine overflow, long pages, small screens and DPI. No blanket disabling.
- Shared product navigation clears only obstructing filters; smoothly scrolls to selected product and highlights it.
- Clear vector settings glyph, compact status and software section.
- Five-minute remote catalog refresh while idle and at startup, including independent official remix catalog. Initial remix baseline avoids alerting existing packs on first startup; later IDs/hashes yield stable notification identities. Click opens the exact remix.
- Optional extras array in evolution-content.json: id, category (preset/sample/template), version, title[5], description[5], url (official HUB GitHub release ZIP), bytes, sha256. Increase revision when editing the feed. Download is size/hash verified, saved by user; no execution or automatic installation.
- No actual new content or public release published during this test. Production feed channel still requires release configuration.

CI uses an isolated in-memory revision/preset/remix fixture to verify validation and stable notification identity without publishing dummy content. Live publication and on-screen verification remain separate acceptance checks.
