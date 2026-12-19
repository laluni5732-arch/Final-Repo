# Minimap

A circular minimap in the top-right corner. The default player gets one automatically
(`CityPlayerController.CreateDefault`). For your own player prefab, add the **Minimap** component.

## What it shows

- The city from above: roads, sidewalks and buildings (brighter = taller, with cyan outlines). The map is
  **scanned from the scene's colliders** when play starts (about 2 seconds, in the background), so it always
  matches the generated city and needs no setup. It rescans automatically if the city is regenerated.
- The player arrow with a view cone. The map turns with you; **N** on the rim points north, and the heading is
  shown under the map.
- Markers: **$** shop kiosks, **H** home (the apartment laptop), and the **tracked bounty** (red diamond, amber
  once it has dropped its proof). The tracked bounty stays pinned to the rim when it's out of range.
- **-** / **=** zoom out / in. The map hides while the laptop, the armband hologram or a shop screen is open.

## Settings (Minimap component)

- **Diameter**, **Margin**: size and position.
- **View Radius**: metres from the centre to the rim (zoom). **Min/Max View Radius** limit the zoom keys.
- **Rotate With Player**: off = north always up.
- **Auto Bounds**: maps the generated city (core plus one ring of outskirts). Turn it off to set **Bounds Center**
  and **Bounds Size** yourself.
- **Meters Per Pixel**: map sharpness (default 1.25). **Layers**: what the scan sees.

## Your own markers

Add a **Minimap Marker** component to anything (objective, NPC, loot) and pick an icon, colour and an optional
glyph letter. Tick **Clamp To Edge** to keep it on the rim when it's far away. From code:

```csharp
GameHUD.MinimapMarker.Add(gameObject, GameHUD.MinimapIcon.Diamond, Color.green, "!", "Objective", clampToEdge: true);
```

Disable or destroy the object (or the component) to remove the marker. Call `Minimap.Active.Rebake()` after you
build or move level geometry at runtime.
