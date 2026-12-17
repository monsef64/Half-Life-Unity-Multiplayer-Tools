@tool
class_name HalfLifeToolsSettings
extends RefCounted

## Stores and resolves Half-Life installation paths (WADs, skyboxes, models, maps, RAD files)
## via Godot EditorSettings, plus shared scene/resource helpers.

const PREF_HL_FOLDER := "halflife_tools/half_life_folder"
const PREF_MOD_FOLDER := "halflife_tools/mod_folder"
const PREF_EXTRA_WADS := "halflife_tools/extra_wad_folders"
const PREF_MODEL_OUTPUT := "halflife_tools/default_model_output_folder"
const PREF_MAP_OUTPUT := "halflife_tools/default_map_output_folder"

const PREF_MDL_PREFIX := "halflife_tools/mdl/"
const PREF_BSP_PREFIX := "halflife_tools/bsp/"

# Standard Half-Life 1 p_*.mdl weapons in canonical game slot/weapon order.
const STANDARD_P_WEAPONS := [
	{"id": "p_crowbar", "label": "1. Crowbar (p_crowbar.mdl)", "file": "p_crowbar.mdl"},
	{"id": "p_9mmhandgun", "label": "2. 9mm Handgun / Glock (p_9mmhandgun.mdl)", "file": "p_9mmhandgun.mdl"},
	{"id": "p_357", "label": "2. .357 Magnum (p_357.mdl)", "file": "p_357.mdl"},
	{"id": "p_9mmar", "label": "3. MP5 / 9mm AR (p_9mmAR.mdl)", "file": "p_9mmAR.mdl"},
	{"id": "p_shotgun", "label": "3. Shotgun (p_shotgun.mdl)", "file": "p_shotgun.mdl"},
	{"id": "p_crossbow", "label": "3. Crossbow (p_crossbow.mdl)", "file": "p_crossbow.mdl"},
	{"id": "p_rpg", "label": "4. RPG (p_rpg.mdl)", "file": "p_rpg.mdl"},
	{"id": "p_gauss", "label": "4. Gauss / Tau Cannon (p_gauss.mdl)", "file": "p_gauss.mdl"},
	{"id": "p_egon", "label": "4. Egon / Gluon Gun (p_egon.mdl)", "file": "p_egon.mdl"},
	{"id": "p_hgun", "label": "4. Hornet Gun (p_hgun.mdl)", "file": "p_hgun.mdl"},
	{"id": "p_grenade", "label": "5. Hand Grenade (p_grenade.mdl)", "file": "p_grenade.mdl"},
	{"id": "p_satchel", "label": "5. Satchel Charge (p_satchel.mdl)", "file": "p_satchel.mdl"},
	{"id": "p_tripmine", "label": "5. Tripmine (p_tripmine.mdl)", "file": "p_tripmine.mdl"},
	{"id": "p_squeak", "label": "5. Snark (p_squeak.mdl)", "file": "p_squeak.mdl"},
]


static func _es() -> EditorSettings:
	return EditorInterface.get_editor_settings() if Engine.is_editor_hint() else null


static func default_p_weapon_ids() -> PackedStringArray:
	var ids := PackedStringArray()
	for entry in STANDARD_P_WEAPONS:
		ids.append(String(entry["id"]))
	return ids


static func default_mdl_settings() -> Dictionary:
	var d := MdlPlayerModelBuilder.default_options()
	d.erase("p_weapon_files")
	d["spawn_in_active_scene"] = true
	d["save_scene_and_resources"] = true
	d["import_player_weapons"] = false
	d["selected_p_weapons"] = default_p_weapon_ids()
	return d


static func default_bsp_settings() -> Dictionary:
	var d := BspMapBuilder.default_options()
	d["spawn_in_active_scene"] = true
	d["save_scene_and_resources"] = true
	return d


static func ensure_defaults() -> void:
	var es := _es()
	if es == null:
		return
	if not es.has_setting(PREF_HL_FOLDER):
		es.set_setting(PREF_HL_FOLDER, "")
	if not es.has_setting(PREF_MOD_FOLDER):
		es.set_setting(PREF_MOD_FOLDER, "valve")
	if not es.has_setting(PREF_EXTRA_WADS):
		es.set_setting(PREF_EXTRA_WADS, "")
	if not es.has_setting(PREF_MODEL_OUTPUT):
		es.set_setting(PREF_MODEL_OUTPUT, "res://half_life_models")
	if not es.has_setting(PREF_MAP_OUTPUT):
		es.set_setting(PREF_MAP_OUTPUT, "res://half_life_maps")

	var mdl_defs := default_mdl_settings()
	for k in mdl_defs.keys():
		var full_key := PREF_MDL_PREFIX + String(k)
		if not es.has_setting(full_key):
			es.set_setting(full_key, mdl_defs[k])

	var bsp_defs := default_bsp_settings()
	for k in bsp_defs.keys():
		var full_key := PREF_BSP_PREFIX + String(k)
		if not es.has_setting(full_key):
			es.set_setting(full_key, bsp_defs[k])


static func get_half_life_folder() -> String:
	var es := _es()
	if es != null and es.has_setting(PREF_HL_FOLDER):
		return String(es.get_setting(PREF_HL_FOLDER)).strip_edges()
	return ""


static func set_half_life_folder(val: String) -> void:
	var es := _es()
	if es != null:
		es.set_setting(PREF_HL_FOLDER, val.strip_edges())


static func get_mod_folder() -> String:
	var es := _es()
	if es != null and es.has_setting(PREF_MOD_FOLDER):
		var m := String(es.get_setting(PREF_MOD_FOLDER)).strip_edges()
		return m if not m.is_empty() else "valve"
	return "valve"


static func set_mod_folder(val: String) -> void:
	var es := _es()
	if es != null:
		var m := val.strip_edges()
		es.set_setting(PREF_MOD_FOLDER, m if not m.is_empty() else "valve")


static func get_extra_wad_folders() -> String:
	var es := _es()
	if es != null and es.has_setting(PREF_EXTRA_WADS):
		return String(es.get_setting(PREF_EXTRA_WADS)).strip_edges()
	return ""


static func set_extra_wad_folders(val: String) -> void:
	var es := _es()
	if es != null:
		es.set_setting(PREF_EXTRA_WADS, val.strip_edges())


static func get_default_model_output_folder() -> String:
	var es := _es()
	if es != null and es.has_setting(PREF_MODEL_OUTPUT):
		var f := String(es.get_setting(PREF_MODEL_OUTPUT)).strip_edges()
		return f if not f.is_empty() else "res://half_life_models"
	return "res://half_life_models"


static func set_default_model_output_folder(val: String) -> void:
	var es := _es()
	if es != null:
		var f := val.strip_edges()
		es.set_setting(PREF_MODEL_OUTPUT, f if not f.is_empty() else "res://half_life_models")


static func get_default_map_output_folder() -> String:
	var es := _es()
	if es != null and es.has_setting(PREF_MAP_OUTPUT):
		var f := String(es.get_setting(PREF_MAP_OUTPUT)).strip_edges()
		return f if not f.is_empty() else "res://half_life_maps"
	return "res://half_life_maps"


static func set_default_map_output_folder(val: String) -> void:
	var es := _es()
	if es != null:
		var f := val.strip_edges()
		es.set_setting(PREF_MAP_OUTPUT, f if not f.is_empty() else "res://half_life_maps")


static func get_mdl_import_settings() -> Dictionary:
	var result := default_mdl_settings()
	var es := _es()
	if es == null:
		return result
	for k in result.keys():
		var full_key := PREF_MDL_PREFIX + String(k)
		if es.has_setting(full_key):
			result[k] = _coerce_like(es.get_setting(full_key), result[k])
	return result


static func set_mdl_import_settings(opts: Dictionary) -> void:
	var es := _es()
	if es == null:
		return
	var defs := default_mdl_settings()
	for k in defs.keys():
		if opts.has(k):
			es.set_setting(PREF_MDL_PREFIX + String(k), _coerce_like(opts[k], defs[k]))


static func reset_mdl_import_settings() -> void:
	set_mdl_import_settings(default_mdl_settings())


static func get_bsp_import_settings() -> Dictionary:
	var result := default_bsp_settings()
	var es := _es()
	if es == null:
		return result
	for k in result.keys():
		var full_key := PREF_BSP_PREFIX + String(k)
		if es.has_setting(full_key):
			result[k] = _coerce_like(es.get_setting(full_key), result[k])
	return result


static func set_bsp_import_settings(opts: Dictionary) -> void:
	var es := _es()
	if es == null:
		return
	var defs := default_bsp_settings()
	for k in defs.keys():
		if opts.has(k):
			es.set_setting(PREF_BSP_PREFIX + String(k), _coerce_like(opts[k], defs[k]))


static func reset_bsp_import_settings() -> void:
	set_bsp_import_settings(default_bsp_settings())


static func _coerce_like(val: Variant, default_val: Variant) -> Variant:
	match typeof(default_val):
		TYPE_BOOL:
			return bool(val)
		TYPE_INT:
			return int(val)
		TYPE_FLOAT:
			return float(val)
		TYPE_STRING:
			return String(val)
		TYPE_PACKED_STRING_ARRAY:
			var arr := PackedStringArray()
			if val is PackedStringArray:
				return val
			elif val is Array:
				for item in val:
					arr.append(String(item))
				return arr
			elif val is String:
				for part in String(val).split(",", false):
					var s := part.strip_edges()
					if not s.is_empty():
						arr.append(s)
				return arr
			return default_val
		_:
			return val


static func get_available_p_weapons() -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	var seen: Dictionary = {}
	for entry in STANDARD_P_WEAPONS:
		var id := String(entry["id"]).to_lower()
		seen[id] = true
		result.append(entry.duplicate())

	var extras: Array[Dictionary] = []
	for search_root in get_search_folders_for_current_config(""):
		var models_dir := _find_subdir_ci(search_root, ["models"])
		if models_dir.is_empty():
			continue
		var da := DirAccess.open(models_dir)
		if da == null:
			continue
		for f in da.get_files():
			var lower := f.to_lower()
			if not lower.begins_with("p_") or not lower.ends_with(".mdl"):
				continue
			var base_id := f.get_basename().to_lower()
			if seen.has(base_id):
				continue
			seen[base_id] = true
			extras.append({
				"id": base_id,
				"label": "%s (%s)" % [f.get_basename(), f],
				"file": f,
			})

	extras.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return String(a["id"]) < String(b["id"]))
	for ex in extras:
		result.append(ex)
	return result


static func resolve_p_weapon_file(weapon_file: String, player_mdl_path: String = "") -> String:
	var clean_file := weapon_file.strip_edges()
	if clean_file.is_empty():
		return ""

	if not player_mdl_path.is_empty():
		var mdl_dir := player_mdl_path.get_base_dir()
		if not mdl_dir.is_empty():
			for candidate_dir in [
				mdl_dir,
				mdl_dir.get_base_dir(),
				mdl_dir.get_base_dir().get_base_dir(),
				_find_subdir_ci(mdl_dir, ["models"]),
			]:
				var found := _find_file_ci(candidate_dir, clean_file)
				if not found.is_empty():
					return found

	return resolve_relative_asset_file("models/" + clean_file, player_mdl_path)


static func resolve_selected_p_weapon_entries(selected_ids: PackedStringArray, player_mdl_path: String = "") -> Array[Dictionary]:
	var selected_set: Dictionary = {}
	for s in selected_ids:
		var key := String(s).strip_edges().to_lower()
		if not key.is_empty():
			selected_set[key] = true

	var entries: Array[Dictionary] = []
	if selected_set.is_empty():
		return entries

	for w in get_available_p_weapons():
		var wid := String(w["id"]).to_lower()
		var wfile := String(w["file"])
		if not selected_set.has(wid) and not selected_set.has(wfile.to_lower()):
			continue
		var disk_path := resolve_p_weapon_file(wfile, player_mdl_path)
		if disk_path.is_empty():
			continue
		entries.append({
			"id": String(w["id"]),
			"file": wfile,
			"path": disk_path,
		})
	return entries


static func is_valid_half_life_folder(folder_path: String = "") -> bool:
	var root := folder_path if not folder_path.is_empty() else get_half_life_folder()
	if root.strip_edges().is_empty() or not DirAccess.dir_exists_absolute(root):
		return false
	return DirAccess.dir_exists_absolute(root.path_join("valve")) or FileAccess.file_exists(root.path_join("hl.exe")) or not detect_mod_folders(root).is_empty()


static func detect_mod_folders(root_path: String = "") -> Array[String]:
	var mods: Array[String] = []
	var root := root_path if not root_path.is_empty() else get_half_life_folder()
	if root.strip_edges().is_empty() or not DirAccess.dir_exists_absolute(root):
		return mods

	var da := DirAccess.open(root)
	if da == null:
		return mods

	for d in da.get_directories():
		if d.begins_with("."):
			continue
		var sub := root.path_join(d)
		var looks_like_mod := FileAccess.file_exists(sub.path_join("liblist.gam")) or FileAccess.file_exists(sub.path_join("halflife.wad")) or DirAccess.dir_exists_absolute(sub.path_join("maps"))
		if not looks_like_mod:
			var sub_da := DirAccess.open(sub)
			if sub_da != null:
				for f in sub_da.get_files():
					if f.get_extension().to_lower() == "wad":
						looks_like_mod = true
						break
		if looks_like_mod:
			mods.append(d)

	mods.sort_custom(func(a: String, b: String) -> bool: return a.to_lower() < b.to_lower())
	return mods


static func get_search_folders_for_current_config(bsp_file_path: String = "") -> Array[String]:
	var folders: Array[String] = []
	var added: Dictionary = {}

	var add_if_exists := func(path: String) -> void:
		if path.strip_edges().is_empty() or not DirAccess.dir_exists_absolute(path):
			return
		var key := path.simplify_path().to_lower()
		if not added.has(key):
			added[key] = true
			folders.append(path)

	if not bsp_file_path.is_empty():
		var bsp_dir := bsp_file_path.get_base_dir()
		add_if_exists.call(bsp_dir)
		if not bsp_dir.is_empty():
			var mod_dir := bsp_dir.get_base_dir()
			add_if_exists.call(mod_dir)
			add_if_exists.call(mod_dir.path_join("wads"))
			var parent_root := mod_dir.get_base_dir()
			if not parent_root.is_empty() and DirAccess.dir_exists_absolute(parent_root.path_join("valve")):
				add_if_exists.call(parent_root.path_join("valve"))
				add_if_exists.call(parent_root.path_join("valve_hd"))
				add_if_exists.call(parent_root)

	var hl_root := get_half_life_folder()
	if hl_root.is_empty() or not DirAccess.dir_exists_absolute(hl_root):
		for candidate_hl in _get_common_half_life_paths():
			if is_valid_half_life_folder(candidate_hl):
				hl_root = candidate_hl
				break

	if not hl_root.is_empty() and DirAccess.dir_exists_absolute(hl_root):
		var mod := get_mod_folder()
		add_if_exists.call(hl_root.path_join(mod))
		add_if_exists.call(hl_root.path_join(mod + "_hd"))
		add_if_exists.call(hl_root.path_join("valve"))
		add_if_exists.call(hl_root.path_join("valve_hd"))
		add_if_exists.call(hl_root)

	var res_root := ProjectSettings.globalize_path("res://")
	if not res_root.is_empty():
		add_if_exists.call(res_root)
		add_if_exists.call(res_root.path_join("wads"))

	var extra := get_extra_wad_folders()
	if not extra.is_empty():
		for part in extra.split(";", false):
			add_if_exists.call(part.strip_edges())

	return folders


static func _get_common_half_life_paths() -> Array[String]:
	var home := OS.get_environment("HOME")
	if home.is_empty():
		home = OS.get_environment("USERPROFILE")
	var list: Array[String] = [
		"C:/Program Files (x86)/Steam/steamapps/common/Half-Life",
		"C:/Program Files/Steam/steamapps/common/Half-Life",
		"D:/SteamLibrary/steamapps/common/Half-Life",
		"E:/SteamLibrary/steamapps/common/Half-Life",
	]
	if not home.is_empty():
		list.append(home.path_join(".local/share/Steam/steamapps/common/Half-Life"))
		list.append(home.path_join(".steam/steam/steamapps/common/Half-Life"))
		list.append(home.path_join("Library/Application Support/Steam/steamapps/common/Half-Life"))
	return list


static func resolve_sky_face_path(sky_face_base: String, bsp_file_path: String = "") -> String:
	if sky_face_base.strip_edges().is_empty():
		return ""
	var exts := [".tga", ".bmp"]
	for root in get_search_folders_for_current_config(bsp_file_path):
		var env_dir := _find_subdir_ci(root, ["gfx", "env"])
		if env_dir.is_empty():
			continue
		for ext in exts:
			var match_path := _find_file_ci(env_dir, sky_face_base + ext)
			if not match_path.is_empty():
				return match_path
	return ""


static func resolve_rad_files(bsp_file_path: String = "") -> Array[String]:
	var results: Array[String] = []
	var added: Dictionary = {}
	var try_add := func(p: String) -> void:
		if not p.is_empty() and FileAccess.file_exists(p):
			var key := p.simplify_path().to_lower()
			if not added.has(key):
				added[key] = true
				results.append(p)

	var roots := get_search_folders_for_current_config(bsp_file_path)
	for i in range(roots.size() - 1, -1, -1):
		try_add.call(_find_file_ci(roots[i], "lights.rad"))

	if not bsp_file_path.is_empty():
		var bsp_dir := bsp_file_path.get_base_dir()
		var map_rad := bsp_file_path.get_file().get_basename() + ".rad"
		if not bsp_dir.is_empty():
			try_add.call(_find_file_ci(bsp_dir, map_rad))

	return results


static func resolve_relative_asset_file(relative_path: String, bsp_file_path: String = "") -> String:
	if relative_path.strip_edges().is_empty():
		return ""
	var norm := relative_path.strip_edges().replace("\\", "/").lstrip("/")
	var segments := norm.split("/", false)
	if segments.is_empty():
		return ""

	for root in get_search_folders_for_current_config(bsp_file_path):
		var current := root
		var sub_dirs: Array[String] = []
		for s in range(segments.size() - 1):
			sub_dirs.append(segments[s])
		if not sub_dirs.is_empty():
			current = _find_subdir_ci(current, sub_dirs)
		if not current.is_empty():
			var found := _find_file_ci(current, segments[segments.size() - 1])
			if not found.is_empty():
				return found
	return ""


static func make_bsp_resolver(bsp_file_path: String) -> Dictionary:
	return {
		"resolve_sky_face": func(face_name: String) -> String: return resolve_sky_face_path(face_name, bsp_file_path),
		"resolve_model_file": func(rel_path: String) -> String: return resolve_relative_asset_file(rel_path, bsp_file_path),
		"resolve_rad_files": func() -> Array[String]: return resolve_rad_files(bsp_file_path),
	}


static func set_owner_recursive(node: Node, owner_node: Node) -> void:
	for child in node.get_children():
		child.owner = owner_node
		set_owner_recursive(child, owner_node)


static func ensure_res_dir(res_dir: String) -> void:
	var abs_dir := ProjectSettings.globalize_path(res_dir)
	if not DirAccess.dir_exists_absolute(abs_dir):
		DirAccess.make_dir_recursive_absolute(abs_dir)


static func spawn_node_in_active_scene(node: Node3D) -> void:
	var edited_root := EditorInterface.get_edited_scene_root()
	if edited_root != null:
		edited_root.add_child(node)
		node.owner = edited_root
		set_owner_recursive(node, edited_root)
		EditorInterface.edit_node(node)
	else:
		# No open scene: just notify user or save as scene
		push_warning("[Half-Life Tools] No active edited scene is open in Godot. Open or create a 3D scene first, or enable 'Save Scene (.tscn) & Assets'.")


static func save_scene_and_resources(root: Node3D, build_result: Dictionary, base_res_folder: String) -> String:
	var clean_name := sanitize_file_name(root.name, "HalfLifeAsset")
	var asset_dir := base_res_folder.rstrip("/").path_join(clean_name)
	ensure_res_dir(asset_dir)

	var tex_dir := asset_dir.path_join("Textures")
	var mat_dir := asset_dir.path_join("Materials")
	var mesh_dir := asset_dir.path_join("Meshes")
	var anim_dir := asset_dir.path_join("Animations")

	var tex_used_paths: Dictionary = {}
	_save_resource_list(build_result.get("textures", []), tex_dir, ".res", tex_used_paths)
	_save_resource_list(build_result.get("lightmap_atlases", []), tex_dir, ".res", tex_used_paths)

	var mat_used_paths: Dictionary = {}
	_save_resource_list(build_result.get("materials", []), mat_dir, ".tres", mat_used_paths)
	var sky_mat = build_result.get("skybox_material", null)
	if sky_mat is Resource:
		ensure_res_dir(mat_dir)
		var sky_path := mat_dir.path_join("%s.tres" % sanitize_file_name((sky_mat as Resource).resource_name, "Skybox"))
		ResourceSaver.save(sky_mat, sky_path)
		(sky_mat as Resource).take_over_path(sky_path)
	_save_resource_list(build_result.get("meshes", []), mesh_dir, ".res")
	_save_resource_list(build_result.get("clips", []), anim_dir, ".tres")

	root.owner = null
	set_owner_recursive(root, root)
	var packed := PackedScene.new()
	var err := packed.pack(root)
	if err != OK:
		push_error("[Half-Life Tools] Failed to pack scene (%d)." % err)
		return ""

	var tscn_path := asset_dir.path_join("%s.tscn" % clean_name)
	err = ResourceSaver.save(packed, tscn_path)
	if err != OK:
		push_error("[Half-Life Tools] Failed to save scene '%s' (%d)." % [tscn_path, err])
		return ""

	if Engine.is_editor_hint():
		EditorInterface.get_resource_filesystem().scan()
	return tscn_path


static func _save_resource_list(list: Array, folder: String, ext: String, used_paths: Dictionary = {}) -> void:
	if list.is_empty():
		return
	var saved_any := false
	var seen: Dictionary = {}

	for i in range(list.size()):
		var res = list[i]
		if not (res is Resource):
			continue
		var r := res as Resource
		var rid := r.get_instance_id()
		if seen.has(rid):
			continue
		seen[rid] = true

		if not saved_any:
			ensure_res_dir(folder)
			saved_any = true

		var base_name := sanitize_file_name(r.resource_name if not r.resource_name.is_empty() else ("asset_%d" % i), "asset_%d" % i)
		var cand := folder.path_join(base_name + ext)
		var suffix := 1
		while used_paths.has(cand.to_lower()):
			cand = folder.path_join("%s_%d%s" % [base_name, suffix, ext])
			suffix += 1
		used_paths[cand.to_lower()] = true
		ResourceSaver.save(r, cand)
		r.take_over_path(cand)


static func sanitize_file_name(raw_name: String, fallback: String = "unnamed") -> String:
	var c := raw_name.strip_edges().replace("/", "_").replace("\\", "_").replace(":", "_").replace("*", "_").replace("?", "_").replace("\"", "_").replace("<", "_").replace(">", "_").replace("|", "_")
	return c if not c.is_empty() else fallback


static func _find_subdir_ci(root: String, names: Array[String]) -> String:
	var current := root
	for n in names:
		if current.is_empty() or not DirAccess.dir_exists_absolute(current):
			return ""
		var exact := current.path_join(n)
		if DirAccess.dir_exists_absolute(exact):
			current = exact
			continue
		var da := DirAccess.open(current)
		if da == null:
			return ""
		var found := ""
		var lower_n := n.to_lower()
		for d in da.get_directories():
			if d.to_lower() == lower_n:
				found = current.path_join(d)
				break
		if found.is_empty():
			return ""
		current = found
	return current


static func _find_file_ci(directory: String, file_name: String) -> String:
	if directory.is_empty() or not DirAccess.dir_exists_absolute(directory):
		return ""
	var exact := directory.path_join(file_name)
	if FileAccess.file_exists(exact):
		return exact
	var da := DirAccess.open(directory)
	if da == null:
		return ""
	var lower_f := file_name.to_lower()
	for f in da.get_files():
		if f.to_lower() == lower_f:
			return directory.path_join(f)
	return ""
