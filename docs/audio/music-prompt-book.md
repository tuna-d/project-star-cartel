# Music prompt book

Spec #226 (Milestone 8, Production Polish), ticket #247. Three tracks for Star Cartel: the menu theme, the in-game loop and the victory jingle. Generating them is ticket #248 (the repo owner, with an AI music tool). Integration into the Audio service follows in a later ticket.

Sound effects are not covered here; they come from CC0 sources (spec #226, "Sound").

## 1. Musical direction

Star Cartel looks like **Holo Arcade**: a dark space palette, glass panels, teal glow, arcade-style juice. The music should sound like the same place: a **synthwave-leaning space arcade** soundtrack.

- **Feel:** cool, neon, slightly dangerous. A card table in a space station, not a battlefield. The player is a trader scheming, not a soldier fighting.
- **Palette of sounds:** warm analog-style synth pads, arpeggiated sequences, a soft gated or punchy electronic drum kit, a round synth bass, a little shimmer (bell or glass tones) for the "holo" feel. No guitars, no vocals, no orchestral brass, no chiptune squeals.
- **Harmony:** minor key with open, spacious chords. A touch of tension is fine; nothing grim or horror-like.
- **Energy by track:**
  - Menu theme: medium energy, memorable, welcoming. The "title screen" track.
  - In-game loop: low to medium energy, restrained and steady. It plays for 20 to 40 minutes, so it must not tire the player or compete with the sound effects (card sounds, Crystal sounds, action stings).
  - Victory jingle: short, bright, rewarding. The only major-leaning, clearly triumphant moment in the soundtrack.
- **Shared identity:** use the same synth timbres and one recurring melodic idea in all three, so they feel like one game. The menu theme and the in-game loop should share a key (or a relative key) and a similar tempo, so the crossfade between them (spec #226, user story 27) does not clash. Suggested: both around 100 to 110 BPM. The jingle may use any tempo.
- **Never:** vocals or spoken words, lyrics, imitations of a named artist, band, game or film score (see "Prompt hygiene" below).

### Mixing guidance for all tracks

- Instrumental only, stereo, 44.1 kHz.
- Leave room in the mid range (roughly 1 to 4 kHz) so short sound effects stay audible over the music. Avoid a loud, dense lead melody in the in-game loop.
- Master to a moderate level: aim for about -16 to -14 LUFS integrated for the menu and in-game tracks, peaks below -1 dBFS. The in-game loop should sit slightly quieter than the menu theme. The Music volume setting (default 60%) and the mixer handle the rest.
- No long silence at the start or the end of the files (see the loop notes).

## 2. File requirements (all tracks)

| Item | Requirement |
| --- | --- |
| Delivery format | **WAV, 44.1 kHz, 16-bit, stereo** (preferred, because lossy files can add a small gap at the loop point). If the tool only exports MP3, that is acceptable for the menu theme and the jingle; for the in-game loop prefer WAV (see the loop notes). OGG Vorbis is also fine. |
| Compression in Unity | Set on import, not in the source file: Vorbis, quality about 70%, "Streaming" load type for the two long tracks, "Decompress On Load" for the jingle. Do not re-encode before dropping the file in. |
| Size | Keep each source file below about 30 MB (a 2-minute stereo 44.1 kHz 16-bit WAV is about 21 MB). If a file is larger, shorten it or export as OGG Vorbis (quality 6 or higher). |
| Content | Instrumental. No vocals, no spoken words. |
| Sample rate / channels | 44.1 kHz, stereo. Do not deliver 48 kHz or mono. |
| Naming | PascalCase as in the folder layout below. Do not add version suffixes to the file name; replace the file instead. |
| Web build | The WebGL build plays the same files. Streaming the long tracks is fine in the browser; nothing platform-specific is needed. |

### Folder layout

```
Assets/_Project/Audio/
  Music/
    MenuTheme.wav        (or .ogg / .mp3, see above)
    GameLoop.wav
    VictoryJingle.wav
```

Sound effects live in a sibling folder, `Assets/_Project/Audio/Sfx/`. Both folders are referenced by the Audio service's cue-to-clip table (spec #226, "Audio"). If a file is missing, the game stays silent for that track and does not fail (spec #226, user story 81), so the three tracks can arrive in any order.

When the tracks are in, record the tool, plan and generation date for each (see section 6) so the credits screen (spec #226, "Credits") can list them.

## 3. Prompt 1: Menu theme

| Item | Requirement |
| --- | --- |
| File | `Assets/_Project/Audio/Music/MenuTheme.wav` |
| Length | 90 to 120 seconds (target about 100 s). |
| Loop | Loops from the end back to the start. The first and last bars must be harmonically and rhythmically compatible. |
| Loop points | Loop start: 0:00. Loop end: the last downbeat at the end of the final bar (exactly on a bar line, no reverb tail, no fade-out). |
| Tempo / key | About 100 to 110 BPM, a minor key. Note the BPM and key the tool reports; the in-game loop should match them. |
| Intro | A short build-up (one or two bars) is allowed, but the track must still loop cleanly as a whole. |

**Ready-to-paste prompt**

```
Instrumental synthwave title theme for a sci-fi space card game, medium energy, about 105 BPM, minor key. Warm analog synth pads, a shimmering glassy arpeggio, a round punchy synth bass, a tight electronic drum groove with a gated snare, and a memorable simple lead melody played on a soft saw synth with light reverb. Cool, neon, slightly mysterious, welcoming, like a space station casino at night. Clean mix with space left in the middle frequencies. The track builds in the first bars, develops the melody once and then returns to the opening chord progression so that it loops seamlessly. No vocals, no lyrics, no spoken words. Ends on the downbeat of a bar with no fade-out and no reverb tail, so it can loop. Length about 100 seconds.
```

**Negative prompt / exclude (if the tool has the field)**

```
vocals, singing, lyrics, speech, guitar, orchestra, brass, chiptune, dubstep drop, heavy distortion, fade out, long silence
```

## 4. Prompt 2: In-game loop

| Item | Requirement |
| --- | --- |
| File | `Assets/_Project/Audio/Music/GameLoop.wav` |
| Length | 120 to 180 seconds per pass (target about 150 s). Longer is better than shorter, because the loop repeats for a whole game. |
| Loop | Seamless loop, designed to repeat for 20 to 40 minutes without becoming tiring. |
| Loop points | Loop start: 0:00. Loop end: the last downbeat of the final bar, no tail, no fade-out. There must be no audible click, gap or tempo jump when the file wraps. |
| Tempo / key | About 100 to 110 BPM, the same key as the menu theme or its relative major/minor, so the crossfade works. |
| Intensity | Calm and steady. No big builds, drops or sudden accents, so that sound effects stay in front and the music does not tire the player. |

**Ready-to-paste prompt**

```
Calm instrumental synthwave background loop for a long strategy card game set in space, low to medium energy, about 104 BPM, minor key. Slow evolving analog synth pads, a soft mellow pulsing arpeggio, a deep gentle sub bass, a light steady electronic beat with soft kick and brushed hi-hats, occasional soft bell or glass tones. Focused, cool and relaxed, thoughtful rather than exciting, like planning a move in a quiet neon-lit space station. Very little melody, nothing that stands out or demands attention, so that it does not tire the listener over a long time. No drops, no big builds, no sudden loud accents. Even loudness throughout, with plenty of space in the mid frequencies. Designed as a seamless loop: the last bar leads straight back into the first bar with the same chords and tempo. No vocals, no lyrics, no fade-out, no reverb tail at the end. Length about 150 seconds.
```

**Negative prompt / exclude**

```
vocals, singing, lyrics, speech, guitar, orchestra, brass, dubstep drop, big build-up, heavy bass, loud accents, distortion, fade out, long silence
```

**Making the loop clean (if the tool does not loop by itself)**

- Prefer a tool or mode that has a loop or "seamless" option. If it has none, generate several takes and choose the one whose end sits closest to its beginning in chord and tempo.
- Check the wrap in an audio editor: select the last 2 bars plus the first 2 bars and play across the join. If there is a click, trim to the nearest zero crossing or apply a very short (5 to 20 ms) crossfade at the join. If there is a gap, trim the silence at the start and the end so both sit on bar lines.
- Do not loop by cross-fading long overlaps: that blurs the rhythm.
- If only MP3 is available, trim by ear at the nearest bar line and test the wrap in the game. MP3 encoders add padding at the start and the end, which can leave a small gap at the join. If that happens, convert the trimmed file to WAV before importing it.

## 5. Prompt 3: Victory jingle

| Item | Requirement |
| --- | --- |
| File | `Assets/_Project/Audio/Music/VictoryJingle.wav` |
| Length | 5 to 8 seconds, including a natural, short ending tail of up to about 1 second. |
| Loop | **No loop.** One-shot. It plays once when the winner screen appears. |
| Loop points | None. The file starts on the first beat (no leading silence) and ends with a clean decay to silence. |
| Tempo / key | Any tempo that feels triumphant (about 110 to 125 BPM). The key does not need to match the loop, because the in-game loop fades out before the jingle plays. A major-leaning key is allowed here. |
| Intensity | The brightest moment in the soundtrack, but at a similar loudness (about -14 LUFS) to the menu theme. |

**Ready-to-paste prompt**

```
Short instrumental victory jingle for a sci-fi space card game, 6 seconds, about 120 BPM. Bright analog synth fanfare with a rising arpeggio, a confident lead melody, shimmering bell and glass tones, a punchy electronic kick on the beat and a satisfying final chord that rings out and fades naturally. Triumphant, rewarding and playful, with a cool neon synthwave sound, like winning a jackpot on an arcade machine in space. Starts immediately on the first beat with no silence before it. One-shot, not a loop. No vocals, no lyrics, no spoken words. Length 6 seconds.
```

**Negative prompt / exclude**

```
vocals, singing, lyrics, speech, orchestra, brass fanfare, guitar, long intro, silence at the start, looping
```

## 6. Choosing a tool whose licence allows commercial use

The game is a portfolio project today, but it may be published on itch.io, Steam or the web, and the owner may sell or monetise it. Pick the tool so that this stays possible.

### What to check before generating

Licence terms and plans for AI music tools change often. **Read the current terms and the plan page on the day you generate, and do not rely on this document or on anything remembered about a tool.** Check these points:

1. **Commercial use of the output on your plan.** Many tools allow commercial use only on paid plans, and free plans often restrict output to non-commercial use or require credit. Confirm which plan you are on at the moment of generation.
2. **Who owns the output, and under what terms.** Some services give the paying user ownership or a broad licence of the output; others give only a licence while keeping ownership. A licence that allows use in a game, in a product sold to the public, and in web builds is what you need.
3. **Which terms apply to a track already generated.** Some services state that the terms in force when a track was generated keep applying to it, even after you cancel or after the terms change; others do not. Find out which applies. If a tool says you must keep subscribing to keep the licence, avoid it.
4. **Attribution.** Note whether credit is required. The credits screen lists every source anyway, so credit is harmless, but a "credit required" free tier is often a sign of a non-commercial plan.
5. **Training data and indemnity.** Some tools say what their model was trained on (licensed or rights-cleared material) and some offer legal protection on business plans. Prefer tools that are open about training data. No tool can promise that a result is free from claims, and copyright protection for AI-generated music is itself uncertain and differs from country to country. This is a reason to keep records, not a reason to avoid the project.
6. **Content ID and re-uploads.** If you plan to upload gameplay video, check whether the tool's output can trigger automatic copyright claims on video platforms, and keep your proof of licence available.
7. **Open-weight models.** Models you run yourself have their own licences. Some forbid commercial use, some allow it with limits. Read the model licence file, not just the repository page, and check what the model card says about training data.

### Records to keep (needed for the credits screen)

For each of the three tracks, write down:

- Tool and version or model name.
- Plan name at the time (for example "paid plan with commercial use").
- Date of generation, and a screenshot or PDF of the terms and the plan page on that date.
- The exact prompt used (copy it from this book or note the edit).
- The tool's own track or generation ID, if shown.

Put this in the ticket #248 comment. The credits screen needs the source and licence line for each track; the full record is for the owner's protection.

### What not to do

- Do not use music from a tool's free or trial plan unless its terms explicitly allow commercial use.
- Do not use a tool whose terms forbid use in games or in distributed software.
- Do not upload a copyrighted song, a recording or a named artist's track as a reference.
- Do not mix in samples, loops or melodies from other sources without a licence listed for each.
- Do not edit a track so heavily that you can no longer say where it came from.

### If no tool fits

Fall back to a clearly licensed human-made source: a CC0 or public-domain music library, or a commissioned track under a written licence. These are slower but carry no tool-terms risk. CC0 tracks do not need credit, but the credits screen should list them anyway.

## 7. Prompt hygiene

- Describe the sound, not an artist. Do not name bands, composers, games or films in the prompts ("in the style of ..." is not allowed). The prompts above use genre and instrument words only.
- Keep the prompts in English.
- If a tool has a character limit, shorten in this order: the mood sentence first, then the instrument list. Keep the tempo, length, "instrumental", "seamless loop" or "one-shot", and the end-of-track requirements, because the loop and the jingle depend on them.
- Generate several takes per prompt (4 to 8) and pick the one that loops best (in-game loop) or sounds the most memorable (menu theme). Keep the other takes outside the repository.

## 8. Hand-off checklist (ticket #248)

- [ ] `MenuTheme` is 90 to 120 s, loops cleanly, and is in `Assets/_Project/Audio/Music/`.
- [ ] `GameLoop` is 120 to 180 s, loops with no click or gap, calm, and is in the same folder.
- [ ] `VictoryJingle` is 5 to 8 s, one-shot, no leading silence, and is in the same folder.
- [ ] All three are instrumental, 44.1 kHz stereo, below about 30 MB each.
- [ ] Tool, plan, date, prompt and terms are recorded for each track.
- [ ] Menu theme and in-game loop share a key (or relative key) and a similar tempo, so the crossfade sounds natural.
