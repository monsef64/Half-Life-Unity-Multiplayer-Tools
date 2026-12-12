# Half-Life-Unity-Multiplayer-Tools

Modular Unity plugins and tools for recreating Half-Life multiplayer in Unity.

Each plugin lives in its own self-contained folder under `Plugins/` with independent `.asmdef` assemblies and a `package.json` manifest so additional plugins can be added cleanly over time.

## Plugins

| Plugin | Folder | Description |
| --- | --- | --- |
| **MDL Player Importer** | [`Plugins/MdlPlayerImporter`](Plugins/MdlPlayerImporter) | Imports GoldSrc (Half-Life 1) `.mdl` v10 player models with skeletal animations, hitboxes, attachments, bodygroups, and materials using Unity's **Legacy Diffuse** shader. |
| **BSP Map Importer** | [`Plugins/BspMapImporter`](Plugins/BspMapImporter) | Imports GoldSrc (Half-Life 1) `.bsp` v30 maps with exact baked lightmaps, embedded/external WAD3 textures, 6-sided skyboxes, all brush/point entities, and **Half-Life Tools > Settings** integration. |

## Installing a Plugin in Unity

You can install any plugin individually via Unity Package Manager (**Add package from git URL...**) using the `?path=` query parameter, for example:

```
https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/MdlPlayerImporter
```

```
https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/BspMapImporter
```

Or copy the specific plugin folder from `Plugins/<PluginName>` directly into your Unity project's `Assets/` folder.

## License

MIT — see [LICENSE](LICENSE).
