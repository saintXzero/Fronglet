# Persistent Frong vocabulary — version 1

Each world learns its own word-to-sound dictionary. The first use of a new word assigns the next integer ID and a stable sound seed. Repeated words reuse their ID and seed. For example:

`Hello friend come see this tree.` → `1 2 3 4 5 6`

`Friend, hello! Friend?` → `2 1 2`

Words normalize Unicode compatibility forms, case and curly apostrophes. Internal apostrophes and hyphens remain part of a word, including names. Punctuation supplies pauses; it never changes the word motif. Seeds depend on the world seed, discovery ID and normalized word, with collision avoidance. Replaying the same discovery order reproduces the same vocabulary.

The versioned dictionary is part of the authoritative SQLite world snapshot. Each checkpoint also atomically exports `frong-language.json` beside `world.sqlite` in that world's directory. Entries contain `Id`, `Text`, `Seed` and `SoundKey`. The sidecar reflects the latest checkpoint; manual save, autosave, load and rollback refresh it. A missing or damaged sidecar regenerates from the database. Backup restore and roll-forward restore the corresponding dictionary and next ID. An export failure is reported without invalidating a successful transactional world save.

`VocalLanguage.Encode` runs when validated conversation speech is accepted, independently of audio volume, camera position or playback capacity. Old saves begin with an empty dictionary and retain their creatures and history. Replayed visible legacy speech can register its words when first heard in the updated version.

`VoiceSynth.SynthesizeWord` turns the seed into a reusable mew motif: eight families of pitch contours, continuous notes and intervals, one/two pulses, different vowel resonances, brightness, roundness, breath and duration. Creature identity changes pitch center, timbre, vibrato and tempo. Thus each speaker retains its voice while the same word retains its characteristic motif. For the same speaker and sample rate, that word's PCM is byte-identical regardless of sentence position or punctuation. This is original procedural creature speech, with no human speech samples or external TTS.

Utterances concatenate complete word sounds and gaps. Every validated word is voiced, including lines longer than the previous seven-syllable renderer. Production dialogue is bounded to 120 characters; synthesis retains bounded memory/work and shares the existing playback limit and cancellation generation. Fear screams remain a separate, deduplicated nonverbal signal.

The vocabulary is a consistent code for words, so repeated listening can support learning it. Perceptual learnability across a large vocabulary has not been measured. Tests establish identity stability, distinct generated waveforms, all-word playback, save/rollback integrity, clipping bounds and actual engine playback; they do not establish that listeners can distinguish every seed.

Dialogue retains the latest three lines per conversation, with speaker names and smooth upward movement on replies. Text uses a 12-unit world font and the speaker's life-stage scale, so it scales with the creatures as the camera zooms. Reduced motion settles the stack immediately. Active transcripts remain in the existing save data; animation offsets are presentation-only.
