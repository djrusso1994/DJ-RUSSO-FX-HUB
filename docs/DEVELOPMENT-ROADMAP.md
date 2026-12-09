# DJ RUSSO FX HUB — Development roadmap

**Planning baseline:** 6 December 2026  
**Current stable:** v0.8.49 — Winter Update (released 5 December 2026)  
**Next development branch:** `develop/v0.8.50-content-manager`

**Operational checklist:** [Implementation backlog and test register](IMPLEMENTATION-BACKLOG.md). Read this checklist at the start of each development session and update it after each implementation and validation.

## 1. Stable release policy

Keep v0.8.49 Winter Update as the public stable release until approximately 2 January 2027, subject to explicit developer approval and successful validation of the successor. This is the target review date, not a guaranteed release date. Develop and test the Content Manager and as many new independent audio tools as can be safely completed in parallel; include only verified and approved products, without requiring the full 15/20/30-tool milestone. Keep unfinished products on development branches and deliver compatible products later via the catalog.

- `main` and the v0.8.49 release remain the stable baseline; documentation-only updates are allowed.
- Develop and validate the next HUB on the separate development branch, with separate test builds and artifacts. Do not publish a stable release or notify stable users of a test build.
- Do not merge development code into main until Windows tests pass and the developer explicitly approves publication.
- Preserve the approved Neon Ghost interface, responsiveness, seasonal effects and existing user settings. Avoid unrelated rendering changes.
- A critical security or data-loss fix may justify an exceptional stable update, after review and approval.
- Keep the tested installer and source backup available for rollback.

## 2. Content Manager — independent delivery

The current stable HUB is not yet a general remote content manager. Implement the necessary client support in the next development version; only after that client is released can compatible content be updated independently. Do not promise this feature to existing v0.8.49 installations.

| Content | Planned delivery |
|---|---|
| FL Studio themes | Versioned catalog, previews, install/update individually, protect custom themes |
| Wallpapers | Remote collection, previews, resolution and size metadata, save individually |
| Manuals | Versioned HTML/PDF resources by product and supported language |
| Remix Packs | Extend the existing remote catalog; retain license, verified ZIP extraction and preview support |
| Existing plugins | Independent package version, changelog, checksum, compatibility and install/update confirmation |
| Presets and expansions | Optional versioned libraries, including future SYNTH X expansions |
| News | Lightweight remote announcements without rebuilding the HUB |

Use a versioned HTTPS catalog on official GitHub infrastructure, with explicit content types, stable IDs, versions, minimum compatible HUB version, asset URLs, byte sizes, SHA-256, languages, previews and release notes where applicable. Separate stable and development catalogs; pin or authenticate release metadata and cache the last validated catalog. Reject incompatible schemas and packages; keep offline access to already installed content.

For plugin updates: show installed and available versions, explain changes, obtain user confirmation, close the DAW before replacement, stage and verify the download, back up the previous binary, replace safely, verify installation and support rollback. Preserve VST3 class IDs, parameter IDs, automation, preset/project compatibility and user files. Maintain the existing FX SHELL module unchanged unless explicitly approved; new plugins are separate packages. Never execute arbitrary catalog scripts. Validate extraction paths and avoid overwriting unrelated files.

New product registration via a remote catalog is a future goal for supported product types, not a guarantee that every new engine, dependency or feature can be installed without client changes. HUB updates remain necessary for new application features, incompatible schemas, security fixes or new runtime capabilities.

### Validation

- Test on the development channel without exposing test packages to stable users.
- Verify old catalogs, offline behavior, interrupted downloads, corrupt files, insufficient disk space, rollback, duplicate installs and custom theme preservation.
- Test FL Studio projects, parameters and presets before and after each existing plugin update.
- Check responsive rendering on the developer's lower-powered Windows systems and all five HUB languages.
- Publish catalog changes independently only after the new client and package format are approved.

## 3. Audio tools — milestones 15, 20 and 30

Current suite: 13 available audio tools; 11 installable packages. The original 15-tool milestone remains distinct from the professional expansion to 20 and the approved long-term target of 30.

| Order | Tool | Planned scope |
|---|---|---|
| 14 | VOCAL REMOVER X | Local AI stem separation, vocal/instrumental export, CPU/GPU options; verify model license and standalone/VST3 feasibility |
| 15 | SYNTH X | Efficient independent instrument engine, preset browser and expansion libraries |
| 16 | LIMITER X | True peak limiting, lookahead and loudness monitoring |
| 17 | DE-ESSER X | Frequency-selective vocal sibilance reduction |
| 18 | CLIPPER X | Soft/hard clipping, oversampling and peak control |
| 19 | MULTIBAND X | Multiband dynamics and adjustable crossovers |
| 20 | MODULATION X | Chorus, flanger, phaser, tremolo and vibrato |

Start with VOCAL REMOVER X, then SYNTH X. Prioritize LIMITER X and CLIPPER X during the expansion where practical. The order and specifications of future tools may evolve after testing. No unreleased plugin is presented as downloadable.

### Long-term expansion — 30 tools

| Catalog ID | Tool | Planned scope |
|---|---|---|
| 21 | DENOISE X | Restauro audio — see operational checklist |
| 22 | GATE X | Dinamica — see operational checklist |
| 23 | GLITCH X | Effetti creativi — see operational checklist |
| 24 | KICK X | Strumento EDM — see operational checklist |
| 25 | FILTER X | Effetti creativi — see operational checklist |
| 26 | EXCITER X | Mix/mastering — see operational checklist |
| 27 | SAMPLER X | Strumento — see operational checklist |
| 28 | MORPH X | Sound design — see operational checklist |
| 29 | REFERENCE X | Analisi mix — see operational checklist |
| 30 | VOCAL CHAIN X | Trattamento vocale — see operational checklist |

The additional ten tools are approved future projects, not a requirement for v0.8.50. Suggested priorities: KICK X and GLITCH X, followed by VOCAL CHAIN X, DENOISE X and SAMPLER X; reassess scope and overlap as development progresses. See the [operational checklist](IMPLEMENTATION-BACKLOG.md) for individual specifications.

Release the next HUB once its Content Manager and included products pass validation and receive explicit approval. Do not delay the HUB merely to complete the entire suite. Subsequently deliver compatible new products and updates independently through the verified catalog, when client support permits; incompatible functionality still needs a client update. Keep 15 and 20 as intermediate milestones; use 30 as the main public suite-progress target for the Evolution Update. Display all 30 approved products in its catalog, with unreleased products explicitly marked Coming soon and no installation/download actions. Count only released tools (13/30 = 43.3% at the planning baseline).

## 4. Release gates

Develop the plugins and Content Manager in parallel without promoting unfinished changes. A new public HUB release requires a verified Windows build, package integrity checks, fresh-install and in-place update tests, developer runtime approval, updated documentation, and a rollback backup. No automatic promotion from a development branch.

Content-only publications after client support is available must preserve the stable HUB executable and its version number; increment only the affected content or plugin version.
