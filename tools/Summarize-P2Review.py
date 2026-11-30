"""Summarize completed private P2 evaluations without exporting their prompts."""
import argparse
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("input_directory", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
paths = sorted([*args.input_directory.glob("coda-p2-tiny-*.jsonl"),
                *args.input_directory.glob("coda-p2-owner-*.jsonl"),
                *args.input_directory.glob("coda-p2-borrowed4b-*.jsonl")])
if not paths:
    raise ValueError("No evaluation files found")


def counts(rows, field):
    values = [r["attempt"][field] for r in rows]
    return {"knownSubtotal": sum(v for v in values if v is not None),
            "knownAttempts": sum(v is not None for v in values),
            "totalAttempts": len(values)}


runs = []
for path in paths:
    rows = [json.loads(line) for line in path.read_text(encoding="utf-8-sig").splitlines() if line.strip()]
    after = [r for r in rows if r["kind"] == "inventory_after"]
    if len(after) != 1:
        raise ValueError(f"Incomplete evaluation: {path.name}")
    config = rows[0]
    run = {"file": path.name, "planning": config["planning"],
           "evaluationRevision": config.get("evaluationRevision", "historical-p2"),
           "modelIds": [p["ApiModelId"] for p in config["profiles"]],
           "inventoryEvidencePreserved": after[0]["preserved"], "matched": {}, "free": {}}
    def attempt_summary(attempts):
        return {"httpAttempts": len(attempts),
                "input": counts(attempts, "InputTokens"),
                "output": counts(attempts, "OutputTokens"),
                "reasoning": counts(attempts, "ReasoningTokens"),
                "cachedInput": counts(attempts, "CachedInputTokens"),
                "outcomes": {outcome: sum(r["attempt"]["Outcome"] == outcome for r in attempts)
                             for outcome in sorted({r["attempt"]["Outcome"] for r in attempts})}}

    for mode in ("legacy-builder", "compact-builder"):
        attempts = [r for r in rows if r["kind"] == "http_attempt" and r["scenario"] != "free" and r["mode"] == mode]
        turns = [r for r in rows if r["kind"] == "turn_result" and r["scenario"] != "free" and r["mode"] == mode]
        run["matched"][mode] = {"contexts": len(turns), "httpAttempts": len(attempts),
            "stages": {s: sum(r["attempt"]["Stage"] == s for r in attempts) for s in sorted({r["attempt"]["Stage"] for r in attempts})},
            "input": counts(attempts, "InputTokens"), "output": counts(attempts, "OutputTokens"),
            "reasoning": counts(attempts, "ReasoningTokens"),
            "acceptedResults": sum(r["accepted"] for r in turns),
            "rejectedSpeakWithoutProviderError": sum(not r["accepted"] and r["Action"] == "speak" and r["Error"] is None for r in turns),
            "providerErrors": sum(r["Error"] is not None for r in turns),
            "byStage": {stage: attempt_summary([r for r in attempts if r["attempt"]["Stage"] == stage])
                        for stage in sorted({r["attempt"]["Stage"] for r in attempts})},
            "byScenario": {scenario: {**attempt_summary([r for r in attempts if r["scenario"] == scenario]),
                                          "decisions": sum(r["scenario"] == scenario for r in turns),
                                          "accepted": sum(r["scenario"] == scenario and r["accepted"] for r in turns),
                                          "providerErrors": sum(r["scenario"] == scenario and r["Error"] is not None for r in turns)}
                           for scenario in sorted({r["scenario"] for r in attempts + turns})}}
        free = [r for r in rows if r["kind"] == "turn_result" and r["scenario"] == "free" and r["mode"] == mode]
        session = next(r for r in rows if r["kind"] == "session_result" and r["scenario"] == "free" and r["mode"] == mode)
        run["free"][mode] = {"decisions": len(free),
            "acceptedNewSpeech": sum(r["accepted"] and r["Action"] == "speak" for r in free),
            "rejectedSpeakWithoutProviderError": sum(not r["accepted"] and r["Action"] == "speak" and r["Error"] is None for r in free),
            "providerErrors": sum(r["Error"] is not None for r in free), "stillActiveAtHarnessLimit": session["stillActive"],
            "attempts": attempt_summary([r for r in rows if r["kind"] == "http_attempt" and r["scenario"] == "free" and r["mode"] == mode]),
            "endCauses": [d["Cause"] for d in session["diagnostics"] if not d["Cause"].startswith("presentation_") and d["Cause"] != "reload_interruption"]}
    runs.append(run)

groups = []
for revision, model_ids in sorted({(r["evaluationRevision"], tuple(r["modelIds"])) for r in runs}):
    selected = [r for r in runs if r["evaluationRevision"] == revision and tuple(r["modelIds"]) == model_ids and r["planning"] == "off"]
    if not selected:
        continue
    legacy = sum(r["matched"]["legacy-builder"]["input"]["knownSubtotal"] for r in selected)
    compact = sum(r["matched"]["compact-builder"]["input"]["knownSubtotal"] for r in selected)
    complete = all(r["matched"][m]["input"]["knownAttempts"] == r["matched"][m]["input"]["totalAttempts"] for r in selected for m in ("legacy-builder", "compact-builder"))
    groups.append({"evaluationRevision": revision, "modelIds": model_ids, "planning": "off", "runs": len(selected),
                   "matchedContextsPerBuilder": sum(r["matched"]["compact-builder"]["contexts"] for r in selected),
                   "inputUsageComplete": complete, "legacyPromptTokens": legacy, "compactPromptTokens": compact,
                   "promptTokenReductionPercent": (legacy - compact) * 100 / legacy if legacy and complete else None})

summary = {"method": "Matched contexts per builder/run (five historical, six after P2 repair including salient-event), same snapshots, alternating builder order; all HTTP stages included. Legacy comparison isolates prompt construction, not historical simulation. Free sessions are unpaired semantic samples capped at 16 decisions; their totals are not token-efficiency comparisons. No automatic semantic quality score.",
           "planningOffGroups": groups, "runs": runs}
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
print(json.dumps(groups, indent=2))
