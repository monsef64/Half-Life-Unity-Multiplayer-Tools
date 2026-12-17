@tool
class_name BspImporterDialog
extends AcceptDialog

## Editor dialog under Project > Tools > Half-Life Tools > BSP Map Importer...
## for importing any GoldSrc (.bsp v30) map from disk into Godot 4.

signal open_settings_requested

var _bsp_path_edit: LineEdit
var _output_dir_edit: LineEdit
var _spawn_in_scene_cb: CheckBox
var _save_scene_cb: CheckBox

var _scale_spin: SpinBox
var _hide_sky_cb: CheckBox
var _gen_colliders_cb: CheckBox
var _gen_clip_cb: CheckBox
var _illusionary_opt: OptionButton

var _split_chunks_cb: CheckBox
var _chunk_size_spin: SpinBox
var _gen_occluders_cb: CheckBox

var _import_lm_cb: CheckBox
var _lm_atlas_opt: OptionButton
var _lm_overbright_spin: SpinBox
var _dyn_light_spin: SpinBox

var _tex_filter_opt: OptionButton
var _import_sky_cb: CheckBox
var _apply_sky_cb: CheckBox

var _light_brushes_cb: CheckBox
var _light_brush_int_spin: SpinBox

var _import_entities_cb: CheckBox
var _include_entity_script_cb: CheckBox
var _lights_for_ents_cb: CheckBox
var _import_ent_mdls_cb: CheckBox
var _import_ent_mdl_anims_cb: CheckBox

var _status_label: Label
var _file_dialog: EditorFileDialog


func _init() -> void:
	title = "Half-Life Tools — BSP Map Importer"
	min_size = Vector2i(560, 680)
	ok_button_text = "Import BSP Map"
	dialog_hide_on_ok = false
	_build_ui()


func _build_ui() -> void:
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(530, 580)
	add_child(scroll)

	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", 6)
	scroll.add_child(vb)

	# Source BSP
	var src_row := HBoxContainer.new()
	vb.add_child(src_row)
	var src_lbl := Label.new()
	src_lbl.text = "BSP File Path:"
	src_lbl.custom_minimum_size = Vector2(160, 0)
	src_row.add_child(src_lbl)
	_bsp_path_edit = LineEdit.new()
	_bsp_path_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_bsp_path_edit.placeholder_text = "Path to .bsp (e.g. crossfire.bsp, de_dust2.bsp)"
	src_row.add_child(_bsp_path_edit)
	var browse_btn := Button.new()
	browse_btn.text = "Browse..."
	browse_btn.pressed.connect(_on_browse_pressed)
	src_row.add_child(browse_btn)

	# Destination
	_spawn_in_scene_cb = CheckBox.new()
	_spawn_in_scene_cb.text = "Spawn in Active Edited Scene"
	_spawn_in_scene_cb.button_pressed = true
	vb.add_child(_spawn_in_scene_cb)

	_save_scene_cb = CheckBox.new()
	_save_scene_cb.text = "Save Scene (.tscn) & Assets"
	_save_scene_cb.button_pressed = true
	vb.add_child(_save_scene_cb)

	var out_row := HBoxContainer.new()
	vb.add_child(out_row)
	var out_lbl := Label.new()
	out_lbl.text = "Output Folder:"
	out_lbl.custom_minimum_size = Vector2(160, 0)
	out_row.add_child(out_lbl)
	_output_dir_edit = LineEdit.new()
	_output_dir_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_output_dir_edit.text = "res://half_life_maps"
	out_row.add_child(_output_dir_edit)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Geometry & Colliders"))

	var scale_row := HBoxContainer.new()
	vb.add_child(scale_row)
	var s_lbl := Label.new()
	s_lbl.text = "Scale (1 unit = 0.0254m):"
	s_lbl.custom_minimum_size = Vector2(210, 0)
	scale_row.add_child(s_lbl)
	_scale_spin = SpinBox.new()
	_scale_spin.min_value = 0.001
	_scale_spin.max_value = 10.0
	_scale_spin.step = 0.0001
	_scale_spin.value = GoldSrcCoordinates.DEFAULT_SCALE
	_scale_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scale_row.add_child(_scale_spin)

	_hide_sky_cb = CheckBox.new()
	_hide_sky_cb.text = "Hide Sky Brushes"
	_hide_sky_cb.button_pressed = true
	vb.add_child(_hide_sky_cb)

	_gen_colliders_cb = CheckBox.new()
	_gen_colliders_cb.text = "Generate World Colliders"
	_gen_colliders_cb.button_pressed = true
	vb.add_child(_gen_colliders_cb)

	_gen_clip_cb = CheckBox.new()
	_gen_clip_cb.text = "Generate Player Clip Colliders"
	_gen_clip_cb.button_pressed = true
	vb.add_child(_gen_clip_cb)

	var ill_row := HBoxContainer.new()
	vb.add_child(ill_row)
	var ill_lbl := Label.new()
	ill_lbl.text = "func_illusionary Colliders:"
	ill_lbl.custom_minimum_size = Vector2(210, 0)
	ill_row.add_child(ill_lbl)
	_illusionary_opt = OptionButton.new()
	_illusionary_opt.add_item("Solid (StaticBody3D)", BspMapBuilder.ILLUSIONARY_SOLID)
	_illusionary_opt.add_item("Trigger (Area3D)", BspMapBuilder.ILLUSIONARY_TRIGGER)
	_illusionary_opt.add_item("None (Non-Solid)", BspMapBuilder.ILLUSIONARY_NONE)
	_illusionary_opt.select(0)
	_illusionary_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ill_row.add_child(_illusionary_opt)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Occlusion Culling & Map Splitting"))

	_split_chunks_cb = CheckBox.new()
	_split_chunks_cb.text = "Split World into 3D Chunks"
	_split_chunks_cb.button_pressed = true
	vb.add_child(_split_chunks_cb)

	var chunk_row := HBoxContainer.new()
	vb.add_child(chunk_row)
	var ch_lbl := Label.new()
	ch_lbl.text = "World Chunk Size (m):"
	ch_lbl.custom_minimum_size = Vector2(210, 0)
	chunk_row.add_child(ch_lbl)
	_chunk_size_spin = SpinBox.new()
	_chunk_size_spin.min_value = 4.0
	_chunk_size_spin.max_value = 64.0
	_chunk_size_spin.step = 1.0
	_chunk_size_spin.value = 16.0
	_chunk_size_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	chunk_row.add_child(_chunk_size_spin)

	_gen_occluders_cb = CheckBox.new()
	_gen_occluders_cb.text = "Generate OccluderInstance3D (Experimental)"
	_gen_occluders_cb.button_pressed = false
	vb.add_child(_gen_occluders_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Exact Baked Lightmaps"))

	_import_lm_cb = CheckBox.new()
	_import_lm_cb.text = "Import BSP Lightmaps"
	_import_lm_cb.button_pressed = true
	vb.add_child(_import_lm_cb)

	var lm_sz_row := HBoxContainer.new()
	vb.add_child(lm_sz_row)
	var lm_lbl := Label.new()
	lm_lbl.text = "Lightmap Atlas Size:"
	lm_lbl.custom_minimum_size = Vector2(210, 0)
	lm_sz_row.add_child(lm_lbl)
	_lm_atlas_opt = OptionButton.new()
	for sz in [512, 1024, 2048, 4096]:
		_lm_atlas_opt.add_item(str(sz), sz)
	_lm_atlas_opt.select(2) # 2048
	_lm_atlas_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lm_sz_row.add_child(_lm_atlas_opt)

	var ob_row := HBoxContainer.new()
	vb.add_child(ob_row)
	var ob_lbl := Label.new()
	ob_lbl.text = "GoldSrc Overbright:"
	ob_lbl.custom_minimum_size = Vector2(210, 0)
	ob_row.add_child(ob_lbl)
	_lm_overbright_spin = SpinBox.new()
	_lm_overbright_spin.min_value = 0.5
	_lm_overbright_spin.max_value = 4.0
	_lm_overbright_spin.step = 0.1
	_lm_overbright_spin.value = 2.0
	_lm_overbright_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ob_row.add_child(_lm_overbright_spin)

	var dl_row := HBoxContainer.new()
	vb.add_child(dl_row)
	var dl_lbl := Label.new()
	dl_lbl.text = "Dynamic Light Weight:"
	dl_lbl.custom_minimum_size = Vector2(210, 0)
	dl_row.add_child(dl_lbl)
	_dyn_light_spin = SpinBox.new()
	_dyn_light_spin.min_value = 0.0
	_dyn_light_spin.max_value = 1.0
	_dyn_light_spin.step = 0.05
	_dyn_light_spin.value = 0.25
	_dyn_light_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	dl_row.add_child(_dyn_light_spin)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Textures & Skybox"))

	var filt_row := HBoxContainer.new()
	vb.add_child(filt_row)
	var f_lbl := Label.new()
	f_lbl.text = "Texture Filter Mode:"
	f_lbl.custom_minimum_size = Vector2(210, 0)
	filt_row.add_child(f_lbl)
	_tex_filter_opt = OptionButton.new()
	_tex_filter_opt.add_item("Bilinear", 0)
	_tex_filter_opt.add_item("Point (Nearest)", 1)
	_tex_filter_opt.select(0)
	_tex_filter_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	filt_row.add_child(_tex_filter_opt)

	_import_sky_cb = CheckBox.new()
	_import_sky_cb.text = "Import 6-Sided Skybox"
	_import_sky_cb.button_pressed = true
	vb.add_child(_import_sky_cb)

	_apply_sky_cb = CheckBox.new()
	_apply_sky_cb.text = "Apply Skybox to WorldEnvironment"
	_apply_sky_cb.button_pressed = true
	vb.add_child(_apply_sky_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Light Brushes"))

	_light_brushes_cb = CheckBox.new()
	_light_brushes_cb.text = "Create Lights for Light Brushes (~, .rad, info_texlights)"
	_light_brushes_cb.button_pressed = true
	vb.add_child(_light_brushes_cb)

	var lbi_row := HBoxContainer.new()
	vb.add_child(lbi_row)
	var lbi_lbl := Label.new()
	lbi_lbl.text = "Light Brush Intensity:"
	lbi_lbl.custom_minimum_size = Vector2(210, 0)
	lbi_row.add_child(lbi_lbl)
	_light_brush_int_spin = SpinBox.new()
	_light_brush_int_spin.min_value = 0.1
	_light_brush_int_spin.max_value = 4.0
	_light_brush_int_spin.step = 0.1
	_light_brush_int_spin.value = 1.0
	_light_brush_int_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lbi_row.add_child(_light_brush_int_spin)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Entities"))

	_import_entities_cb = CheckBox.new()
	_import_entities_cb.text = "Import All Entities (Brush & Point Entities)"
	_import_entities_cb.button_pressed = true
	vb.add_child(_import_entities_cb)

	_include_entity_script_cb = CheckBox.new()
	_include_entity_script_cb.text = "Include Bsp Entity script"
	_include_entity_script_cb.button_pressed = false
	vb.add_child(_include_entity_script_cb)

	_lights_for_ents_cb = CheckBox.new()
	_lights_for_ents_cb.text = "Create Lights for light* Entities"
	_lights_for_ents_cb.button_pressed = false
	vb.add_child(_lights_for_ents_cb)

	_import_ent_mdls_cb = CheckBox.new()
	_import_ent_mdls_cb.text = "Load Entity .mdl Models"
	_import_ent_mdls_cb.button_pressed = true
	vb.add_child(_import_ent_mdls_cb)

	_import_ent_mdl_anims_cb = CheckBox.new()
	_import_ent_mdl_anims_cb.text = "Import Entity .mdl Animations"
	_import_ent_mdl_anims_cb.button_pressed = false
	vb.add_child(_import_ent_mdl_anims_cb)

	var actions_row := HBoxContainer.new()
	vb.add_child(actions_row)
	var save_def_btn := Button.new()
	save_def_btn.text = "Save as Default Settings"
	save_def_btn.pressed.connect(_on_save_defaults_pressed)
	actions_row.add_child(save_def_btn)
	var settings_btn := Button.new()
	settings_btn.text = "Map Settings..."
	settings_btn.pressed.connect(func() -> void:
		hide()
		open_settings_requested.emit()
	)
	actions_row.add_child(settings_btn)

	_status_label = Label.new()
	_status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(_status_label)

	_file_dialog = EditorFileDialog.new()
	_file_dialog.file_mode = EditorFileDialog.FILE_MODE_OPEN_FILE
	_file_dialog.access = EditorFileDialog.ACCESS_FILESYSTEM
	_file_dialog.filters = PackedStringArray(["*.bsp ; GoldSrc BSP v30 Map"])
	_file_dialog.file_selected.connect(func(path: String) -> void: _bsp_path_edit.text = path)
	add_child(_file_dialog)


func _ready() -> void:
	confirmed.connect(_on_import_pressed)


func open_dialog() -> void:
	HalfLifeToolsSettings.ensure_defaults()
	var defs := HalfLifeToolsSettings.get_bsp_import_settings()
	_output_dir_edit.text = HalfLifeToolsSettings.get_default_map_output_folder()
	_spawn_in_scene_cb.button_pressed = bool(defs.get("spawn_in_active_scene", true))
	_save_scene_cb.button_pressed = bool(defs.get("save_scene_and_resources", true))
	_scale_spin.value = float(defs.get("scale", GoldSrcCoordinates.DEFAULT_SCALE))
	_hide_sky_cb.button_pressed = bool(defs.get("hide_sky_brushes", true))
	_gen_colliders_cb.button_pressed = bool(defs.get("generate_colliders", true))
	_gen_clip_cb.button_pressed = bool(defs.get("generate_clip_colliders", true))
	_select_option_by_id(_illusionary_opt, int(defs.get("illusionary_collider_mode", BspMapBuilder.ILLUSIONARY_SOLID)))
	_split_chunks_cb.button_pressed = bool(defs.get("split_world_for_occlusion_culling", true))
	_chunk_size_spin.value = float(defs.get("world_chunk_size", 16.0))
	_gen_occluders_cb.button_pressed = bool(defs.get("generate_occluders_for_occlusion_culling", false))
	_import_lm_cb.button_pressed = bool(defs.get("import_lightmaps", true))
	_select_option_by_id(_lm_atlas_opt, int(defs.get("lightmap_atlas_size", 2048)))
	_lm_overbright_spin.value = float(defs.get("lightmap_overbright", 2.0))
	_dyn_light_spin.value = float(defs.get("dynamic_light_weight", 0.25))
	_select_option_by_id(_tex_filter_opt, int(defs.get("texture_filter_mode", 0)))
	_import_sky_cb.button_pressed = bool(defs.get("import_skybox", true))
	_apply_sky_cb.button_pressed = bool(defs.get("apply_skybox_to_world_environment", true))
	_light_brushes_cb.button_pressed = bool(defs.get("create_lights_for_light_brushes", true))
	_light_brush_int_spin.value = float(defs.get("light_brush_intensity", 1.0))
	_import_entities_cb.button_pressed = bool(defs.get("import_entities", true))
	_include_entity_script_cb.button_pressed = bool(defs.get("include_bsp_entity_script", false))
	_lights_for_ents_cb.button_pressed = bool(defs.get("create_lights_for_light_entities", false))
	_import_ent_mdls_cb.button_pressed = bool(defs.get("import_entity_models", true))
	_import_ent_mdl_anims_cb.button_pressed = bool(defs.get("import_entity_model_animations", false))
	_status_label.text = ""
	popup_centered()


func _select_option_by_id(opt: OptionButton, target_id: int) -> void:
	for i in range(opt.item_count):
		if opt.get_item_id(i) == target_id:
			opt.select(i)
			return
	if opt.item_count > 0:
		opt.select(0)


func _collect_options() -> Dictionary:
	var opts := BspMapBuilder.default_options()
	opts["spawn_in_active_scene"] = _spawn_in_scene_cb.button_pressed
	opts["save_scene_and_resources"] = _save_scene_cb.button_pressed
	opts["scale"] = float(_scale_spin.value)
	opts["hide_sky_brushes"] = _hide_sky_cb.button_pressed
	opts["generate_colliders"] = _gen_colliders_cb.button_pressed
	opts["generate_clip_colliders"] = _gen_clip_cb.button_pressed
	opts["illusionary_collider_mode"] = _illusionary_opt.get_selected_id()
	opts["split_world_for_occlusion_culling"] = _split_chunks_cb.button_pressed
	opts["world_chunk_size"] = float(_chunk_size_spin.value)
	opts["generate_occluders_for_occlusion_culling"] = _gen_occluders_cb.button_pressed
	opts["import_lightmaps"] = _import_lm_cb.button_pressed
	opts["lightmap_atlas_size"] = _lm_atlas_opt.get_selected_id()
	opts["lightmap_overbright"] = float(_lm_overbright_spin.value)
	opts["dynamic_light_weight"] = float(_dyn_light_spin.value)
	opts["texture_filter_mode"] = _tex_filter_opt.get_selected_id()
	opts["import_skybox"] = _import_sky_cb.button_pressed
	opts["apply_skybox_to_world_environment"] = _apply_sky_cb.button_pressed
	opts["create_lights_for_light_brushes"] = _light_brushes_cb.button_pressed
	opts["light_brush_intensity"] = float(_light_brush_int_spin.value)
	opts["import_entities"] = _import_entities_cb.button_pressed
	opts["include_bsp_entity_script"] = _include_entity_script_cb.button_pressed
	opts["create_lights_for_light_entities"] = _lights_for_ents_cb.button_pressed
	opts["import_entity_models"] = _import_ent_mdls_cb.button_pressed
	opts["import_entity_model_animations"] = _import_ent_mdl_anims_cb.button_pressed
	return opts


func _on_save_defaults_pressed() -> void:
	HalfLifeToolsSettings.set_default_map_output_folder(_output_dir_edit.text)
	HalfLifeToolsSettings.set_bsp_import_settings(_collect_options())
	_status_label.text = "Saved current BSP map import options as default settings."


func _make_header(text: String) -> Label:
	var lbl := Label.new()
	lbl.text = text
	lbl.add_theme_font_size_override("font_size", 14)
	return lbl


func _on_browse_pressed() -> void:
	var hl := HalfLifeToolsSettings.get_half_life_folder()
	if not hl.is_empty() and DirAccess.dir_exists_absolute(hl):
		var mod_maps := hl.path_join(HalfLifeToolsSettings.get_mod_folder()).path_join("maps")
		if DirAccess.dir_exists_absolute(mod_maps):
			_file_dialog.current_dir = mod_maps
		else:
			_file_dialog.current_dir = hl
	_file_dialog.popup_centered_ratio(0.65)


func _on_import_pressed() -> void:
	var path := _bsp_path_edit.text.strip_edges()
	if path.is_empty() or not FileAccess.file_exists(path):
		_status_label.text = "Error: BSP file not found."
		return

	var search_folders := HalfLifeToolsSettings.get_search_folders_for_current_config(path)
	var bsp_data := BspV30Parser.parse_file(path, search_folders)
	if bsp_data.is_empty():
		_status_label.text = "Error: Failed to parse GoldSrc BSP v30 map (see Output log)."
		return

	var opts := _collect_options()

	var resolver := HalfLifeToolsSettings.make_bsp_resolver(path)
	var result := BspMapBuilder.build(bsp_data, opts, resolver)
	var root: Node3D = result.get("root", null)
	if root == null:
		_status_label.text = "Error: Failed to build BSP map."
		return

	var saved_path := ""
	if _save_scene_cb.button_pressed:
		saved_path = HalfLifeToolsSettings.save_scene_and_resources(root, result, _output_dir_edit.text.strip_edges())

	if _spawn_in_scene_cb.button_pressed:
		HalfLifeToolsSettings.spawn_node_in_active_scene(root)
	else:
		root.queue_free()

	var missing_tex: Array = bsp_data.get("missing_textures", [])
	var missing_mdl: Array = result.get("missing_entity_models", [])
	_status_label.text = "Imported '%s': %d meshes (%d chunks), %d materials, %d lightmaps, %d light brushes, %d entities (%d .mdl props).%s%s%s" % [
		bsp_data.get("map_name", "BSP"),
		result.get("meshes", []).size(),
		result.get("world_chunk_count", 0),
		result.get("materials", []).size(),
		result.get("lightmap_atlases", []).size(),
		result.get("created_light_brush_count", 0),
		result.get("imported_entity_count", 0),
		result.get("loaded_entity_model_count", 0),
		("\nSaved: " + saved_path) if not saved_path.is_empty() else "",
		("\nMissing WAD textures (%d): %s" % [missing_tex.size(), ", ".join(missing_tex)]) if not missing_tex.is_empty() else "",
		("\nMissing entity .mdl (%d): %s" % [missing_mdl.size(), ", ".join(missing_mdl)]) if not missing_mdl.is_empty() else "",
	]
