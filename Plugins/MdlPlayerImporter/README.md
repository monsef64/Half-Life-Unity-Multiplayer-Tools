# Half-Life MDL Player Importer

A standalone Unity plugin for importing GoldSrc (Half-Life 1 / Counter-Strike 1.6 / Team Fortress Classic / Opposing Force) player `.mdl` v10 models with skeletal animations, textures, and materials using Unity's **Legacy Diffuse** shader.

## Features

- **GoldSrc `.mdl` v10 Importer (`ScriptedImporter`)**: Drop `.mdl` player models directly into your Unity project and instantiate them as prefabs.
- **Full Skeletal Animations**:
  - Decompresses GoldSrc RLE bone channels (`mstudioanim_t`) into Unity `AnimationClip`s.
  - Supports both **Legacy** (`Animation` component, ready to play out of the box) and **Generic** (`Animator` + Generic `Avatar`) modes.
  - Supports external sequence group files (`*01.mdl`, `*02.mdl`, ...).
  - Optional root motion stripping (`STUDIO_X/Y/Z` on the motion bone) so run/walk clips stay centered on your multiplayer character controller.
  - Imports MDL sequence events as `AnimationEvent`s.
- **Textures & Legacy Diffuse Materials**:
  - Converts 8-bit paletted GoldSrc textures (embedded or external `*T.mdl`) into `Texture2D` assets.
  - Creates `Material` assets using Unity's **`Legacy Shaders/Diffuse`** shader (and **`Legacy Shaders/Transparent/Cutout/Diffuse`** for `Masked` / `Alpha` palette index 255 textures, configurable in the inspector).
  - Supports multiple MDL skin families (`skinFamily`).
- **Player Model Extras**:
  - Bodyparts / bodygroup variants (imports variant 0 active and extra variants inactive, with optional `MdlBodyGroupController` runtime helper).
  - Hitboxes imported as bone-attached `BoxCollider`s (trigger by default).
  - Attachment points imported as child `Transform`s on their target bones.
  - **Optional Player `p_weapons` Attachment** *(off by default)*: Imports selected `p_*.mdl` world weapon models in Half-Life game slot order (`p_crowbar`, `p_9mmhandgun`, `p_357`, `p_9mmAR`, `p_shotgun`, `p_crossbow`, `p_rpg`, `p_gauss`, `p_egon`, `p_hgun`, `p_grenade`, `p_satchel`, `p_tripmine`, `p_squeak`, plus mod weapons), aligning them via GoldSrc `StudioMergeBones` bone matching onto `Bip01 R Hand/Weapons` with only the first weapon active initially.
  - **Optional Viewmodel `v_weapons` Attachment** *(off by default)*: Imports selected `v_*.mdl` first-person viewmodels positioned at the player's eye/view origin (`VEC_VIEW = 28`, `view->origin[2] -= 1`), posed to `idle` and ready for first-person rendering.
- **MDL Import Settings Window (`Half-Life Tools > MDL Import Settings`)**: Configure persistent default `.mdl` import options and select which `p_weapons` and `v_weapons` to import via per-weapon checkboxes.
- **Player Setup Window (`Half-Life Tools > Player Setup`)**: Sets up a Player into the active scene as `Root > PlayerModel` (`localPosition.y = 1` to align feet to `Root`) from an existing prefab or `.mdl` file, creates a **First-Person Camera for `v_weapons`** at player eye height (`nearClipPlane = 0.01`) with optional `ViewModels` parenting, and optionally attaches `MdlPlayerSkinSwapper` on `Root`.
- **Player Skin Swapper (`MdlPlayerSkinSwapper` + `Half-Life Tools > Skin Swapper`)**: Runtime component (attachable on `Root` or `PlayerModel`) and Editor tool that swaps character skins/models across imported player prefabs by rebinding `SkinnedMeshRenderer` bones by name to the active `Armature` without breaking bones, animations, hitboxes, or attached weapons.

## Installation

### Option 1: Unity Package Manager (Git URL)
In Unity, open **Window → Package Manager → + → Add package from git URL...** and enter:
```
https://github.com/monsef64/Half-Life-Unity-Multiplayer-Tools.git?path=/Plugins/MdlPlayerImporter
```

### Option 2: Copy Plugin Folder
Copy the `Plugins/MdlPlayerImporter` folder into your Unity project's `Assets/Plugins/` (or `Assets/HalfLifeTools/`) directory.

## Usage

### Option A: Menu Bar Window (**Half-Life Tools > Model Importer**)
1. Open **Half-Life Tools → Model Importer** from the Unity top menu bar.
2. Click **Browse...** (or drag and drop a `.mdl` file into the window) to pick any GoldSrc `.mdl` file from disk or your project.
3. Configure the options:
   - **Include Animations** *(on by default)*: Imports all skeletal animation sequences (and `*01.mdl` sequence groups).
   - **Generate Hitboxes** *(off by default)*: Imports MDL hitboxes as bone-attached `BoxCollider`s.
4. Click **Import Model** to generate editable Textures, Legacy Diffuse Materials, Meshes, Animations, and a `.prefab` inside your chosen `Assets/` output folder.

### Option B: Direct `.mdl` Asset Import
1. Place your player `.mdl` file (along with any companion `*T.mdl` or `*01.mdl` files) inside your Unity project's `Assets/` folder.
2. Select the imported `.mdl` asset in the **Project** window to configure import options in the **Inspector**:
   - **Scale**: Defaults to `0.0254` (GoldSrc inches to Unity meters).
   - **Skin Family**: Selects which MDL skin family to apply.
   - **Include Animations / Animation Mode**: Toggle animations or switch between `Legacy` (`Animation`) and `Generic` (`Animator` + Generic `Avatar`).
   - **Zero Motion Bone Movement**: Keeps walk/run cycles centered in place for multiplayer movement controllers.
   - **Cutout Diffuse For Masked Textures**: Uses `Legacy Shaders/Transparent/Cutout/Diffuse` for masked/alpha textures; uncheck to use `Legacy Shaders/Diffuse` for every material.
   - **Generate Hitboxes**: Optional hitbox `BoxCollider`s on target bones.
3. Drag the imported prefab into your scene.

### Runtime Loading (Optional)
You can also load `.mdl` files at runtime from disk or streams using `MdlV10Parser` and `MdlPlayerModelBuilder`:

```csharp
using HalfLifeTools.MdlPlayerImporter.Mdl;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEngine;

var parser = new MdlV10Parser();
MdlData data = parser.Parse("/path/to/player.mdl");

var options = new MdlImportOptions
{
    animationMode = MdlAnimationMode.Legacy,
    useCutoutForMaskedTextures = true
};

MdlBuildResult result = MdlPlayerModelBuilder.Build(data, options);
GameObject playerModel = result.Root;
```
