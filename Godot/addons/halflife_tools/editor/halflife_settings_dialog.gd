@tool
class_name HalfLifeSettingsDialog
extends AcceptDialog

## Editor Settings window with 3 tabs:
## 1) Paths & Mods (Half-Life folder, active mod, extra WADs, default output folders)
## 2) MDL Import Settings (persistent defaults for MDL Model Importer & .mdl auto-import)
## 3) BSP Map Import Settings (persistent defaults for BSP Map Importer & .bsp auto-import)

const TAB_PATHS := 0
const TAB_MDL := 1
const TAB_BSP := 2

var _tabs: TabContainer

# Tab 0: Paths & Mods
var _hl_folder_edit: LineEdit
var _mod_option: OptionButton
var _mod_custom_edit: LineEdit
var _extra_wads_edit: LineEdit
var _mdl_output_folder_edit: LineEdit
var _map_output_folder_edit: LineEdit
var _summary_label: RichTextLabel
var _detected_mods: Array[String] = []
var _browse_hl_dialog: EditorFileDialog
var _browse_wad_dialog: EditorFileDialog

# Tab 1: MDL Import Settings
var _mdl_spawn_cb: CheckBox
var _mdl_save_cb: CheckBox
var _mdl_scale_spin: SpinBox
var _mdl_skin_spin: SpinBox
var _mdl_only_default_bp_cb: CheckBox
var _mdl_anims_cb: CheckBox
var _mdl_zero_motion_cb: CheckBox
var _mdl_events_cb: CheckBox
var _mdl_cutout_cb: CheckBox
var _mdl_filter_opt: OptionButton
var _mdl_hitboxes_cb: CheckBox
var _mdl_hitboxes_trigger_cb: CheckBox
var _mdl_attachments_cb: CheckBox
var _mdl_import_weapons_cb: CheckBox
var _mdl_weapons_grid: GridContainer
var _mdl_weapon_checkboxes: Dictionary = {}

# Tab 2: BSP Map Import Settings
var _bsp_spawn_cb: CheckBox
var _bsp_save_cb: CheckBox
var _bsp_scale_spin: SpinBox
var _bsp_hide_sky_cb: CheckBox
var _bsp_gen_colliders_cb: CheckBox
var _bsp_gen_clip_cb: CheckBox
var _bsp_illusionary_opt: OptionButton
var _bsp_split_chunks_cb: CheckBox
var _bsp_chunk_size_spin: SpinBox
var _bsp_gen_occluders_cb: CheckBox
var _bsp_import_lm_cb: CheckBox
var _bsp_lm_atlas_opt: OptionButton
var _bsp_lm_overbright_spin: SpinBox
var _bsp_dyn_light_spin: SpinBox
var _bsp_tex_filter_opt: OptionButton
var _bsp_import_sky_cb: CheckBox
var _bsp_apply_sky_cb: CheckBox
var _bsp_light_brushes_cb: CheckBox
var _bsp_light_brush_int_spin: SpinBox
var _bsp_import_entities_cb: CheckBox
var _bsp_include_entity_script_cb: CheckBox
var _bsp_lights_for_ents_cb: CheckBox
var _bsp_import_ent_mdls_cb: CheckBox
var _bsp_import_ent_mdl_anims_cb: CheckBox


func _init() -> void:
	title = "Half-Life Tools — Settings"
	min_size = Vector2i(620, 620)
	ok_button_text = "Save & Close"
	_build_ui()


func _build_ui() -> void:
	_tabs = TabContainer.new()
	_tabs.custom_minimum_size = Vector2(590, 520)
	_tabs.tab_changed.connect(_on_tab_changed)
	add_child(_tabs)

	_build_paths_tab()
	_build_mdl_tab()
	_build_bsp_tab()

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


func _build_paths_tab() -> void:
	var scroll := ScrollContainer.new()
	scroll.name = "Paths & Mods"
	_tabs.add_child(scroll)

	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.size_flags_vertical = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", 8)
	scroll.add_child(vb)

	var intro := Label.new()
	intro.text = "Configure your Half-Life installation folder so BSP maps and MDL models can resolve external WAD3 textures, skyboxes (gfx/env), RAD files, and entity .mdl props."
	intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(intro)

	# Half-Life Folder
	var hl_row := HBoxContainer.new()
	vb.add_child(hl_row)
	var hl_lbl := Label.new()
	hl_lbl.text = "Half-Life Folder:"
	hl_lbl.custom_minimum_size = Vector2(170, 0)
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
	mod_lbl.custom_minimum_size = Vector2(170, 0)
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
	wad_lbl.custom_minimum_size = Vector2(170, 0)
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

	# Default Model Output Folder
	var mdl_out_row := HBoxContainer.new()
	vb.add_child(mdl_out_row)
	var mdl_out_lbl := Label.new()
	mdl_out_lbl.text = "Model Output Folder:"
	mdl_out_lbl.custom_minimum_size = Vector2(170, 0)
	mdl_out_row.add_child(mdl_out_lbl)
	_mdl_output_folder_edit = LineEdit.new()
	_mdl_output_folder_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_mdl_output_folder_edit.placeholder_text = "res://half_life_models"
	mdl_out_row.add_child(_mdl_output_folder_edit)

	# Default Map Output Folder
	var map_out_row := HBoxContainer.new()
	vb.add_child(map_out_row)
	var map_out_lbl := Label.new()
	map_out_lbl.text = "Map Output Folder:"
	map_out_lbl.custom_minimum_size = Vector2(170, 0)
	map_out_row.add_child(map_out_lbl)
	_map_output_folder_edit = LineEdit.new()
	_map_output_folder_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_map_output_folder_edit.placeholder_text = "res://half_life_maps"
	map_out_row.add_child(_map_output_folder_edit)

	vb.add_child(HSeparator.new())

	_summary_label = RichTextLabel.new()
	_summary_label.bbcode_enabled = true
	_summary_label.fit_content = false
	_summary_label.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_summary_label.custom_minimum_size = Vector2(0, 180)
	vb.add_child(_summary_label)


func _build_mdl_tab() -> void:
	var scroll := ScrollContainer.new()
	scroll.name = "MDL Import Settings"
	_tabs.add_child(scroll)

	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", 6)
	scroll.add_child(vb)

	var intro := Label.new()
	intro.text = "Default import settings for GoldSrc (.mdl v10) models. Applied when opening the MDL Model Importer and for native res:// .mdl imports."
	intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(intro)

	vb.add_child(_make_header("Destination Defaults (Importer Dialog)"))
	_mdl_spawn_cb = CheckBox.new()
	_mdl_spawn_cb.text = "Spawn in Active Edited Scene"
	vb.add_child(_mdl_spawn_cb)

	_mdl_save_cb = CheckBox.new()
	_mdl_save_cb.text = "Save Scene (.tscn) & Resources"
	vb.add_child(_mdl_save_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Model & Mesh"))

	var scale_row := HBoxContainer.new()
	vb.add_child(scale_row)
	var s_lbl := Label.new()
	s_lbl.text = "Default Scale (1 in = 0.0254m):"
	s_lbl.custom_minimum_size = Vector2(240, 0)
	scale_row.add_child(s_lbl)
	_mdl_scale_spin = SpinBox.new()
	_mdl_scale_spin.min_value = 0.001
	_mdl_scale_spin.max_value = 10.0
	_mdl_scale_spin.step = 0.0001
	_mdl_scale_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scale_row.add_child(_mdl_scale_spin)

	var skin_row := HBoxContainer.new()
	vb.add_child(skin_row)
	var sk_lbl := Label.new()
	sk_lbl.text = "Default Skin Family:"
	sk_lbl.custom_minimum_size = Vector2(240, 0)
	skin_row.add_child(sk_lbl)
	_mdl_skin_spin = SpinBox.new()
	_mdl_skin_spin.min_value = 0
	_mdl_skin_spin.max_value = 64
	_mdl_skin_spin.step = 1
	_mdl_skin_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	skin_row.add_child(_mdl_skin_spin)

	_mdl_only_default_bp_cb = CheckBox.new()
	_mdl_only_default_bp_cb.text = "Only Default BodyPart Models"
	vb.add_child(_mdl_only_default_bp_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Animations"))

	_mdl_anims_cb = CheckBox.new()
	_mdl_anims_cb.text = "Import Animations (AnimationPlayer)"
	vb.add_child(_mdl_anims_cb)

	_mdl_zero_motion_cb = CheckBox.new()
	_mdl_zero_motion_cb.text = "Zero Motion Bone Movement (Root Motion)"
	vb.add_child(_mdl_zero_motion_cb)

	_mdl_events_cb = CheckBox.new()
	_mdl_events_cb.text = "Import Sequence Animation Events"
	vb.add_child(_mdl_events_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Materials & Textures"))

	_mdl_cutout_cb = CheckBox.new()
	_mdl_cutout_cb.text = "Alpha Scissor Cutout for Masked Textures"
	vb.add_child(_mdl_cutout_cb)

	var filt_row := HBoxContainer.new()
	vb.add_child(filt_row)
	var f_lbl := Label.new()
	f_lbl.text = "Texture Filter Mode:"
	f_lbl.custom_minimum_size = Vector2(240, 0)
	filt_row.add_child(f_lbl)
	_mdl_filter_opt = OptionButton.new()
	_mdl_filter_opt.add_item("Auto (Point if NoMips)", 0)
	_mdl_filter_opt.add_item("Point (Nearest)", 1)
	_mdl_filter_opt.add_item("Bilinear (Linear)", 2)
	_mdl_filter_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	filt_row.add_child(_mdl_filter_opt)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("HitBoxes & Attachments"))

	_mdl_hitboxes_cb = CheckBox.new()
	_mdl_hitboxes_cb.text = "Import HitBoxes (BoneAttachment3D + BoxShape3D)"
	vb.add_child(_mdl_hitboxes_cb)

	_mdl_hitboxes_trigger_cb = CheckBox.new()
	_mdl_hitboxes_trigger_cb.text = "HitBox Colliders as Area3D Triggers"
	vb.add_child(_mdl_hitboxes_trigger_cb)

	_mdl_attachments_cb = CheckBox.new()
	_mdl_attachments_cb.text = "Import Attachment Points (Marker3D)"
	vb.add_child(_mdl_attachments_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Player p_weapons (World Held Models)"))

	_mdl_import_weapons_cb = CheckBox.new()
	_mdl_import_weapons_cb.text = "Import Player p_weapons (ordered & mounted to right hand)"
	vb.add_child(_mdl_import_weapons_cb)

	var wp_actions := HBoxContainer.new()
	vb.add_child(wp_actions)
	var sel_all_btn := Button.new()
	sel_all_btn.text = "Select All"
	sel_all_btn.pressed.connect(func() -> void: _set_all_weapon_checkboxes(true))
	wp_actions.add_child(sel_all_btn)
	var sel_none_btn := Button.new()
	sel_none_btn.text = "Select None"
	sel_none_btn.pressed.connect(func() -> void: _set_all_weapon_checkboxes(false))
	wp_actions.add_child(sel_none_btn)
	var refresh_wp_btn := Button.new()
	refresh_wp_btn.text = "Refresh Mod Weapons"
	refresh_wp_btn.pressed.connect(func() -> void: _rebuild_weapon_checkboxes(_get_selected_weapon_ids()))
	wp_actions.add_child(refresh_wp_btn)

	_mdl_weapons_grid = GridContainer.new()
	_mdl_weapons_grid.columns = 2
	_mdl_weapons_grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_child(_mdl_weapons_grid)

	vb.add_child(HSeparator.new())
	var reset_btn := Button.new()
	reset_btn.text = "Reset MDL Settings to Defaults"
	reset_btn.pressed.connect(func() -> void:
		_apply_mdl_settings_to_ui(HalfLifeToolsSettings.default_mdl_settings())
	)
	vb.add_child(reset_btn)


func _build_bsp_tab() -> void:
	var scroll := ScrollContainer.new()
	scroll.name = "BSP Map Import Settings"
	_tabs.add_child(scroll)

	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", 6)
	scroll.add_child(vb)

	var intro := Label.new()
	intro.text = "Default import settings for GoldSrc (.bsp v30) maps. Applied when opening the BSP Map Importer and for native res:// .bsp imports."
	intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vb.add_child(intro)

	vb.add_child(_make_header("Destination Defaults (Importer Dialog)"))
	_bsp_spawn_cb = CheckBox.new()
	_bsp_spawn_cb.text = "Spawn in Active Edited Scene"
	vb.add_child(_bsp_spawn_cb)

	_bsp_save_cb = CheckBox.new()
	_bsp_save_cb.text = "Save Scene (.tscn) & Assets"
	vb.add_child(_bsp_save_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Geometry & Colliders"))

	var scale_row := HBoxContainer.new()
	vb.add_child(scale_row)
	var s_lbl := Label.new()
	s_lbl.text = "Default Scale (1 unit = 0.0254m):"
	s_lbl.custom_minimum_size = Vector2(240, 0)
	scale_row.add_child(s_lbl)
	_bsp_scale_spin = SpinBox.new()
	_bsp_scale_spin.min_value = 0.001
	_bsp_scale_spin.max_value = 10.0
	_bsp_scale_spin.step = 0.0001
	_bsp_scale_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scale_row.add_child(_bsp_scale_spin)

	_bsp_hide_sky_cb = CheckBox.new()
	_bsp_hide_sky_cb.text = "Hide Sky Brushes"
	vb.add_child(_bsp_hide_sky_cb)

	_bsp_gen_colliders_cb = CheckBox.new()
	_bsp_gen_colliders_cb.text = "Generate World Colliders"
	vb.add_child(_bsp_gen_colliders_cb)

	_bsp_gen_clip_cb = CheckBox.new()
	_bsp_gen_clip_cb.text = "Generate Player Clip Colliders"
	vb.add_child(_bsp_gen_clip_cb)

	var ill_row := HBoxContainer.new()
	vb.add_child(ill_row)
	var ill_lbl := Label.new()
	ill_lbl.text = "func_illusionary Colliders:"
	ill_lbl.custom_minimum_size = Vector2(240, 0)
	ill_row.add_child(ill_lbl)
	_bsp_illusionary_opt = OptionButton.new()
	_bsp_illusionary_opt.add_item("Solid (StaticBody3D)", BspMapBuilder.ILLUSIONARY_SOLID)
	_bsp_illusionary_opt.add_item("Trigger (Area3D)", BspMapBuilder.ILLUSIONARY_TRIGGER)
	_bsp_illusionary_opt.add_item("None (Non-Solid)", BspMapBuilder.ILLUSIONARY_NONE)
	_bsp_illusionary_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ill_row.add_child(_bsp_illusionary_opt)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Occlusion Culling & Map Splitting"))

	_bsp_split_chunks_cb = CheckBox.new()
	_bsp_split_chunks_cb.text = "Split World into 3D Chunks"
	vb.add_child(_bsp_split_chunks_cb)

	var chunk_row := HBoxContainer.new()
	vb.add_child(chunk_row)
	var ch_lbl := Label.new()
	ch_lbl.text = "World Chunk Size (m):"
	ch_lbl.custom_minimum_size = Vector2(240, 0)
	chunk_row.add_child(ch_lbl)
	_bsp_chunk_size_spin = SpinBox.new()
	_bsp_chunk_size_spin.min_value = 4.0
	_bsp_chunk_size_spin.max_value = 64.0
	_bsp_chunk_size_spin.step = 1.0
	_bsp_chunk_size_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	chunk_row.add_child(_bsp_chunk_size_spin)

	_bsp_gen_occluders_cb = CheckBox.new()
	_bsp_gen_occluders_cb.text = "Generate OccluderInstance3D (Experimental)"
	vb.add_child(_bsp_gen_occluders_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Exact Baked Lightmaps"))

	_bsp_import_lm_cb = CheckBox.new()
	_bsp_import_lm_cb.text = "Import BSP Lightmaps"
	vb.add_child(_bsp_import_lm_cb)

	var lm_sz_row := HBoxContainer.new()
	vb.add_child(lm_sz_row)
	var lm_lbl := Label.new()
	lm_lbl.text = "Lightmap Atlas Size:"
	lm_lbl.custom_minimum_size = Vector2(240, 0)
	lm_sz_row.add_child(lm_lbl)
	_bsp_lm_atlas_opt = OptionButton.new()
	for sz in [512, 1024, 2048, 4096]:
		_bsp_lm_atlas_opt.add_item(str(sz), sz)
	_bsp_lm_atlas_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lm_sz_row.add_child(_bsp_lm_atlas_opt)

	var ob_row := HBoxContainer.new()
	vb.add_child(ob_row)
	var ob_lbl := Label.new()
	ob_lbl.text = "GoldSrc Overbright:"
	ob_lbl.custom_minimum_size = Vector2(240, 0)
	ob_row.add_child(ob_lbl)
	_bsp_lm_overbright_spin = SpinBox.new()
	_bsp_lm_overbright_spin.min_value = 0.5
	_bsp_lm_overbright_spin.max_value = 4.0
	_bsp_lm_overbright_spin.step = 0.1
	_bsp_lm_overbright_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ob_row.add_child(_bsp_lm_overbright_spin)

	var dl_row := HBoxContainer.new()
	vb.add_child(dl_row)
	var dl_lbl := Label.new()
	dl_lbl.text = "Dynamic Light Weight:"
	dl_lbl.custom_minimum_size = Vector2(240, 0)
	dl_row.add_child(dl_lbl)
	_bsp_dyn_light_spin = SpinBox.new()
	_bsp_dyn_light_spin.min_value = 0.0
	_bsp_dyn_light_spin.max_value = 1.0
	_bsp_dyn_light_spin.step = 0.05
	_bsp_dyn_light_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	dl_row.add_child(_bsp_dyn_light_spin)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Textures & Skybox"))

	var filt_row := HBoxContainer.new()
	vb.add_child(filt_row)
	var f_lbl := Label.new()
	f_lbl.text = "Texture Filter Mode:"
	f_lbl.custom_minimum_size = Vector2(240, 0)
	filt_row.add_child(f_lbl)
	_bsp_tex_filter_opt = OptionButton.new()
	_bsp_tex_filter_opt.add_item("Bilinear", 0)
	_bsp_tex_filter_opt.add_item("Point (Nearest)", 1)
	_bsp_tex_filter_opt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	filt_row.add_child(_bsp_tex_filter_opt)

	_bsp_import_sky_cb = CheckBox.new()
	_bsp_import_sky_cb.text = "Import 6-Sided Skybox"
	vb.add_child(_bsp_import_sky_cb)

	_bsp_apply_sky_cb = CheckBox.new()
	_bsp_apply_sky_cb.text = "Apply Skybox to WorldEnvironment"
	vb.add_child(_bsp_apply_sky_cb)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Light Brushes"))

	_bsp_light_brushes_cb = CheckBox.new()
	_bsp_light_brushes_cb.text = "Create Lights for Light Brushes (~, .rad, info_texlights)"
	vb.add_child(_bsp_light_brushes_cb)

	var lbi_row := HBoxContainer.new()
	vb.add_child(lbi_row)
	var lbi_lbl := Label.new()
	lbi_lbl.text = "Light Brush Intensity:"
	lbi_lbl.custom_minimum_size = Vector2(240, 0)
	lbi_row.add_child(lbi_lbl)
	_bsp_light_brush_int_spin = SpinBox.new()
	_bsp_light_brush_int_spin.min_value = 0.1
	_bsp_light_brush_int_spin.max_value = 4.0
	_bsp_light_brush_int_spin.step = 0.1
	_bsp_light_brush_int_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lbi_row.add_child(_bsp_light_brush_int_spin)

	vb.add_child(HSeparator.new())
	vb.add_child(_make_header("Entities"))

	_bsp_import_entities_cb = CheckBox.new()
	_bsp_import_entities_cb.text = "Import All Entities (Brush & Point Entities)"
	vb.add_child(_bsp_import_entities_cb)

	_bsp_include_entity_script_cb = CheckBox.new()
	_bsp_include_entity_script_cb.text = "Include Bsp Entity script"
	vb.add_child(_bsp_include_entity_script_cb)

	_bsp_lights_for_ents_cb = CheckBox.new()
	_bsp_lights_for_ents_cb.text = "Create Lights for light* Entities"
	vb.add_child(_bsp_lights_for_ents_cb)

	_bsp_import_ent_mdls_cb = CheckBox.new()
	_bsp_import_ent_mdls_cb.text = "Load Entity .mdl Models"
	vb.add_child(_bsp_import_ent_mdls_cb)

	_bsp_import_ent_mdl_anims_cb = CheckBox.new()
	_bsp_import_ent_mdl_anims_cb.text = "Import Entity .mdl Animations"
	vb.add_child(_bsp_import_ent_mdl_anims_cb)

	vb.add_child(HSeparator.new())
	var reset_btn := Button.new()
	reset_btn.text = "Reset BSP Map Settings to Defaults"
	reset_btn.pressed.connect(func() -> void:
		_apply_bsp_settings_to_ui(HalfLifeToolsSettings.default_bsp_settings())
	)
	vb.add_child(reset_btn)


func open_dialog(tab_index: int = TAB_PATHS) -> void:
	HalfLifeToolsSettings.ensure_defaults()
	_hl_folder_edit.text = HalfLifeToolsSettings.get_half_life_folder()
	_mod_custom_edit.text = HalfLifeToolsSettings.get_mod_folder()
	_extra_wads_edit.text = HalfLifeToolsSettings.get_extra_wad_folders()
	_mdl_output_folder_edit.text = HalfLifeToolsSettings.get_default_model_output_folder()
	_map_output_folder_edit.text = HalfLifeToolsSettings.get_default_map_output_folder()
	_refresh_mods_and_summary()

	_apply_mdl_settings_to_ui(HalfLifeToolsSettings.get_mdl_import_settings())
	_apply_bsp_settings_to_ui(HalfLifeToolsSettings.get_bsp_import_settings())

	var clamped_tab := clampi(tab_index, 0, _tabs.get_tab_count() - 1)
	_tabs.current_tab = clamped_tab
	_on_tab_changed(clamped_tab)
	popup_centered()


func _on_tab_changed(tab: int) -> void:
	match tab:
		TAB_MDL:
			title = "Half-Life Tools — MDL Import Settings"
		TAB_BSP:
			title = "Half-Life Tools — BSP Map Import Settings"
		_:
			title = "Half-Life Tools — Settings"


func _apply_mdl_settings_to_ui(opts: Dictionary) -> void:
	_mdl_spawn_cb.button_pressed = bool(opts.get("spawn_in_active_scene", true))
	_mdl_save_cb.button_pressed = bool(opts.get("save_scene_and_resources", true))
	_mdl_scale_spin.value = float(opts.get("scale", GoldSrcCoordinates.DEFAULT_SCALE))
	_mdl_skin_spin.value = float(opts.get("skin_family", 0))
	_mdl_only_default_bp_cb.button_pressed = bool(opts.get("only_default_bodypart_models", false))
	_mdl_anims_cb.button_pressed = bool(opts.get("import_animations", true))
	_mdl_zero_motion_cb.button_pressed = bool(opts.get("zero_motion_bone_movement", true))
	_mdl_events_cb.button_pressed = bool(opts.get("import_animation_events", true))
	_mdl_cutout_cb.button_pressed = bool(opts.get("use_cutout_for_masked_textures", true))
	_select_option_by_id(_mdl_filter_opt, int(opts.get("texture_filter_mode", 0)))
	_mdl_hitboxes_cb.button_pressed = bool(opts.get("import_hitboxes", true))
	_mdl_hitboxes_trigger_cb.button_pressed = bool(opts.get("hitbox_colliders_as_triggers", true))
	_mdl_attachments_cb.button_pressed = bool(opts.get("import_attachments", true))
	_mdl_import_weapons_cb.button_pressed = bool(opts.get("import_player_weapons", false))
	var sel_weapons: PackedStringArray = HalfLifeToolsSettings._coerce_like(
		opts.get("selected_p_weapons", HalfLifeToolsSettings.default_p_weapon_ids()),
		HalfLifeToolsSettings.default_p_weapon_ids()
	)
	_rebuild_weapon_checkboxes(sel_weapons)


func _rebuild_weapon_checkboxes(selected_ids: PackedStringArray) -> void:
	var selected_set: Dictionary = {}
	for wid in selected_ids:
		selected_set[String(wid).strip_edges().to_lower()] = true

	for child in _mdl_weapons_grid.get_children():
		child.queue_free()
	_mdl_weapon_checkboxes.clear()

	for w in HalfLifeToolsSettings.get_available_p_weapons():
		var wid := String(w["id"]).to_lower()
		var cb := CheckBox.new()
		cb.text = String(w["label"])
		cb.button_pressed = selected_set.has(wid)
		cb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_mdl_weapons_grid.add_child(cb)
		_mdl_weapon_checkboxes[wid] = cb


func _set_all_weapon_checkboxes(checked: bool) -> void:
	for wid in _mdl_weapon_checkboxes.keys():
		var cb: CheckBox = _mdl_weapon_checkboxes[wid]
		if cb != null:
			cb.button_pressed = checked


func _get_selected_weapon_ids() -> PackedStringArray:
	var ids := PackedStringArray()
	for w in HalfLifeToolsSettings.get_available_p_weapons():
		var wid := String(w["id"]).to_lower()
		if _mdl_weapon_checkboxes.has(wid):
			var cb: CheckBox = _mdl_weapon_checkboxes[wid]
			if cb != null and cb.button_pressed:
				ids.append(wid)
	return ids


func _apply_bsp_settings_to_ui(opts: Dictionary) -> void:
	_bsp_spawn_cb.button_pressed = bool(opts.get("spawn_in_active_scene", true))
	_bsp_save_cb.button_pressed = bool(opts.get("save_scene_and_resources", true))
	_bsp_scale_spin.value = float(opts.get("scale", GoldSrcCoordinates.DEFAULT_SCALE))
	_bsp_hide_sky_cb.button_pressed = bool(opts.get("hide_sky_brushes", true))
	_bsp_gen_colliders_cb.button_pressed = bool(opts.get("generate_colliders", true))
	_bsp_gen_clip_cb.button_pressed = bool(opts.get("generate_clip_colliders", true))
	_select_option_by_id(_bsp_illusionary_opt, int(opts.get("illusionary_collider_mode", BspMapBuilder.ILLUSIONARY_SOLID)))
	_bsp_split_chunks_cb.button_pressed = bool(opts.get("split_world_for_occlusion_culling", true))
	_bsp_chunk_size_spin.value = float(opts.get("world_chunk_size", 16.0))
	_bsp_gen_occluders_cb.button_pressed = bool(opts.get("generate_occluders_for_occlusion_culling", false))
	_bsp_import_lm_cb.button_pressed = bool(opts.get("import_lightmaps", true))
	_select_option_by_id(_bsp_lm_atlas_opt, int(opts.get("lightmap_atlas_size", 2048)))
	_bsp_lm_overbright_spin.value = float(opts.get("lightmap_overbright", 2.0))
	_bsp_dyn_light_spin.value = float(opts.get("dynamic_light_weight", 0.25))
	_select_option_by_id(_bsp_tex_filter_opt, int(opts.get("texture_filter_mode", 0)))
	_bsp_import_sky_cb.button_pressed = bool(opts.get("import_skybox", true))
	_bsp_apply_sky_cb.button_pressed = bool(opts.get("apply_skybox_to_world_environment", true))
	_bsp_light_brushes_cb.button_pressed = bool(opts.get("create_lights_for_light_brushes", true))
	_bsp_light_brush_int_spin.value = float(opts.get("light_brush_intensity", 1.0))
	_bsp_import_entities_cb.button_pressed = bool(opts.get("import_entities", true))
	_bsp_include_entity_script_cb.button_pressed = bool(opts.get("include_bsp_entity_script", false))
	_bsp_lights_for_ents_cb.button_pressed = bool(opts.get("create_lights_for_light_entities", false))
	_bsp_import_ent_mdls_cb.button_pressed = bool(opts.get("import_entity_models", true))
	_bsp_import_ent_mdl_anims_cb.button_pressed = bool(opts.get("import_entity_model_animations", false))


func _collect_mdl_settings_from_ui() -> Dictionary:
	return {
		"spawn_in_active_scene": _mdl_spawn_cb.button_pressed,
		"save_scene_and_resources": _mdl_save_cb.button_pressed,
		"scale": float(_mdl_scale_spin.value),
		"skin_family": int(_mdl_skin_spin.value),
		"only_default_bodypart_models": _mdl_only_default_bp_cb.button_pressed,
		"import_animations": _mdl_anims_cb.button_pressed,
		"zero_motion_bone_movement": _mdl_zero_motion_cb.button_pressed,
		"import_animation_events": _mdl_events_cb.button_pressed,
		"use_cutout_for_masked_textures": _mdl_cutout_cb.button_pressed,
		"texture_filter_mode": _mdl_filter_opt.get_selected_id(),
		"import_hitboxes": _mdl_hitboxes_cb.button_pressed,
		"hitbox_colliders_as_triggers": _mdl_hitboxes_trigger_cb.button_pressed,
		"import_attachments": _mdl_attachments_cb.button_pressed,
		"import_player_weapons": _mdl_import_weapons_cb.button_pressed,
		"selected_p_weapons": _get_selected_weapon_ids(),
	}


func _collect_bsp_settings_from_ui() -> Dictionary:
	return {
		"spawn_in_active_scene": _bsp_spawn_cb.button_pressed,
		"save_scene_and_resources": _bsp_save_cb.button_pressed,
		"scale": float(_bsp_scale_spin.value),
		"hide_sky_brushes": _bsp_hide_sky_cb.button_pressed,
		"generate_colliders": _bsp_gen_colliders_cb.button_pressed,
		"generate_clip_colliders": _bsp_gen_clip_cb.button_pressed,
		"illusionary_collider_mode": _bsp_illusionary_opt.get_selected_id(),
		"split_world_for_occlusion_culling": _bsp_split_chunks_cb.button_pressed,
		"world_chunk_size": float(_bsp_chunk_size_spin.value),
		"generate_occluders_for_occlusion_culling": _bsp_gen_occluders_cb.button_pressed,
		"import_lightmaps": _bsp_import_lm_cb.button_pressed,
		"lightmap_atlas_size": _bsp_lm_atlas_opt.get_selected_id(),
		"lightmap_overbright": float(_bsp_lm_overbright_spin.value),
		"dynamic_light_weight": float(_bsp_dyn_light_spin.value),
		"texture_filter_mode": _bsp_tex_filter_opt.get_selected_id(),
		"import_skybox": _bsp_import_sky_cb.button_pressed,
		"apply_skybox_to_world_environment": _bsp_apply_sky_cb.button_pressed,
		"create_lights_for_light_brushes": _bsp_light_brushes_cb.button_pressed,
		"light_brush_intensity": float(_bsp_light_brush_int_spin.value),
		"import_entities": _bsp_import_entities_cb.button_pressed,
		"include_bsp_entity_script": _bsp_include_entity_script_cb.button_pressed,
		"create_lights_for_light_entities": _bsp_lights_for_ents_cb.button_pressed,
		"import_entity_models": _bsp_import_ent_mdls_cb.button_pressed,
		"import_entity_model_animations": _bsp_import_ent_mdl_anims_cb.button_pressed,
	}


func _save_settings() -> void:
	HalfLifeToolsSettings.set_half_life_folder(_hl_folder_edit.text)
	HalfLifeToolsSettings.set_mod_folder(_mod_custom_edit.text)
	HalfLifeToolsSettings.set_extra_wad_folders(_extra_wads_edit.text)
	HalfLifeToolsSettings.set_default_model_output_folder(_mdl_output_folder_edit.text)
	HalfLifeToolsSettings.set_default_map_output_folder(_map_output_folder_edit.text)
	HalfLifeToolsSettings.set_mdl_import_settings(_collect_mdl_settings_from_ui())
	HalfLifeToolsSettings.set_bsp_import_settings(_collect_bsp_settings_from_ui())


func _make_header(text: String) -> Label:
	var lbl := Label.new()
	lbl.text = text
	lbl.add_theme_font_size_override("font_size", 14)
	return lbl


func _select_option_by_id(opt: OptionButton, target_id: int) -> void:
	for i in range(opt.item_count):
		if opt.get_item_id(i) == target_id:
			opt.select(i)
			return
	if opt.item_count > 0:
		opt.select(0)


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
