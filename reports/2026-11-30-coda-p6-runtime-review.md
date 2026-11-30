# P6 interface — locally verified prototype candidate

2026-11-30, Sam / Codex; branch `coda/v003-p6-interface`.
P6 interface/navigation accepted for the prototype after runtime review. No release
bump, merge, tag or remote write; the main checkout remains v0.02. P2 semantics,
sustained capacity, longer memory behavior and live settlement completion stay open.

## Provenance

Incoming archive SHA256 `d52303307bfca9731157fa00e49ce3d7ec4fe1946b0c455bfe7dff889360094b`.
Two Coda patches replayed on `2c30b7fd8c09aa117fe686ec1081164e7e295b78`.
Actual commits `e9a281500020d3721ef20046be628f09d7243d47` and
`62ff672a9c9ea69a04384b92c8fdd0934ef96407`, preserving Coda authorship.
Imported tree exactly matches `8b24b9ee2220b43418f7cfb45fbfade83cb2d02c`.

## Runtime results

- Initial and final builds: zero warnings/errors.
- **832 ordinary core checks**, **28 aggregate suites / 716 assertions** pass.
- Actual P6 world-menu and lazy hub-exit fixtures pass, as do the older mock scene,
  hub, native checkpoint-on-close, interaction/render/audio/rollback and P4 hub tests.
- Actual 1024x768 request (1024x640 scaled viewport) and 1440x900 captures inspected.
  Five ordered pause actions and Simulation paused heading, Save/load and previous
  backups, categorized settings, model copy scope, precise starting values and
  ordinary footer controls fit. World remains paused through child navigation.
- Preview plays only its scoped voices while world speech/time/vocabulary stay
  unchanged. Existing save/rollback preserves the unsaved current point; restored
  worlds stay paused. Failed checkpoint/return/exit fixtures retain the live world.
- Sam's added native keyboard fixture sends Tab, Enter and Escape through
  `Input.ParseInputEvent`; Save/load and modal Settings routing pass without world
  stepping. This is engine input-path coverage, not physical hardware/DPI QA.
- Noncooperative provider drain blocks resume and retains scheduler/permits until
  explicit recovery. Backend-tool exclusion and five mock enter/leave cycles pass.
- A separate real tiny-profile P4 lab exit during an active inference permit passes
  coordinated cancellation and owned release. It is an exit test, not capacity data.
- All 148 owner configuration/save files remain hash-identical, including the
  baseline retained from P5. Exact borrowed resource, instance and full configuration
  match before/after; no current-session owned model alias remains.

Sam corrected a visible contrast regression: focused cream action buttons inherited
pale theme text. They now keep dark text while retaining the focus ring. Both native
capture sizes were rerun with keyboard coverage after that fix.

The older backend-cycle fixture originally waited only for world-null/hub-visible,
then raced P6's still-running hub refresh. It now also waits for the operation guards
to clear before requesting entry. The production guard was retained. A preliminary
run incorrectly combined the expected failed-drain fixture with --exit-smoke, whose
failure path intentionally quits; that run is not counted as passed. The prescribed
fixture command, after the wait correction, passes all five cycles and normal exit.

Private logs are in ignored main work/, prefixed coda-p6-. Captures use the distinct
reports/visuals/overhaul/p6-interface-2026-11-30-* directories. Deliberate failed-save
warnings and existing source-image/export warnings are not unexpected test failures.

## Backend discussion and remaining scope

The owner asked about direct llama.cpp management. See
[the proposal](../docs/LLAMA_CPP_BACKEND_PROPOSAL.md): current native inventory already
reports llama.cpp as its engine. Direct management could improve lifecycle control,
reproducibility and redistribution packaging; no stability/performance comparison
has been performed and no saved backend or default was switched. Model and GPU
dependency licences remain separate from the MIT engine licence.

P1–P6 implementation deliveries and their bounded functional tests are present.
This does not turn unresolved P2 semantic quality or sustained hardware evidence
into acceptance, nor prove longer autonomous hall/house completion. There is no
new Soak/Thinking, memory-leak, throughput or rendered-FPS claim. Final release and
any direct-backend implementation remain separate decisions after this review.
