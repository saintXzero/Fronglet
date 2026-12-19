# B4 independent Windows repair review

The exact submitted `d529180` archive was examined without executing it locally. Its inner Windows ZIP SHA-256 is `bc2343f112f5b70dc2795936b46b48e93e2e236687d5b8619da0033a60dc1164`: 217 entries with all 216 manifest payloads matching CRC and SHA-256. The 13 existing independent package checks (including PE architecture, PCK data and dependency closure) still pass. Sam's actual Windows log is the source of the official template error; a separate supplied Windows receipt reports the setting-override resource success and explicitly denies the original smoke driver's success. The reproduction here executes only the old Python orchestration with an inert launcher double, yielding the same rejected engine argument and demonstrating lost diagnostics.

Independent tests against A4's `6380aa044472724f764d4a9a72ea7d43e7d81d55` pass 8/8. The stand-in inspects actual emitted argv and copied live settings: the resource scene enters only through `override.cfg` and verifies the same unique slug later present on all three Main starts. Four completed routes collect 28 synthetic fixture frames; this is not visual or Windows execution evidence. Controls cover a nonzero process with a misleading success marker, zero exit plus the wrong resource marker, timeout, invalid route frame receipt, altered copied overlay before Main, damaged copied package and evidence destination inside the original package. Failure receipts and engine/process logs are retained with local paths and synthetic sensitive fields removed; existing good captures remain. Original package bytes are preserved. A4's focused 29 tests passed independently.

The diagnostic scene verifies the actual user-directory basename when selected; the test does not certify that an unrelated engine which ignores the entire project-settings override could not run the default scene. Keep the existing recommendation to use the exact verified template/package and a disposable Windows account/VM for standalone export smoke. The A6 projected source fixture is separately verified by B6. Native Windows execution of the **repaired** driver remains NOT RUN locally and must be repeated by Sam.

From the checked-out repaired tree:
```text
python -B tools/v004/review-b4-repair/reproduce.py --evidence <original-handover/evidence>
python -B tests/next/v004/review-b4-repair/test_smoke.py
python -B tools/v004/review-b4-repair/artifact.py <new-inner-Windows-zip> --compare <original-inner-Windows-zip> --expect-commit <new-exact-source> --expect-tree <new-exact-tree>
```
The artifact check supports an exact independent ZIP hash with `--expect-sha256`, verifies every manifest member and reports any changes to the four game-managed assembly bytes. Byte equality is not a substitute for native Windows acceptance.
