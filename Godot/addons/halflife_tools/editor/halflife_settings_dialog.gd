@tool
class_name HalfLifeSettingsDialog
extends AcceptDialog

## Editor dialog for configuring Half-Life installation paths, active mod folder,
## extra WAD folders, and default map output folder.

var _hl_folder_edit: LineEdit
var _mod_option: OptionButton
var _mod_custom_edit: LineEdit
var _extra_wads_edit: LineEdit
var _output_folder_edit: LineEdit
var _summary_label: RichTextLabel
var _detected_mods: Array[String] = []
var _browse_hl_dialog: EditorFileDialog
var _browse_wad_dialog: EditorFileDialog


func _init() -> void:
	title = "Half-Life Tools — Settings"
	min_size = Vector2i(560, 440)
	ok_button_text = "Save & Close"
	_build_ui()


func _build_ui() -> void:
	var vb := VBoxContainer.new()
	vb.add_theme_constant_override("separation", 8)
	add_child(vb)

	var intro := Label.new()
	intro.text = "Configure your Half-Life installation folder so BSP maps and MDL models can resolve external WAD3 textures, skyboxes (gfx/env), RAD files, and entity .mdl props."
	intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(intro)

	# Half-Life Folder
	var hl_row := HBoxContainer.new()
	vb.add_child(hl_row)
	var hl_lbl := Label.new()
	hl_lbl.text = "Half-Life Folder:"
	hl_lbl.custom_minimum_size = Vector2(150, 0)
	hl_row.add_child(hl_lbl)
	_hl_folder_edit = LineEdit.new()
	_hl_folder_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_hl_folder_edit.text_changed.connect(func(_t: String) -> void: _refresh_mods_and_summary())
	hl_row.add_child(_hl_folder_edit)
	var hl_btn := Button.new()
	hl_btn.text = "Browse..."
	hl_btn.pressed.connect(_on_browse_hl_pressed)
	hl_row.add_child(hl_btn)

	# Active Mod
	var mod_row := HBoxContainer.new()
	vb.add_child(mod_row)
	var mod_lbl := Label.new()
	mod_lbl.text = "Active Mod Folder:"
	mod_lbl.custom_minimum_size = Vector2(150, 0)
	mod_row.add_child(mod_lbl)
	_mod_option = OptionButton.new()
	_mod_option.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_mod_option.item_selected.connect(_on_mod_selected)
	mod_row.add_child(_mod_option)
	_mod_custom_edit = LineEdit.new()
	_mod_custom_edit.custom_minimum_size = Vector2(120, 0)
	_mod_custom_edit.placeholder_text = "valve / cstrike"
	_mod_custom_edit.text_changed.connect(func(_t: String) -> void: _update_summary())
	mod_row.add_child(_mod_custom_edit)

	# Extra WAD Folders
	var wad_row := HBoxContainer.new()
	vb.add_child(wad_row)
	var wad_lbl := Label.new()
	wad_lbl.text = "Extra WAD Folders:"
	wad_lbl.custom_minimum_size = Vector2(150, 0)
	wad_row.add_child(wad_lbl)
	_extra_wads_edit = LineEdit.new()
	_extra_wads_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_extra_wads_edit.placeholder_text = "Optional ';' separated folders"
	_extra_wads_edit.text_changed.connect(func(_t: String) -> void: _update_summary())
	wad_row.add_child(_extra_wads_edit)
	var wad_btn := Button.new()
	wad_btn.text = "Add..."
	wad_btn.pressed.connect(_on_add_wad_dir_pressed)
	wad_row.add_child(wad_btn)

	# Default Output Folder
	var out_row := HBoxContainer.new()
	vb.add_child(out_row)
	var out_lbl := Label.new()
	out_lbl.text = "Map Output Folder:"
	out_lbl.custom_minimum_size = Vector2(150, 0)
	out_row.add_child(out_lbl)
	_output_folder_edit = LineEdit.new()
	_output_folder_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_output_folder_edit.placeholder_text = "res://half_life_maps"
	out_row.add_child(_output_folder_edit)

	vb.add_child(HSeparator.new())

	_summary_label = RichTextLabel.new()
	_summary_label.bbcode_enabled = true
	_summary_label.fit_content = false
	_summary_label.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_summary_label.custom_minimum_size = Vector2(0, 150)
	vb.add_child(_summary_label)

	_browse_hl_dialog = EditorFileDialog.new()
	_browse_hl_dialog.file_mode = EditorFileDialog.FILE_MODE_OPEN_DIR
	_browse_hl_dialog.access = EditorFileDialog.ACCESS_FILESYSTEM
	_browse_hl_dialog.dir_selected.connect(func(dir_path: String) -> void:
		_hl_folder_edit.text = dir_path
		_refresh_mods_and_summary()
	)
	add_child(_browse_hl_dialog)

	_browse_wad_dialog = EditorFileDialog.new()
	_browse_wad_dialog.file_mode = EditorFileDialog.FILE_MODE_OPEN_DIR
	_browse_wad_dialog.access = EditorFileDialog.ACCESS_FILESYSTEM
	_browse_wad_dialog.dir_selected.connect(func(dir_path: String) -> void:
		var cur := _extra_wads_edit.text.strip_edges()
		_extra_wads_edit.text = dir_path if cur.is_empty() else (cur + ";" + dir_path)
		_update_summary()
	)
	add_child(_browse_wad_dialog)

	confirmed.connect(_save_settings)


func open_dialog() -> void:
	HalfLifeToolsSettings.ensure_defaults()
	_hl_folder_edit.text = HalfLifeToolsSettings.get_half_life_folder()
	_mod_custom_edit.text = HalfLifeToolsSettings.get_mod_folder()
	_extra_wads_edit.text = HalfLifeToolsSettings.get_extra_wad_folders()
	_output_folder_edit.text = HalfLifeToolsSettings.get_default_map_output_folder()
	_refresh_mods_and_summary()
	popup_centered()


func _save_settings() -> void:
	HalfLifeToolsSettings.set_half_life_folder(_hl_folder_edit.text)
	HalfLifeToolsSettings.set_mod_folder(_mod_custom_edit.text)
	HalfLifeToolsSettings.set_extra_wad_folders(_extra_wads_edit.text)
	HalfLifeToolsSettings.set_default_map_output_folder(_output_folder_edit.text)


func _on_browse_hl_pressed() -> void:
	if not _hl_folder_edit.text.is_empty() and DirAccess.dir_exists_absolute(_hl_folder_edit.text):
		_browse_hl_dialog.current_dir = _hl_folder_edit.text
	_browse_hl_dialog.popup_centered_ratio(0.65)


func _on_add_wad_dir_pressed() -> void:
	_browse_wad_dialog.popup_centered_ratio(0.65)


func _on_mod_selected(idx: int) -> void:
	if idx >= 0 and idx < _detected_mods.size():
		_mod_custom_edit.text = _detected_mods[idx]
		_update_summary()


func _refresh_mods_and_summary() -> void:
	var hl_root := _hl_folder_edit.text.strip_edges()
	_detected_mods = HalfLifeToolsSettings.detect_mod_folders(hl_root)
	_mod_option.clear()
	if _detected_mods.is_empty():
		_mod_option.add_item("(no mods detected)")
		_mod_option.disabled = true
	else:
		_mod_option.disabled = false
		var cur_mod := _mod_custom_edit.text.strip_edges().to_lower()
		var sel := 0
		for i in range(_detected_mods.size()):
			_mod_option.add_item(_detected_mods[i])
			if _detected_mods[i].to_lower() == cur_mod:
				sel = i
		_mod_option.select(sel)
	_update_summary()


func _update_summary() -> void:
	var hl_root := _hl_folder_edit.text.strip_edges()
	if not HalfLifeToolsSettings.is_valid_half_life_folder(hl_root):
		_summary_label.text = "[color=#ffcc66]Half-Life folder is not set or does not contain a valid Half-Life installation.[/color]\nExample: C:/Program Files (x86)/Steam/steamapps/common/Half-Life"
		return

	var mod := _mod_custom_edit.text.strip_edges()
	if mod.is_empty():
		mod = "valve"
	var mod_dir := hl_root.path_join(mod)
	var lines: Array[String] = []
	lines.append("[b]Detected Mod Folders:[/b] %s" % (", ".join(_detected_mods) if not _detected_mods.is_empty() else "none"))
	lines.append("[b]Active Mod Path:[/b] %s (%s)" % [mod_dir, "Found" if DirAccess.dir_exists_absolute(mod_dir) else "Missing"])

	var wad_count := 0
	var map_count := 0
	var mdl_count := 0
	var sky_count := 0
	if DirAccess.dir_exists_absolute(mod_dir):
		var da := DirAccess.open(mod_dir)
		if da != null:
			for f in da.get_files():
				if f.get_extension().to_lower() == "wad":
					wad_count += 1
		var maps_da := DirAccess.open(mod_dir.path_join("maps"))
		if maps_da != null:
			for f in maps_da.get_files():
				if f.get_extension().to_lower() == "bsp":
					map_count += 1
		var mdl_da := DirAccess.open(mod_dir.path_join("models"))
		if mdl_da != null:
			for f in mdl_da.get_files():
				if f.get_extension().to_lower() == "mdl":
					mdl_count += 1
		var env_da := DirAccess.open(mod_dir.path_join("gfx/env"))
		if env_da != null:
			sky_count = env_da.get_files().size()

	lines.append("[b]Content in '%s':[/b] %d WADs, %d BSP maps, %d MDL models, %d skybox files" % [mod, wad_count, map_count, mdl_count, sky_count])
	_summary_label.text = "\n".join(lines)
