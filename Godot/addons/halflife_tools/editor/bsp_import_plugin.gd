@tool
class_name BspImportPlugin
extends EditorImportPlugin

## Native Godot 4 EditorImportPlugin for GoldSrc (.bsp v30) maps placed inside res://.


func _get_importer_name() -> String:
	return "halflife_tools.bsp"


func _get_visible_name() -> String:
	return "GoldSrc BSP Map"


func _get_recognized_extensions() -> PackedStringArray:
	return PackedStringArray(["bsp"])


func _get_save_extension() -> String:
	return "scn"


func _get_resource_type() -> String:
	return "PackedScene"


func _get_preset_count() -> int:
	return 1


func _get_preset_name(preset_index: int) -> String:
	return "Default"


func _get_priority() -> float:
	return 1.0


func _get_import_order() -> int:
	return 0


func _get_import_options(_path: String, _preset_index: int) -> Array[Dictionary]:
	HalfLifeToolsSettings.ensure_defaults()
	var defs := HalfLifeToolsSettings.get_bsp_import_settings()
	return [
		{"name": "scale", "default_value": float(defs.get("scale", GoldSrcCoordinates.DEFAULT_SCALE)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "0.001,10.0,0.0001"},
		{"name": "hide_sky_brushes", "default_value": bool(defs.get("hide_sky_brushes", true))},
		{"name": "generate_colliders", "default_value": bool(defs.get("generate_colliders", true))},
		{"name": "generate_clip_colliders", "default_value": bool(defs.get("generate_clip_colliders", true))},
		{"name": "illusionary_collider_mode", "default_value": int(defs.get("illusionary_collider_mode", 0)), "property_hint": PROPERTY_HINT_ENUM, "hint_string": "Solid,Trigger,None"},
		{"name": "split_world_for_occlusion_culling", "default_value": bool(defs.get("split_world_for_occlusion_culling", true))},
		{"name": "world_chunk_size", "default_value": float(defs.get("world_chunk_size", 16.0)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "4.0,64.0,1.0"},
		{"name": "generate_occluders_for_occlusion_culling", "default_value": bool(defs.get("generate_occluders_for_occlusion_culling", false))},
		{"name": "import_lightmaps", "default_value": bool(defs.get("import_lightmaps", true))},
		{"name": "lightmap_atlas_size", "default_value": int(defs.get("lightmap_atlas_size", 2048)), "property_hint": PROPERTY_HINT_ENUM, "hint_string": "512:512,1024:1024,2048:2048,4096:4096"},
		{"name": "lightmap_overbright", "default_value": float(defs.get("lightmap_overbright", 2.0)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "0.5,4.0,0.1"},
		{"name": "dynamic_light_weight", "default_value": float(defs.get("dynamic_light_weight", 0.25)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "0.0,1.0,0.05"},
		{"name": "texture_filter_mode", "default_value": int(defs.get("texture_filter_mode", 0)), "property_hint": PROPERTY_HINT_ENUM, "hint_string": "Bilinear,Point"},
		{"name": "import_skybox", "default_value": bool(defs.get("import_skybox", true))},
		{"name": "apply_skybox_to_world_environment", "default_value": bool(defs.get("apply_skybox_to_world_environment", true))},
		{"name": "create_lights_for_light_brushes", "default_value": bool(defs.get("create_lights_for_light_brushes", true))},
		{"name": "light_brush_intensity", "default_value": float(defs.get("light_brush_intensity", 1.0)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "0.1,4.0,0.1"},
		{"name": "import_entities", "default_value": bool(defs.get("import_entities", true))},
		{"name": "include_bsp_entity_script", "default_value": bool(defs.get("include_bsp_entity_script", false))},
		{"name": "create_lights_for_light_entities", "default_value": bool(defs.get("create_lights_for_light_entities", false))},
		{"name": "import_entity_models", "default_value": bool(defs.get("import_entity_models", true))},
		{"name": "import_entity_model_animations", "default_value": bool(defs.get("import_entity_model_animations", false))},
	]


func _get_option_visibility(_path: String, _option_name: StringName, _options: Dictionary) -> bool:
	return true


func _import(source_file: String, save_path: String, options: Dictionary, _platform_variants: Array[String], _gen_files: Array[String]) -> Error:
	var abs_path := ProjectSettings.globalize_path(source_file)
	var search_folders := HalfLifeToolsSettings.get_search_folders_for_current_config(abs_path)
	var bsp_data := BspV30Parser.parse_file(abs_path, search_folders)
	if bsp_data.is_empty():
		return ERR_PARSE_ERROR

	var missing_tex: Array = bsp_data.get("missing_textures", [])
	if not missing_tex.is_empty():
		push_warning("[Half-Life Tools] '%s' has %d missing external WAD texture(s). Configure your Half-Life folder under Project > Tools > Half-Life Tools > Settings... or place the required .wad files next to the .bsp." % [source_file, missing_tex.size()])

	var resolver := HalfLifeToolsSettings.make_bsp_resolver(abs_path)
	var build_res := BspMapBuilder.build(bsp_data, options, resolver)
	var root: Node3D = build_res.get("root", null)
	if root == null:
		return ERR_CANT_CREATE

	HalfLifeToolsSettings.set_owner_recursive(root, root)
	var packed := PackedScene.new()
	var err := packed.pack(root)
	root.free()
	if err != OK:
		return err

	return ResourceSaver.save(packed, "%s.%s" % [save_path, _get_save_extension()])
