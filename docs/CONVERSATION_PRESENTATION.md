# Conversation presentation contract (v0.03 candidate)

This document describes the isolated candidate; the visible release number stays v0.02 until the full milestone is complete. See the [validation report](../reports/2026-11-30-coda-conversation-repair-review.md).

## Acceptance and hearing

Acceptance records an utterance and its vocabulary once. New conversation lines start `pending`; semantic hearing is deferred until complete presentation. `WasHeardBy` accepts delivered lines and legacy lines with their original audience rules. Interrupted/pending lines cannot supply another actor's completed heard transcript, departure summary, social episode or attributed claim.

The bridge submits each presentation once. Its eligible audience consists of the speaker and locally audible creatures at submission, excluding joining/unavailable listeners. Audience membership is pruned while presentation advances. Late arrivals never gain a whole sentence. Submission precedes synthesis/audible onset, so this intentionally conservative policy may exclude someone who arrives before actual audio starts.

Completion commits the marker first, then exactly-once audible memory, greeting, relationship and claim effects. Speaker loss/pickup, preemption and watchdog expiry interrupt incomplete speech. Corpse discovery still cannot identify an attacker by itself.

## Clocks and fallback

Presentation uses unaccelerated elapsed time in the native app. Simulation acceleration cannot overlap the next audible group turn; pause freezes world presentation. Headless deterministic stepping supplies the corresponding virtual presentation clock.

The current minimum readable presentation is 4.5 seconds. Pending audio may wait up to 15 seconds; stuck audio then interrupts. Muted/dropped/synthesis-failed audio uses an explicitly virtual presentation, which can deliver after the readability window. Virtual delivery models in-world communication despite the player's unavailable output device. It is not evidence that audio played.

After presentation there is a .8-second comprehension window for a question, otherwise .5 seconds. A 300-second presentation-age watchdog bounds the session. These are tunable-design candidates, not modeled neural computation. The next request remains ineligible during presentation, silent barriers and comprehension.

## Pause and audio

World speech and fear screams pause together. Explicit menu previews use their own queue within the same bounded 1-8 voice pool. If every slot is occupied by paused world audio, preview may interrupt one paused voice. Such a sentence cannot subsequently be marked fully heard. Preview must never unpause world speech or advance simulation.

## Saving and rollback

Additive v3 fields retain line delivery, remaining comprehension/barrier, watchdog age, failures, repetitions and turn revision. Pending speech reloads as interrupted with a conservative silent barrier and is never replayed. Delivered hearing does not run again. Native audio/HTTP handles and absolute monotonic timestamps are never serialized. A fair responder queue is reconstructed from saved participants and accepted speech history; in-flight requests are freshly issued after validation.

## UI and diagnostics

`ActiveSpeakerId` follows the current presentation, separately from `NextSpeakerId`. Ground emphasis, speaking glyph and inspector identify the current speaker; the ordered responder queue stays inspectable. Queued, generating/planning, comprehension and emotion markers describe client state. An animated generation bar is indeterminate, not token/GPU completion. Latest-three visual bubbles are separate from the bounded full conversation transcript.

The scripted tests cover ten-plus outputs, direct address/fairness, pause/acceleration, incomplete hearing, interrupted/virtual/stuck playback and snapshot replay. Natural live-model continuation and crowded subjective presentation remain separate evaluations.
