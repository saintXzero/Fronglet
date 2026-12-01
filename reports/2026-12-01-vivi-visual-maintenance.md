# Fronglet v0.03.1 — startup repair and Vivi visual integration

2026-12-01. Maintenance release following v0.03; v0.04 remains reserved for the
direct llama.cpp migration. The original v0.03 tag is retained. Implementation was
performed solo as requested, with separately revertible commits for startup,
terrain, overhead presentation, rooms, settings, branding and allocation cleanup.

## Startup

The owner's InvalidOperationException came from exact context equality: the host
normalizes a 16000-token request to 16128. Sufficient rounded-up capacity is now
accepted; undersized capacity, changed prediction slots and wrong model identity
remain errors. Requested save settings remain unchanged; observed configuration
controls request budgets. See [the reproduction and repair](2026-12-01-startup-context-repair.md).

The installed LMS CLI, Bionic discovery, isolated model loads, real decisions and
exact owned cleanup were exercised. A real 60-second two-creature run using copied
16000-context/four-slot/Thinking-off settings received and accepted 23 decisions,
with zero errors. Native real-model integration passed five enter/return cycles,
each leaving zero owned instances, and saved on close. The owner's preloaded 4B
model was preserved. Thinking-on quality/capacity is not newly certified.

Two later visible exact-profile repetitions were not clean: one failed the
independent-reply speech validator during startup, and the next entered/returned
once before the same semantic rejection on re-entry. This is separate from the
repaired load-setting failure. The invalid output was rejected and owned aliases
were cleaned up. Startup now preserves the readiness failure category in the CRT
instead of calling every failure “Bionic unavailable” / InvalidOperationException.
No prompt or speech-validator change masks this remaining tiny-model limitation.

## Vivi priorities

- **P1:** cached terrain variation, more distinct tree crowns, continuous vertex
  water coloring, layered shoreline edges and deeper decorated island faces.
  Cosmetic variation uses coordinate hashes, independent of simulation RNG.
- **P2:** existing Ground/Sun anatomy and 23×26 sources retained; eight facings and
  distance-based animation remain verified. Overhead names/icons reserve separate
  positions around conversation bubbles; labels yield when bounded space is full.
  Selected names have placement priority. Matching ground rings and a speaker
  pointer reinforce group/current-speaker distinction. Name width and geometry
  buffers are reused; the original cursor-radius and silhouette rules remain.
- **P3:** floor/back walls, raised furniture and low front trim now sort separately
  among creatures. Sleeping residents render on their assigned beds with matching
  visual hit points. Hall captions show actual assigned beds; a full hall disables
  the offer button. Three-bed capacity and saved identity/occupancy remain intact.
- **P4:** responsive model cards, compact connection controls, grouped settings
  actions, consistent line-action icons and the supplied pine/cream/gold palette.
  Item inventory retains its illustrated atlas. Active toolbar styling is cached
  rather than creating a style resource on every draw.
- **P5:** all five owner-supplied PNGs imported unchanged into assets/branding.
  Real alpha, dimensions and source-byte identity verified. Menu wordmark and
  softly blended illustration use the supplied identity; README has light/dark
  logos, banner, actual screenshots, setup and honest prototype limits. Promotional
  illustration is explicitly labeled. The emblem does not create a new species.

Logical plots remain 20×20 (17×8.4 in projected screen units); tree source images
are 48×64. No production sprite sheet was commissioned. No cognition prompt,
inference schedule, terrain generation rule, navigation, physical rule or save
schema was changed for decoration. New simulation helpers are explicit mock-only
review fixtures, never called during normal play.

## Validation

- Full tools/Test-Fronglet.ps1 passed: **838 core checks**, zero-warning/error
  build, actual Godot scene/input/pickup/audio, shared terrain seams and legacy
  samples, selection/egg/cognition/CRT UI, pause/save/rollback/exit and keyboard.
- Aggregate review: **28 suites / 722 assertions**, zero failed suites.
- **86 copied databases** restored and roundtripped with zero failures.
- Final native interaction checks and visual/menu/keyboard fixtures passed at
  requested **1024×768** and **1440×900**. Internal screenshots follow the existing
  16:10 viewport scaling. Matching before/after seed 4317 and cameras retained;
  supplemental captures show five crowded participants, eight facings per species,
  a full hall, sleeping residents, settings and successful save/reload.
- The first full run exposed a test race: live mock speech could refill the root
  mixer after StopAll during scream cancellation. The test now uses its own mixer,
  retains deduplication/cap assertions and waits boundedly for synthesis retirement.
  Production speech behavior was not weakened or changed.
- All **151 preserved owner files** remained hash-identical after testing; personal
  worlds and model settings were not writable fixtures.

## Rendering measurements

Native CPU command-recording samples, 120 frames each, same sixteen-actor world,
camera and zoom. This measures neither GPU time nor whole-frame FPS.

| Requested viewport | Median CPU before → after | p95 CPU before → after | Median managed bytes/redraw before → after |
| --- | --- | --- | --- |
| 1024×768 | 1.2601 → 1.2361 ms | 1.4372 → 1.4491 ms | 50904 → 13768 |
| 1440×900 | 1.2958 → 1.2463 ms | 1.4648 → 1.5319 ms | 50904 → 13768 |

Median allocation drops about 73% in this scene. Timing differences are small and
mixed; no FPS gain is claimed. Richer cached terrain command generation increases
from 26.84 to 28.66 ms at the smaller window and 27.08 to 29.37 ms at the larger.
It is a cache rebuild cost, not per-frame regeneration. Existing affected-chunk
expansion checks still rebuild 2/10 chunks. [Measurement data](measurements/2026-12-01-vivi-rendering.json).

## Remaining limits

The repository social-preview PNG is ready; committing it alone does not configure
GitHub's social-preview setting. That separate browser setting must be verified
before it is reported live. GitHub release-page publication also requires working
authenticated browser/API access. Source tags and README publication are distinct.

General small-model semantic quality, Thinking loops, sustained mixed-model memory
behavior, longer autonomous town completion and full prop/wall collision remain
open. The new branding is promotional art, not a promise of matching live detail.
This remains a Windows source prototype requiring Godot .NET, .NET 11, Bionic and
local models; no standalone installer or model weights are bundled.
