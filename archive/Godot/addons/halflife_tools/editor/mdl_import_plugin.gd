@tool
class_name MdlImportPlugin
extends EditorImportPlugin

## Native Godot 4 EditorImportPlugin for GoldSrc (.mdl) files placed inside res://.


func _get_importer_name() -> String:
	return "halflife_tools.mdl"


func _get_visible_name() -> String:
	return "GoldSrc MDL Model"


func _get_recognized_extensions() -> PackedStringArray:
	return PackedStringArray(["mdl"])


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
	var defs := HalfLifeToolsSettings.get_mdl_import_settings()
	return [
		{"name": "scale", "default_value": float(defs.get("scale", GoldSrcCoordinates.DEFAULT_SCALE)), "property_hint": PROPERTY_HINT_RANGE, "hint_string": "0.001,10.0,0.0001"},
		{"name": "skin_family", "default_value": int(defs.get("skin_family", 0))},
		{"name": "only_default_bodypart_models", "default_value": bool(defs.get("only_default_bodypart_models", false))},
		{"name": "import_animations", "default_value": bool(defs.get("import_animations", true))},
		{"name": "zero_motion_bone_movement", "default_value": bool(defs.get("zero_motion_bone_movement", true))},
		{"name": "import_animation_events", "default_value": bool(defs.get("import_animation_events", true))},
		{"name": "use_cutout_for_masked_textures", "default_value": bool(defs.get("use_cutout_for_masked_textures", true))},
		{"name": "texture_filter_mode", "default_value": int(defs.get("texture_filter_mode", 0)), "property_hint": PROPERTY_HINT_ENUM, "hint_string": "Auto,Point,Bilinear"},
		{"name": "import_hitboxes", "default_value": bool(defs.get("import_hitboxes", true))},
		{"name": "hitbox_colliders_as_triggers", "default_value": bool(defs.get("hitbox_colliders_as_triggers", true))},
		{"name": "import_attachments", "default_value": bool(defs.get("import_attachments", true))},
		{"name": "import_player_weapons", "default_value": bool(defs.get("import_player_weapons", false))},
	]


func _get_option_visibility(_path: String, _option_name: StringName, _options: Dictionary) -> bool:
	return true


func _import(source_file: String, save_path: String, options: Dictionary, _platform_variants: Array[String], _gen_files: Array[String]) -> Error:
	var abs_path := ProjectSettings.globalize_path(source_file)
	var data := MdlV10Parser.parse_file(abs_path)
	if data.is_empty():
		return ERR_PARSE_ERROR

	if data.get("is_sequence_group_file", false):
		# Companion sequence-group *01.mdl file: emit empty placeholder scene cleanly
		var placeholder := Node3D.new()
		placeholder.name = source_file.get_file().get_basename()
		var p_scene := PackedScene.new()
		p_scene.pack(placeholder)
		placeholder.free()
		return ResourceSaver.save(p_scene, "%s.%s" % [save_path, _get_save_extension()])

	var build_opts := options.duplicate()
	if bool(build_opts.get("import_player_weapons", false)):
		var defs := HalfLifeToolsSettings.get_mdl_import_settings()
		var sel_weapons: PackedStringArray = defs.get("selected_p_weapons", HalfLifeToolsSettings.default_p_weapon_ids())
		build_opts["p_weapon_files"] = HalfLifeToolsSettings.resolve_selected_p_weapon_entries(sel_weapons, abs_path)

	var build_res := MdlPlayerModelBuilder.build(data, build_opts)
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
