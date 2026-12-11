# Evolution release gate — TEST 34
Do not promote the test binary or feed by renaming it. The current branch is intentionally test-only.
## Current verified code paths
- HubBuildIdentity.SettingsRoot: %LOCALAPPDATA%/DJRusso/FXHub-Test (test) versus FXHub (stable).
- ModularPackageService.InstalledFolder: test VST3/<product-id>/<release.executable>; standalone Products/<product-id>/current/<release.executable>. Each has .hub-package-receipt.json. Download cache and backups are in Products/<product-id>.
- Legacy VST3: CommonProgramFiles/VST3/<PluginFileName>, via the legacy elevated installer. FX SHELL is one package, three effects.
- Legacy METER X: %LOCALAPPDATA%/DJRusso/FXHub/MeterX/DJ RUSSO METER X.exe.
- Legacy Vocal: %LOCALAPPDATA%/DJRusso/FXHub/VocalRemoverX; linked external installs must not be overwritten.
- Feed: development branch, channel=test; release and manifest identity is verified by SHA-256. Stable publishing is NOT enabled.
## Mandatory release acceptance
1. A distinct stable feed and stable manifests with explicit channel validation, versioned immutable official assets, production publication only with explicit approval. Keep test releases isolated.
2. Use CommonProgramFiles/VST3 for official VSTs, with elevated commit limited to verified products, no arbitrary path from remote metadata. Stage and backup on same volume; preserve previous files on failure. Recognize and verify legacy binary and managed receipt before any migration; never overwrite unknown or modified files. No duplicate legacy VSTs.
3. Standalone app canonical destinations under stable SettingsRoot, migration of verified existing Meter/Vocal with consent and preservation of personal files; shortcuts, launch, repair, diagnostics and removal use the same path resolver. Do not copy test receipts as official installs.
4. Installer, updater, scanner and UI must agree on ID, kind, executable, version, path and manifest source. Validate new versions without changing HUB; real content and plugin update acceptance on a clean Windows and a previous Winter installation, including rollback, permissions, interrupted download and uninstall.
5. Keep user preferences, FL Studio themes, presets and exported audio; manual conflict resolution for external installs. No public release until all acceptance checks pass.
Current blocker: modular directory commit uses Directory.Move and test folders, while production VSTs require permissions and same-volume staging. Do not just substitute the path.
