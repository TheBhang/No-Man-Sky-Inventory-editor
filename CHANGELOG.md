# Change history

## Unreleased

- Verify a new save before it replaces the previous file. A failed check leaves the existing save unchanged.
- Update downloads stop only after 60 seconds without data, so slow connections can finish. A running download can be cancelled.
- Report separately when the save was written but account data was not.
- Removed the unused in-place updater.
- Fixed tests that failed at random because of shared companion data.

## 2.2.0 · 31 December 2026

- Added responsive inventory tiles, local search, capacity counters, large tiles and clearer selection, pin and charge indicators.
- Updated tabs, lists, grids, disabled text and dynamically created ship controls in light and dark themes.
- Preserved missing optional fields when inspecting older or incomplete save data. Fixed false quantity warnings for procedural upgrades.
- Added opt-in startup checks and verified side-by-side installation from GitHub Releases. Manual checks distinguish connection failures from an up-to-date installation.

## 2.1.0 · 31 December 2026

- Redesigned the overview, navigation, forms and tables for light and dark themes. Added responsive cards, direct currency editing and artwork for matching equipment.
- Added session history with before/after comparisons, undo, redo and restore to a selected step.
- Added a technology layout preview for the exosuit, active ship, active multi-tool and freighter.
- Added named upgrade and supply presets, local backup labels and file-level ZIP comparison.
- Added automated Windows UI checks with synthetic save data.

## 2.0.0 · 31 December 2026

- Start in English on all systems. Keep saved language preferences.
- Search inventory contents across the exosuit, ships, multi-tools, freighter, vehicles and storage. Filter suspicious slots for review.
- Show capacity bars on the overview and check this repository for releases.
- Ask before discarding edits on reload. Preserve unsaved work when automatic reload detects a conflict.
- Save a verified copy to a new file without changing the open file or writing account data.
- Verify backup archives before rotation. Back up before restoring, guard against a running game and restore individual files through temporary files.
- Verify more save formats after writing. Protect PS4 memory.dat from accidental replacement by a single slot.

## 1.7.4-cz1 · 31 December 2026

TheBhang adapted NMSE 1.7.4 (6186f8c) with AI assistance. This edition introduced Czech localisation, sidebar navigation, light and dark themes, a save overview, upgrade previews, supplies, appearance presets, saved looks, mission tools, base repainting and cleanup of stale teleports. It also improved startup performance, JSON editing and save review.
