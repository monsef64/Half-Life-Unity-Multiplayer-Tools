# Half-Life-Unity-Multiplayer-Tools

Modular Unity and Godot 4 plugins and tools for recreating Half-Life multiplayer.

Each Unity plugin lives in its own self-contained folder under `Plugins/` with independent `.asmdef` assemblies and a `package.json` manifest, and the Godot 4 addon lives under `Godot/addons/halflife_tools/`.

## Unity Plugins

| Plugin | Folder | Description |
| --- | --- | --- |
| **MDL Player Importer** | [`Plugins/MdlPlayerImporter`](Plugins/MdlPlayerImporter) | Imports GoldSrc (Half-Life 1) `.mdl` v10 player models with skeletal animations, hitboxes, attachments, bodygroups, and materials using Unity's **Legacy Diffuse** shader. |
| **BSP Map Importer** | [`Plugins/BspMapImporter`](Plugins/BspMapImporter) | Imports GoldSrc (Half-Life 1) `.bsp` v30 maps with exact baked lightmaps, embedded/external WAD3 textures, 6-sided skyboxes, light brushes, occlusion chunks, all brush/point entities, and **Half-Life Tools > Settings** integration. |

## Godot 4 Addon

| Plugin | Folder | Description |
| --- | --- | --- |
| **Half-Life Tools** | [`Godot/addons/halflife_tools`](Godot/addons/halflife_tools) | Pure GDScript Godot 4.2+ addon combining `.mdl` v10 model importing (`Skeleton3D`, `AnimationPlayer`, hitboxes, attachments, bodygroups) and `.bsp` v30 map importing (baked lightmaps, WAD3 textures, 6-sided skyboxes, light brushes, 3D chunk splitting + `ArrayOccluder3D` occlusion culling, entities, and `.mdl` props). |

## Installing in Unity

You can install any Unity plugin individually via Unity Package Manager (**Add package from git URL...**) using the `?path=` query parameter, for example:

```
https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/MdlPlayerImporter
```

```
https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/BspMapImporter
```

Or copy the specific plugin folder from `Plugins/<PluginName>` directly into your Unity project's `Assets/` folder.

## Installing in Godot 4

Copy `Godot/addons/halflife_tools` into your Godot project at `res://addons/halflife_tools`, then enable **Half-Life Tools** in **Project > Project Settings > Plugins**. See [`Godot/addons/halflife_tools/README.md`](Godot/addons/halflife_tools/README.md) for details.

## License

MIT — see [LICENSE](LICENSE).
