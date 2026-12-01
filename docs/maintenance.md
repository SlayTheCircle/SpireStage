# Maintainer checkout

Copy `.local-dev.env.example` to `.local-dev.env` for trusted local Bash settings. Source-tree host and build scripts use explicit options first, inherited path variables second, the new file third, and legacy `local_dev/runtime.env` before built-in defaults. Relative paths in the batch driver resolve from the checkout root. The installed wheel accepts explicit CLI arguments independently of these maintainer files.

Keep a private map in `local_dev/README.md`, reusable research under `local_dev/experiments/`, small test summaries under `local_dev/reports/`, and narrative run reports under `local_dev/battle-reports/`. Historical provenance belongs under `local_dev/history/`. The entire tree is ignored. Back up irreplaceable authored work separately. Keep disposable installations and rebuildable game files out of the archive.

A character fixture should identify the game branch, mod version and seed, establish its starting conditions explicitly, and compare an observed result with an independent expectation. See the Frostwind Return example for both a positive check and a deliberately wrong expectation. Report debug-assisted setup separately from an ordinary player's native victory or defeat. A pending choice can suspend settlement; read the current state and submit the requested choice, especially after a timeout.
