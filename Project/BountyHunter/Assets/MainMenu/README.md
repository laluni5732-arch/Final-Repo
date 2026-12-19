# Main Menu (home screen, save game, options, pause)

Everything is built in code (uGUI) in the same neon style as the HUD and devices. Namespace `GameMenu`.

## Home screen
Scene: `Assets/MainMenu/Scenes/MainMenu.unity` (first scene in the build).

- **Continue**: loads your save. Shows when you last saved, play time, and your signed-in account and balance. Greyed out when there is no save.
- **New Game**: starts fresh. If there is any progress it asks first: New Game erases the save **and** the city network accounts (bank balance, bounty contracts). To keep accounts between games, set `GameFlow.NewGameErasesAccounts = false`.
- **Options**, **Quit**.
- Keyboard: Up/Down (or W/S), Enter, Esc.

Title, tagline, game scene and slideshow timing are on the **Main Menu** object (`MainMenuController`) in that scene.

## Background images
Put `.png` / `.jpg` files in **`Assets/MainMenu/Resources/MenuBackgrounds`**.
One image is always shown; several cross-fade in file-name order (or shuffled), `secondsPerImage` each.
With no images, `Resources/MainMenu/DefaultBackground.png` is used. New images get good import settings
automatically (full size, no mipmaps, no power-of-two scaling).

## Background music
The home screen, Options and the hunter select screen play a looping track that fades in when the menu opens and
fades out when a game starts loading (it starts again from the top when you come back to the menu).

**To change it, replace `Assets/MainMenu/Resources/Music/MainMenuMusic.wav`** with any audio file Unity imports
(`.wav`, `.ogg`, `.mp3`, ...). Keep the name `MainMenuMusic` (any extension), or drop a file with another name into
that folder and delete the old one: the first track in the folder (by name) plays when there's no `MainMenuMusic`.
Files in that folder import as streamed Vorbis automatically (they don't sit decompressed in memory). It loops, so a
track that ends where it starts sounds best. Volume: Options ▸ Audio ▸ Music Volume. The default track is an
original synth loop made for the game (85 s, A minor, 90 BPM). Code: `MenuMusic` (`MainMenuController` registers itself).

## Saving
`savegame.json` in `Application.persistentDataPath` (Tools ▸ Main Menu ▸ Show Save Files). It stores position,
facing, health, flashlight, the whole inventory (hotbar, main, backpacks and what's inside them, rounds in each
magazine, selected slot), play time, the signed-in account and the tracked bounty. Money and contracts are on the
account (`city_network_accounts.json`), which the save signs back into.

The game saves: right after a New Game starts, every 2 minutes of play (`GameFlow.AutosaveSeconds`), from the
pause menu, when you go back to the menu, and when the game closes. If the saved spot is blocked or mid-air
(e.g. inside the moving elevator) you start at the apartment spawn instead.

Items are found again by asset name through `Resources/MainMenu/SaveItemCatalog`, which the editor keeps up to
date automatically. Renaming an item asset makes old saves drop that item.

## Options (saved to `settings.json`, re-applied every launch)
- Display: window mode, resolution, V-Sync, frame rate limit (resolution/window only apply in a built game).
- Graphics: quality preset, anti-aliasing, field of view, brightness, bloom.
- Audio: master volume, music volume (main menu), effects volume, voice volume, spoken dialogue, tutorial voice
  guide, mute when unfocused.
- Controls: mouse sensitivity, invert Y, and **key bindings**: every gameplay key (on foot and in a car) has a
  primary and a secondary key. Click a key box, then press the new key or mouse button (Esc cancels, Backspace
  clears it). A key taken from another action used at the same time moves off that action (the Options footer
  says which; unbound actions show in red). Esc and 1-0 stay fixed. **Reset Key Bindings** puts the defaults back.
  Bindings live in `SettingsData.keyBindings`; code reads them through `CyberpunkCity.Keybinds`
  (`Held` / `Down` / `Up` / `Name`), so new gameplay keys get an entry in `Keybinds` and become rebindable.
- Interface: minimap, FPS counter. (The on-screen control hints were removed; the keys are on Options ▸ Controls.)

To add one: add a field to `SettingsData`, apply it in `GameSettings.ApplyRuntime` (global) or
`SettingsRuntime.ApplyToPlayer` (camera / player), and add a row in `OptionsPanel`.

## Pause menu
Esc in game (when no inventory / laptop / shop is open): Resume, Save Game, Options, Main Menu (saves first),
Quit Game (saves first). Time and world sounds stop while paused. Menus make no button or open/close sounds.

## Alt-tab
The game keeps running **and drawing** when its window loses focus (`Application.runInBackground`, also on in Player
Settings), so it never freezes on screen and then jumps ahead when you come back. Options ▸ Gameplay ▸ **Pause When
Tabbed Out** opens the pause menu instead when you switch away (solo only; co-op worlds keep going), and
Options ▸ Audio ▸ Mute When Unfocused silences it while you're away.

## Editor
- **Tools ▸ Main Menu ▸ Play Mode Starts From Main Menu** (on by default): pressing Play in any scene starts on
  the home screen. Turn it off to play the city scene directly; it then continues your save if there is one.
- Rebuild Main Menu Scene, Show Backgrounds Folder, Show Save Files, Delete Saved Game, Reset Settings.
