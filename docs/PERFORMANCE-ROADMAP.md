# Performance pass after seasonal graphics approval

TEST 17 preserves Christmas snow and reduces other seasonal overlay opacity by 22%. Seasonal arrow/hand cursors are native, generated on demand on the background dispatcher, cached by season/type/DPI, with normal cursor fallback. No global pointer override. Native child HWNDs (e.g. embedded browser) retain their own cursors.

Next pass: establish measurements before changing visual quality. Compare the Titan, Geekom IT12 and older fourth-generation i5 test PC in Balanced and Ultra. Keep the approved visual features.

- TEST-only performance diagnostics: dispatcher latency, actual rendering callback intervals (not claimed hardware FPS), frame-time percentiles, process CPU/RAM, popup creation/report/first-render timing. Sampling must be bounded and stop when closed.
- Audit popup construction and deferred content loading, including Extras, Settings, Diagnostics, VST detection, exit, and social players.
- Audit LiquidHover, ClickParticles, glass blur, waveform and seasonal animation scheduling; reuse frozen resources, skip inactive surfaces, avoid per-frame allocations and layout invalidations.
- Audit resize, high DPI and 4K rendering, scroll and selection motion. Keep native input responsive.
- Audit filesystem/network operations for blocking UI-thread work, use cancellation and safe asynchronous work as appropriate.
- Audit event subscriptions, timers, WebView2 lifetime, cached images, and modal close cleanup for retained resources.
- Compare before/after on the same hardware and settings. Do not equate render callback FPS with display FPS or promise zero lag without runtime validation.
- Remove preview/benchmark tools and TEST labels from the public build as specified in RELEASE-CHECKLIST.md.
