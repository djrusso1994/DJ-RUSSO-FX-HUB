# FX HUB release checklist

Apply this checklist to every HUB release. Do not publish a stable release until the tested build and owner approval are confirmed.

1. Update the HUB project/assembly and installer versions. Keep the existing binaries and DSP unchanged unless a tool update was explicitly approved.
2. Verify the bundled packages and SHA-256 metadata in `plugin-updates.json`. Count unique catalog effect IDs with verified bundled download metadata against the total entries in `plugins.json`. FX SHELL counts as three effects; METER X counts as one standalone tool. Do not count planned tools or double-count packages.
3. Refresh `README.md`: current HUB version, current release summary, available tools and percentage (one decimal), individual pinned downloads and feature descriptions. Keep the README focused on end users and the current stable release; older release details belong in CHANGELOG.txt, compilation instructions in BUILD.md. Identify screenshot versions honestly.
4. Update `Assets/release-badge.svg` and `Assets/suite-progress.svg` with the new release version, verified counts, percentage, accessibility labels and bar width (328 × available / total). Preserve the approved vector artwork and Neon Ghost palette.
5. Copy both updated SVG files to `docs/badges/v<VERSION>/`. Point the README image references to those new relative paths. Do not reuse the previous release image URL: versioned paths prevent old cached graphics from appearing. Keep visible plain-text current version/count/percentage next to the SVGs as a fallback.
6. Update the single cumulative `CHANGELOG.txt`; distinguish release candidates from verified stable releases. Do not claim tests that were not performed.
7. Before publishing, verify that README, both canonical SVGs, both versioned copies, project/installer versions and package catalog agree. After publishing, check the latest GitHub Release tag and installer asset and reopen the README and SVGs on main. If an image still looks stale, verify its exact versioned URL and refresh the browser.

Documentation-only corrections should not require a new software release. Keep all existing official download links and original artwork unless an update is needed.

## Mandatory Evolution architecture — all products, present and future

- Applies to the entire 30-entry product catalog, including planned products, and every future VST3, standalone or portable application. Planned products remain non-installable until their verified packages are ready. FX SHELL is one package with three effect aliases until an approved compatible migration changes that.
- At every normal HUB startup, fetch and validate the remote catalog asynchronously with a bounded timeout and last-known-good/offline fallback. Compare installed product/component versions against verified available versions, show update badges and notifications, and let the user install updates independently. Never force silent installation or require a new HUB binary for a compatible product/content update.
- Use one shared package engine and remote versioned manifests with SHA-256, sizes, safe paths and independent GitHub release assets. Reuse unchanged verified components, support pause/resume/cancel, open destination, staged installation, backup and rollback. Preserve VST class/parameter IDs, DAW project state and personal files. No product-specific hardcoded version gates for compatible future releases.
- Product cards, scanning, diagnostics, version manager, guides, artwork and notifications must follow the same catalog; content (themes, wallpapers, presets, remix packs, manuals) is independently updateable too. Use the existing unified Neon Ghost UI and all five HUB languages.
- HUB updates are separate and only required for changes to HUB functionality or incompatible package schema. Test and stable channels remain isolated; do not overwrite stable files or publish stable builds without owner approval.
- Acceptance: publish and install a new compatible product/version by changing only package assets and catalog metadata, using the same installed HUB; prove startup discovery, update, integrity, cancellation/resume and rollback. Do not mark the architecture complete before real Windows/DAW validation.
