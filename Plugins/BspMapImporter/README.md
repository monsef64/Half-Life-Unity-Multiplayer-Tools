# Half-Life BSP Map Importer (`Plugins/BspMapImporter`)

Standalone Unity plugin for importing GoldSrc (Half-Life 1) `.bsp` (v30) maps with exact baked lightmaps, WAD3 textures, 6-sided skyboxes, brush/point entities, and optional `.mdl` entity models.

## Features

- **GoldSrc BSP v30 Geometry**: Parses worldspawn (`model 0`), brush entities (`*1..*N`), planes, edges, faces, and surface extents in Unity coordinates (`1 GoldSrc unit = 0.0254 m`).
- **Exact Baked Lightmaps**: Extracts `LUMP_LIGHTING` RGB lightmaps using GoldSrc `CalcFaceExtents` (`floor(min/16)` / `ceil(max/16)`), packs them into padded RGB24 atlases (`UV2`), and renders them with Built-in RP `HalfLifeTools/GoldSrcLightmapped` and `HalfLifeTools/GoldSrcLightmappedCutout` shaders (`2.0x` GoldSrc overbright).
- **Embedded & External WAD3 Textures**: Reads embedded BSP miptex textures and automatically searches external `.wad` archives referenced in `worldspawn`'s `wad` property (including `{` masked alpha cutouts, `!` water surfaces, `sky`, `clip`, and `aaatrigger` tool brushes).
- **6-Sided Skyboxes**: Loads `gfx/env/<skyname>{ft,bk,lf,rt,up,dn}.{tga,bmp}` into a Unity `Skybox/6 Sided` material.
- **Full Entity Support (`LUMP_ENTITIES`)**: Imports every brush and point entity (`trigger_*` trigger colliders, `clip` colliders, `SkyCollider`, optional `BspEntity` `MonoBehaviour` metadata via **Include Bsp Entity script** — off by default), and optional `.mdl` entity visuals (when `MdlPlayerImporter` is installed).
- **Half-Life Settings & Map Settings Windows**: Configure your Half-Life installation folder and active mod (`valve`, `cstrike`, etc.) under **Half-Life Tools > Settings**, and persistent default BSP import options (including **Include Bsp Entity script**) under **Half-Life Tools > BSP Map Import Settings**.

## Usage

1. Install via Unity Package Manager (**Add package from git URL...**):
   ```
   https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/BspMapImporter
   ```
   Or copy `Plugins/BspMapImporter` into your Unity project's `Assets/` folder.
2. Open **Half-Life Tools > Settings** and select your Half-Life installation folder and mod folder (e.g. `valve`, `cstrike`).
3. Open **Half-Life Tools > BSP Map Importer** to import any `.bsp` file from disk into your active scene and/or save as a Prefab + assets, or place a `.bsp` file directly inside `Assets/` to import via Unity's `ScriptedImporter`.
