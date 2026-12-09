# FL Studio themes / wallpapers — uploads

Upload your own or explicitly licensed artwork in this folder on the Evolution development branch.

- Existing theme: replace `<theme-id>/wallpaper.jpg` (or use one PNG, JPEG or WebP file named wallpaper).
- Original: use `neon-ghost/wallpaper.jpg`.
- New theme: create a lowercase folder such as `ocean-blue` and upload `wallpaper.jpg`.
- Optional: `preview.jpg` or PNG/WebP with the same base name; otherwise generated automatically.
- Optional: `theme.json` with a `name` (new entries only) and seven `palette` colors. New folder names and artwork can automatically supply these defaults. Existing names stay fixed; do not rename a theme ID after installation.

Upload exactly one wallpaper and at most one preview per folder. Prefer 3840 × 2160 images; other aspect ratios are cropped to fit, and smaller images are upscaled. The workflow normalizes the files, generates checksummed 4K JPEGs and previews, increments theme/catalog versions and updates the catalog. No HUB build is triggered. Reopen HUB online to refresh the catalog; previously cached images work offline.

Default artwork is seeded from the existing eight theme renderers and the approved Neon Ghost resource, without overwriting user uploads. The HUB retains its old embedded fallback for installations with no remote descriptor. HTML wallpaper and FL Studio theme files are generated safely in the app; arbitrary remote HTML or scripts are not executed. Removing an upload is not a request to delete already published content: retirement and cache cleanup are separate controlled operations.

Only distribute artwork for which you have the required rights. This branch is a TEST channel, not the public Winter Update.
