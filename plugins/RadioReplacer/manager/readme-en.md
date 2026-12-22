Replaces the in-game radio with your own music. The replacement is local to your game. Other players hear the original radio.

---

## Music folders

After the first launch, these folders appear in the game directory.

```
BepInEx/plugins/RadioReplacer/
├── tracks_1/
├── tracks_2/
├── tracks_3/
├── tracks_4/
└── tracks_5/
```

Each folder corresponds to one in-game radio station. Supported formats are `.ogg` and `.wav`.

Drop music files into the appropriate folder and the mod will pick them up automatically.

---

## Usage

1. Add tracks to the `tracks_1` through `tracks_5` folders.
2. Launch the game and get into a vehicle.
3. Choose a radio station and replace its tracks with your own.
4. Close the menu to apply the change immediately.

---

## Notes

- Only you can hear the replacement tracks.
- Adding more files to a folder gives that station more tracks.
- An empty folder leaves the station playing its original music.
- Long tracks are supported with no file size limit.

Requires BigCityLegacy 1.5.0 or later.

Alt+M opens the radio station editor. You can change the shortcuts in the plugin’s settings in Plugin Manager.
