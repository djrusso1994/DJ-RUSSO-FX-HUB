# DJ RUSSO FX — Product update standard

Every VST3 or standalone update must keep the stable and test channels separate; version metadata, product manifest and HUB release entry must agree. Publish independently where possible. Validate package hashes, inventories, installation, update and repair; preserve user configuration.

Every product update must generate the HUB bell notification with a stable unique event key; preserve the unread count and unread animation until acknowledged. Verify it navigates to the matching update. When functionality changes, update the shipped HTML guide in English, Italian, Spanish, French and German. Release notes must describe actual user-visible features, fixes and performance improvements, in all five languages, without internal test numbers, build/commit references or developer-only implementation notes. Do not list features that are not shipped. Maintain official logo and established design system.

Before stable promotion: validate Windows startup, relevant interactions and visual rendering, verify correct install destinations and retain stable feed until explicitly approved.

## HUB seasonal release checklist
Before every new public HUB season, refresh README.md with the final version, seasonal artwork, verified user-facing changes, official download links, installation and requirements, screenshots and catalog status. Maintain a catalog scalable to 30 products, with correct names, links, categories, versions and available/in-development status; never present planned products as downloadable. Verify consistency with the actual stable catalog and five-language release notes. Keep the public Winter README unchanged until the next seasonal stable release is explicitly approved.
