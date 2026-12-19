# Voices

Every spoken line in the game is an audio file. Each character has their own folder:

```
Assets/Voices/Resources/VoiceLines/<Character>/<first-words-of-the-line>_<code>.ogg
```

For example, `The Collector/since-you-cant-pay-off-your-tab_1a2b3c.ogg`. The code at the end tells apart two lines that start the same way.

`Assets/Voices/VoiceLines.csv` lists every line: character, file, where it's used, and the full text. Open it in Excel or Google Sheets to find a line.

## Replace one line

1. Find the line's file in `VoiceLines.csv` (or in the character's folder).
2. Record or generate your version.
3. Save it under the same name, as `.ogg`, `.wav` or `.mp3`.
4. Put it in the same folder and delete the old `.ogg`. Two files with the same name confuse Unity.

Unity imports it as a small, mono, compressed clip. The baker never overwrites a file you replaced: it remembers what it wrote in `Generator~/baked-files.tsv`.

## Replace a character's whole voice

- **Your own recordings:** replace every file in their folder.
- **A different generated voice:** edit the character's line in `Scripts/VoiceCast.cs`:
  - `neural` is the voice, or a blend of two such as `"am_onyx*0.6+bm_george*0.4"`.
  - `speed` is how fast they talk.
  - `playbackPitch` makes them deeper (below 1) or higher (above 1).
  - `fx` is how they sound: over the armband, robotic, through a helmet and so on.

  Then run **Tools ▸ Voices ▸ Rebake Character Voice…** and pick the character. `fx` and `playbackPitch` apply when a line plays, so changing only those needs no rebake.

## New or changed dialogue

Run **Tools ▸ Voices ▸ Bake Voice Lines**. It makes files for lines that don't have one yet. It finds lines in two places:

- **Script lists:** methods tagged `[VoiceScript]`, which list scripted lines.
- **Heard lines:** any line you heard in Play mode that had no file.

Until a line is baked, Windows speaks it with its built-in voice, so nothing goes silent.

**Tools ▸ Voices ▸ Remove Unused Voice Lines** deletes baked files whose text no longer exists. It never touches your replacements.

## The voice generator

The files are made with Kokoro, a free, offline voice model (Apache-2.0 license, so the audio can ship in a commercial game). It isn't part of the project.

- **Install it:** run **Tools ▸ Voices ▸ Install Voice Generator** once per computer. It installs into `%LOCALAPPDATA%\HelixVoice` (about 700 MB) and nothing system-wide.
- **Use it from another folder:** pick that folder with **Tools ▸ Voices ▸ Choose Voice Generator Folder…**.
- **Don't want it at all?** You only need it to make new files. Replacing files by hand works without it.

## Who sounds like what

| Character | Voice |
|---|---|
| Narrator | deep, unhurried storyteller |
| The Collector | smooth, slow British menace |
| Dr Kalisky | precise, cold British surgeon |
| Hero - Soldier (the father) | gruff, worn, with a faint cyborg edge (no edge in the memories from before the crash) |
| Daughter | young woman, clear, with a faint cyborg edge |
| Daughter (child) | little girl (the memories) |
| Officer Reyes / Juno | firm cop / warm old friend |
| HSC Announcer, HSC Dispatch, HSC Neural OS | corporate hologram, radio dispatcher, system AI |
| Bosses | each named boss has their own voice, matching their gender |
| Enemy - Man/Woman 1–3 | faceless enemies, matching their gender, a few each so a room doesn't sound like one person |
| City - Man/Woman 1–4 | staff, shopkeepers and dealers, matching their gender |

The other playable characters (Doozey, Vampier A Lush, Mousey) have voices in `VoiceCast.cs` too. Their files are made once they're selectable again.
