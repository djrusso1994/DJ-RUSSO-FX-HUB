# Public release checklist

Before promoting the tested HUB to main / public Releases:

- Build using the default production project configuration. The default project build has no TEST suffix and no `HUB_SEASONAL_PREVIEW` code, even when built in Release configuration.
- Remove TEST from the public installer filename, artifact name, workflow display name and release title. Check installer properties, app header/title, About, Documentation Center and the HTML manual footer; regenerate manuals from the public executable.
- Verify Diagnostics has no Seasonal Effects TEST preview controls. Verify Settings has only the seasonal intensity slider, with the real local calendar always selecting the effect.
- Verify all five locales and product guides, including all three FX SHELL chapters. Keep the technical uncertainty notes for unverified controls.
- Confirm Windows runtime behavior and performance on the lower-powered test PCs. Keep the previous stable release available. Publish only after explicit user approval.
