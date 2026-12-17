# Half-Life-Unity-Tools

Modular Unity plugins and tools for recreating Half-Life multiplayer.

Each Unity plugin lives in its own self-contained folder under `Plugins/` with independent `.asmdef` assemblies and a `package.json` manifest. *(Legacy Godot 4 addon files have been moved to `archive/Godot/`.)*

## Unity Plugins

| Plugin | Folder | Description |
| --- | --- | --- |
| **MDL Player Importer** | [`Plugins/MdlPlayerImporter`](Plugins/MdlPlayerImporter) | Imports GoldSrc (Half-Life 1) `.mdl` v10 player models with skeletal animations, hitboxes, attachments, bodygroups, optional **`p_weapons`** & first-person **`v_weapons`**, **MDL Import Settings**, **Player Setup** (`Root > PlayerModel` at `Y=1` + `v_weapons` Camera), **Skin Swapper** (bone-safe skin switching on `Root`), and **Legacy Diffuse** materials. |
| **BSP Map Importer** | [`Plugins/BspMapImporter`](Plugins/BspMapImporter) | Imports GoldSrc (Half-Life 1) `.bsp` v30 maps with exact baked lightmaps, embedded/external WAD3 textures, 6-sided skyboxes, light brushes, occlusion chunks, entities (with optional **Include Bsp Entity script**, off by default), **Half-Life Tools > Settings**, and **Half-Life Tools > BSP Map Import Settings**. |

## Installing in Unity

You can install any Unity plugin individually via Unity Package Manager (**Add package from git URL...**) using the `?path=` query parameter:

```
https://github.com/monsef64/Half-Life-Unity-Tools.git?path=/Plugins/MdlPlayerImporter
```

```
https://github.com/monsef64/Half-Life-Unity-Tools.git?path=/Plugins/BspMapImporter
```

Or copy the specific plugin folder from `Plugins/<PluginName>` directly into your Unity project's `Assets/` folder.

## License

MIT — see [LICENSE](LICENSE).
