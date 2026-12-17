@tool
class_name MdlImporterDialog
extends AcceptDialog

## Editor dialog under Project > Tools > Half-Life Tools > MDL Model Importer...
## for importing any GoldSrc (.mdl v10) model from disk into Godot 4.

signal open_settings_requested

var _mdl_path_edit: LineEdit
var _output_dir_edit: LineEdit
var _spawn_in_scene_cb: CheckBox
var _save_scene_cb: CheckBox

var _scale_spin: SpinBox
var _skin_spin: SpinBox
var _only_default_bp_cb: CheckBox
var _import_anims_cb: CheckBox
var _zero_motion_cb: CheckBox
var _import_events_cb: CheckBox
var _use_cutout_cb: CheckBox
var _filter_opt: OptionButton
var _import_hitboxes_cb: CheckBox
var _hitboxes_trigger_cb: CheckBox
var _import_attachments_cb: CheckBox
var _import_weapons_cb: CheckBox
var _weapons_count_label: Label
var _status_label: Label
var _file_dialog: EditorFileDialog


func _init() -> void:
	title = "Half-Life Tools — MDL Model Importer"
	min_size = Vector2i(520, 560)
	ok_button_text = "Import MDL Model"
	dialog_hide_on_ok = false
	_build_ui()


func _build_ui() -> void:
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(490, 460)
	add_child(scroll)

	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", 6)
	scroll.add_child(vb)

	# Source MDL
	var src_row := HBoxContainer.new()
	vb.add_child(src_row)
	var src_lbl := Label.new()
	src_lbl.text = "MDL File Path:"
	src_lbl.custom_minimum_size = Vector2(150, 0)
	src_row.add_child(src_lbl)
	_mdl_path_edit = LineEdit.new()
	_mdl_path_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_mdl_path_edit.placeholder_text = "Path to .mdl (e.g. player.mdl, gordon.mdl)"
	src_row.add_child(_mdl_path_edit)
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
	_save_scene_cb.text = "Save Scene (.tscn) & Resources"
	_save_scene_cb.button_pressed = true
	vb.add_child(_save_scene_cb)

	var out_row := HBoxContainer.new()
	vb.add_child(out_row)
	var out_lbl := Label.new()
	out_lbl.text = "Output Folder:"
	out_lbl.custom_minimum_size = Vector2(150, 0)
	out_row.add_child(out_lbl)
	_output_dir_edit = LineEdit.new()
	_output_dir_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_output_dir_edit.text = "res://half_life_models"
	out_row.add_child(_output_dir_edit)

	vb.add_child(HSeparator.new())

	# Scale & Skin
	var scale_row := HBoxContainer.new()
	vb.add_child(scale_row)
	var s_lbl := Label.new()
	s_lbl.text = "Scale (1 in = 0.0254m):"
	s_lbl.custom_minimum_size = Vector2(190, 0)
	scale_row.add_child(s_lbl)
	_scale_spin = SpinBox.new()
	_scale_spin.min_value = 0.001
	_scale_spin.max_value = 10.0
	_scale_spin.step = 0.0001
	_scale_spin.value = GoldSrcCoordinates.DEFAULT_SCALE
	_scale_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scale_row.add_child(_scale_spin)

	var skin_row := HBoxContainer.new()
	vb.add_child(skin_row)
	var sk_lbl := Label.new()
	sk_lbl.text = "Skin Family:"
	sk_lbl.custom_minimum_size = Vector2(190, 0)
	skin_row.add_child(sk_lbl)
	_skin_spin = SpinBox.new()
	_skin_spin.min_value = 0
	_skin_spin.max_value = 64
	_skin_spin.step = 1
	_skin_spin.value = 0
	_skin_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	skin_row.add_child(_skin_spin)

	_only_default_bp_cb = CheckBox.new()
	_only_default_bp_cb.text = "Only Default BodyPart Models"
	_only_default_bp_cb.button_pressed = false
	vb.add_child(_only_default_bp_cb)

	vb.add_child(HSeparator.new())

	_import_anims_cb = CheckBox.new()
	_import_anims_cb.text = "Import Animations (AnimationPlayer)"
	_import_anims_cb.button_pressed = true
	vb.add_child(_import_anims_cb)

	_zero_motion_cb = CheckBox.new()
	_zero_motion_cb.text = "Zero Motion Bone Movement (Root Motion)"
	_zero_motion_cb.button_pressed = true
	vb.add_child(_zero_motion_cb)

	_import_events_cb = CheckBox.new()
	_import_events_cb.text = "Import Sequence Animation Events"
	_import_events_cb.button_pressed = true
	vb.add_child(_import_events_cb)

	vb.add_child(HSeparator.new())

	_use_cutout_cb = CheckBox.new()
	_use_cutout_cb.text = "Alpha Scissor Cutout for Masked Textures"
	_use_cutout_cb.button_pressed = true
	vb.add_child(_use_cutout_cb)

	var filt_row := HBoxContainer.new()
	vb.add_child(filt_row)
	var f_lbl := Label.new()
	f_lbl.text = "Texture Filter Mode:"
	f_lbl.custom_minimum_size = Vector2(190, 0)
	filt_row.add_child(f_lbl)
	_filter_opt = OptionButton.new()
	_filter_opt.add_item("Auto (Point if NoMips)", 0)
	_filter_opt.add_item("Point (Nearest)", 1)
	_filter_opt.add_item("Bilinear (Linear)", 2)
	_filter_opt.select(0)
	_filter_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	filt_row.add_child(_filter_opt)

	vb.add_child(HSeparator.new())

	_import_hitboxes_cb = CheckBox.new()
	_import_hitboxes_cb.text = "Import HitBoxes (BoneAttachment3D + BoxShape3D)"
	_import_hitboxes_cb.button_pressed = true
	vb.add_child(_import_hitboxes_cb)

	_hitboxes_trigger_cb = CheckBox.new()
	_hitboxes_trigger_cb.text = "HitBox Colliders as Area3D Triggers"
	_hitboxes_trigger_cb.button_pressed = true
	vb.add_child(_hitboxes_trigger_cb)

	_import_attachments_cb = CheckBox.new()
	_import_attachments_cb.text = "Import Attachment Points (Marker3D)"
	_import_attachments_cb.button_pressed = true
	vb.add_child(_import_attachments_cb)

	vb.add_child(HSeparator.new())

	_import_weapons_cb = CheckBox.new()
	_import_weapons_cb.text = "Import Player p_weapons (if Player Model)"
	_import_weapons_cb.button_pressed = false
	vb.add_child(_import_weapons_cb)

	_weapons_count_label = Label.new()
	_weapons_count_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(_weapons_count_label)

	var actions_row := HBoxContainer.new()
	vb.add_child(actions_row)
	var save_def_btn := Button.new()
	save_def_btn.text = "Save as Default Settings"
	save_def_btn.pressed.connect(_on_save_defaults_pressed)
	actions_row.add_child(save_def_btn)
	var settings_btn := Button.new()
	settings_btn.text = "MDL Settings..."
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
	_file_dialog.filters = PackedStringArray(["*.mdl ; GoldSrc MDL Model"])
	_file_dialog.file_selected.connect(func(path: String) -> void: _mdl_path_edit.text = path)
	add_child(_file_dialog)


func _ready() -> void:
	confirmed.connect(_on_import_pressed)


func open_dialog() -> void:
	HalfLifeToolsSettings.ensure_defaults()
	var defs := HalfLifeToolsSettings.get_mdl_import_settings()
	_output_dir_edit.text = HalfLifeToolsSettings.get_default_model_output_folder()
	_spawn_in_scene_cb.button_pressed = bool(defs.get("spawn_in_active_scene", true))
	_save_scene_cb.button_pressed = bool(defs.get("save_scene_and_resources", true))
	_scale_spin.value = float(defs.get("scale", GoldSrcCoordinates.DEFAULT_SCALE))
	_skin_spin.value = float(defs.get("skin_family", 0))
	_only_default_bp_cb.button_pressed = bool(defs.get("only_default_bodypart_models", false))
	_import_anims_cb.button_pressed = bool(defs.get("import_animations", true))
	_zero_motion_cb.button_pressed = bool(defs.get("zero_motion_bone_movement", true))
	_import_events_cb.button_pressed = bool(defs.get("import_animation_events", true))
	_use_cutout_cb.button_pressed = bool(defs.get("use_cutout_for_masked_textures", true))
	var filter_id := int(defs.get("texture_filter_mode", 0))
	for i in range(_filter_opt.item_count):
		if _filter_opt.get_item_id(i) == filter_id:
			_filter_opt.select(i)
			break
	_import_hitboxes_cb.button_pressed = bool(defs.get("import_hitboxes", true))
	_hitboxes_trigger_cb.button_pressed = bool(defs.get("hitbox_colliders_as_triggers", true))
	_import_attachments_cb.button_pressed = bool(defs.get("import_attachments", true))
	_import_weapons_cb.button_pressed = bool(defs.get("import_player_weapons", false))
	var sel_weapons: PackedStringArray = defs.get("selected_p_weapons", HalfLifeToolsSettings.default_p_weapon_ids())
	_weapons_count_label.text = "Selected weapons in MDL Settings: %d (configure checkboxes via MDL Settings...)" % sel_weapons.size()
	_status_label.text = ""
	popup_centered()


func _collect_options() -> Dictionary:
	var opts := MdlPlayerModelBuilder.default_options()
	opts["spawn_in_active_scene"] = _spawn_in_scene_cb.button_pressed
	opts["save_scene_and_resources"] = _save_scene_cb.button_pressed
	opts["scale"] = float(_scale_spin.value)
	opts["skin_family"] = int(_skin_spin.value)
	opts["only_default_bodypart_models"] = _only_default_bp_cb.button_pressed
	opts["import_animations"] = _import_anims_cb.button_pressed
	opts["zero_motion_bone_movement"] = _zero_motion_cb.button_pressed
	opts["import_animation_events"] = _import_events_cb.button_pressed
	opts["use_cutout_for_masked_textures"] = _use_cutout_cb.button_pressed
	opts["texture_filter_mode"] = _filter_opt.get_selected_id()
	opts["import_hitboxes"] = _import_hitboxes_cb.button_pressed
	opts["hitbox_colliders_as_triggers"] = _hitboxes_trigger_cb.button_pressed
	opts["import_attachments"] = _import_attachments_cb.button_pressed
	opts["import_player_weapons"] = _import_weapons_cb.button_pressed
	return opts


func _on_save_defaults_pressed() -> void:
	HalfLifeToolsSettings.set_default_model_output_folder(_output_dir_edit.text)
	HalfLifeToolsSettings.set_mdl_import_settings(_collect_options())
	_status_label.text = "Saved current MDL import options as default settings."


func _on_browse_pressed() -> void:
	var hl := HalfLifeToolsSettings.get_half_life_folder()
	if not hl.is_empty() and DirAccess.dir_exists_absolute(hl):
		var mod_mdl := hl.path_join(HalfLifeToolsSettings.get_mod_folder()).path_join("models")
		if DirAccess.dir_exists_absolute(mod_mdl):
			_file_dialog.current_dir = mod_mdl
		else:
			_file_dialog.current_dir = hl
	_file_dialog.popup_centered_ratio(0.65)


func _on_import_pressed() -> void:
	var path := _mdl_path_edit.text.strip_edges()
	if path.is_empty() or not FileAccess.file_exists(path):
		_status_label.text = "Error: MDL file not found."
		return

	var mdl_data := MdlV10Parser.parse_file(path)
	if mdl_data.is_empty():
		_status_label.text = "Error: Failed to parse MDL v10 file (see Output log)."
		return

	if mdl_data.get("is_sequence_group_file", false):
		_status_label.text = "Note: This is a companion IDSQ sequence file (*01.mdl). Select the main .mdl file instead."
		return

	var opts := _collect_options()
	if bool(opts.get("import_player_weapons", false)):
		var defs := HalfLifeToolsSettings.get_mdl_import_settings()
		var sel_weapons: PackedStringArray = defs.get("selected_p_weapons", HalfLifeToolsSettings.default_p_weapon_ids())
		opts["p_weapon_files"] = HalfLifeToolsSettings.resolve_selected_p_weapon_entries(sel_weapons, path)

	var result := MdlPlayerModelBuilder.build(mdl_data, opts)
	var root: Node3D = result.get("root", null)
	if root == null:
		_status_label.text = "Error: Failed to build MDL model."
		return

	var saved_path := ""
	if _save_scene_cb.button_pressed:
		saved_path = HalfLifeToolsSettings.save_scene_and_resources(root, result, _output_dir_edit.text.strip_edges())

	if _spawn_in_scene_cb.button_pressed:
		HalfLifeToolsSettings.spawn_node_in_active_scene(root)
	else:
		root.queue_free()

	var wp_count: int = result.get("attached_weapons", []).size()
	_status_label.text = "Imported '%s': %d meshes, %d materials, %d animations%s.%s" % [
		mdl_data.get("model_name", "MDL"),
		result.get("meshes", []).size(),
		result.get("materials", []).size(),
		result.get("clips", []).size(),
		(", %d p_weapons" % wp_count) if wp_count > 0 else "",
		("\nSaved: " + saved_path) if not saved_path.is_empty() else "",
	]
