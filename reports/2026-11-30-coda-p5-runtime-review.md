# P5 runtime review — mechanics verified; longer live progression open

2026-11-30, Sam / Codex, local branch `coda/v003-p5-settlement`.
P5's bounded construction mechanics are locally accepted after two Sam repairs.
Real models select settlement work, but autonomous hall/house completion is not
proven by the short live sample. Main remains v0.02; no merge, remote write or bump.

## Provenance

Incoming archive SHA256 `b1db90d6d2b80a4cf8bbba037610d43cac19eb98ff90d0d80ff2084a646eb476`.
Three Coda-authored patches replayed on `073355b728e44d54a5d04a89478903592ce2bc97`.
Imported commits `c45e2b7dd4529c84cc01d164d1f50f2f32e3ea0a`,
`0db7adb05447009dd5e2da8b5315c039b7e9ce55`,
`b0432653af00c7ca92972ed6025ce57068ad167d`.
Final imported tree exactly matches Coda's
`7b49cc5c3a1b544aeb631f1c1f2fbf2b8d33e133`.

## Defects found and repaired

Sam's separate acceptance review reproduced two failures on Coda's imported code:

1. Four valid `eat_hall` goals could be accepted, but their snapshot failed restore
   with `Invalid settlement reservations`. The three-construction-worker cap was
   incorrectly applied to all goals sharing a completed hall ID. Validation now
   scopes that limit to founding/helping construction goals. A corrupt fourth
   builder still fails; four legitimate meal visitors roundtrip successfully.
2. House founding ignored material feasibility at both offer capture and apply,
   allowing a new active reservation even with all timber/tree sources exhausted.
   Both paths now require carried timber or a locally known reachable harvest,
   consistently with hall founding. Existing help on funded sites remains legal.

The funded house positive path explicitly transfers harvested personal timber
through the existing `GiveItem` API. It does not create free construction stock.
An initial unfunded house attempt stalled because its timber belonged to other
Frongs; this was not treated as proof of a broken funded construction mechanism.

## Executed validation

- Initial and final builds: zero warnings/errors.
- All **32 Coda P5 checks** pass. Sam adds **12 acceptance assertions**, now in
  ordinary and aggregate coverage; both formerly failing probes pass.
- **822 ordinary core checks**, **27 aggregate suites / 706 assertions** pass.
- Competing workers complete one hall, with the fourth worker refused. A funded
  house completes with actual eight timber and its resident; hall-plus-house
  reload preserves exact balances without a second debit. Existing P5 checks cover
  bed limits/death, finite food, interruption/cancellation, legacy houses and actual
  SQLite partial-work rollback/roll-forward.
- Actual Godot mock scene, lazy hub, idle P4 lab exit, native save-on-close and
  interaction/render/audio/save/rollback integration pass. Existing test-script
  components were run using the adjacent engine; no engine copy was committed.
- Native P5 captures at requested 1440x900 and 1024x768 inspected. The smaller
  request renders 1024x640 under existing aspect scaling. Reserved site, delivered
  timber, timed scaffold, save/reload continuation and completed roofless hall with
  three beds/food/resident inspector pass. Captures are explicitly scripted mock
  fixtures, not spontaneous adoption. Hit testing and pickup/food transfer tested.
- All **148 owner configuration/save files** hashed before live review are unchanged.
  Exact borrowed model resource/instance/full configuration match before/after.
  Current-session owned aliases released; no borrowed instance was targeted.

## Bounded real-model review

Command: `dotnet run --no-build --project tests/Fronglet.Tests.csproj --
--p5-live-review <private tiny setup> <new private report> 120`.
This uses the production P4 settlement evaluator with a deliberate 120-second
total deadline. Its nominal 30-minute stage is intentionally canceled; this is
not a completed 30-minute result. No scripted model decisions or creative timber.

Two Ground + two Sun, exact tiny Qwen2.5-0.5B / Qwen3.5-0.8B Artemis profiles,
Thinking off, 2048 context, four requested backend slots per model, two weighted
permits and active-talker setting four. Six production readiness probes pass;
preparation/readiness 8.48s; sampled stage **111.47 wall / 111.40 simulated seconds**.

- Received **96 decisions**, **95 accepted**, one engine rejection.
- **98/98 actual HTTP attempts validated**; extra planning/review requests differ
  from logical decision count. Reported usage excluding preflight: **19,358 input /
  1,613 output / 0 reasoning tokens** with complete 98/98 coverage.
- Peak permits 2, HTTP 2, pending 2. Reaction p95 567.0ms on 96 decisions; this is
  submit-to-result timing, not first-token latency or a rendered FPS measurement.
- Received offers: gather_tree 43, found_hall 7, help_site 5. Accepted goals:
  **two found_hall, four gather_tree, one help_site**. Six actual tree harvests
  produced **36 timber** and four material-delivery events.
- Initial accounted timber 60 in existing finite shared stock; final 96 = shared
  60 + personal 6 + site escrow 30. Harvested 36, consumed buildings 0, unexplained
  conservation delta **zero**. Shared starter stock was not debited for construction.
- Two active halls have 12/20 and 18/20 delivered; neither completed during this
  sample. No live hall beds, food or houses yet. This demonstrates real selection,
  harvesting and delivery, not sustained autonomous town/house completion.
- Report intentionally canceled, cleanup verified. All recommendations withheld;
  settlement samples are not capacity certifications. Borrowed Qwen3.5-4B retains
  context 16128 / parallel 4 and its full original configuration.

## Limits and next step

Longer live progression, site abandonment/recovery, concurrent stress across many
sites/seeds, broader adversarial snapshots/geometry, large-map prop scans and
demographic outcomes remain open. Three-worker plus funded house tests are not
exhaustive stress. Native ordinary captions still expose `town_hall`; P6 will
replace these with readable labels while simplifying pause/settings navigation.
P2 general dialogue quality, Extended/Soak/Thinking capacity, long-term memory and
rendered performance remain unaccepted. No leak or model-capacity improvement claim.

Private evidence remains in main ignored work/, prefixed coda-p5-. Representative
captures: reports/visuals/overhaul/p5-settlement-2026-11-30-*. The next external
Coda unit is P6 interface/navigation, with these limits carried forward. Pause for
the owner's returned delivery; Sam retains final runtime/release decisions.
