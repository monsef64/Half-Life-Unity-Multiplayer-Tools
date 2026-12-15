@tool
class_name BspV30Parser
extends RefCounted

## Parses GoldSrc (Half-Life 1) BSP v30 binary files including geometry, exact lightmap data,
## embedded and external WAD3 textures, sub-models, and all entity definitions.

const VERSION_GOLDSRC := 30
const HEADER_LUMPS := 15

const LUMP_ENTITIES := 0
const LUMP_PLANES := 1
const LUMP_TEXTURES := 2
const LUMP_VERTEXES := 3
const LUMP_VISIBILITY := 4
const LUMP_NODES := 5
const LUMP_TEXINFO := 6
const LUMP_FACES := 7
const LUMP_LIGHTING := 8
const LUMP_CLIPNODES := 9
const LUMP_LEAFS := 10
const LUMP_MARKSURFACES := 11
const LUMP_EDGES := 12
const LUMP_SURFEDGES := 13
const LUMP_MODELS := 14

const TEX_SPECIAL_FLAG := 1
const MAX_LIGHTMAPS := 4


static func parse_file(file_path: String, wad_search_folders: Array[String] = []) -> Dictionary:
	var reader := GoldSrcBinaryReader.from_file(file_path)
	if reader == null:
		push_error("[BspV30Parser] Cannot open BSP file: %s" % file_path)
		return {}

	reader.seek(0)
	var version := reader.read_i32()
	if version != VERSION_GOLDSRC:
		push_error("[BspV30Parser] Unsupported BSP version %d (expected 30)." % version)
		return {}

	var lumps: Array[Dictionary] = []
	lumps.resize(HEADER_LUMPS)
	for i in range(HEADER_LUMPS):
		lumps[i] = {
			"ofs": reader.read_i32(),
			"len": reader.read_i32(),
		}

	var entities := _read_entities(reader, lumps[LUMP_ENTITIES])
	var planes := _read_planes(reader, lumps[LUMP_PLANES])
	var vertices := _read_vertices(reader, lumps[LUMP_VERTEXES])
	var tex_infos := _read_tex_infos(reader, lumps[LUMP_TEXINFO])
	var faces := _read_faces(reader, lumps[LUMP_FACES])
	var edges := _read_edges(reader, lumps[LUMP_EDGES])
	var surf_edges := _read_surf_edges(reader, lumps[LUMP_SURFEDGES])
	var models := _read_models(reader, lumps[LUMP_MODELS])
	var lighting := _read_lighting(reader, lumps[LUMP_LIGHTING])

	var required_wads := _extract_required_wad_names(entities)
	var resolved_wad_files: Array[String] = []
	var missing_textures: Array[String] = []
	var textures := _read_textures(
		reader,
		lumps[LUMP_TEXTURES],
		file_path,
		required_wads,
		wad_search_folders,
		resolved_wad_files,
		missing_textures
	)

	var map_name := file_path.get_file().get_basename()
	if map_name.is_empty():
		map_name = "HalfLifeMap"

	return {
		"version": version,
		"map_name": map_name,
		"source_file_path": file_path,
		"planes": planes,
		"vertices": vertices,
		"tex_infos": tex_infos,
		"faces": faces,
		"edges": edges,
		"surf_edges": surf_edges,
		"models": models,
		"textures": textures,
		"lighting_data": lighting,
		"entities": entities,
		"required_wads": required_wads,
		"resolved_wad_files": resolved_wad_files,
		"missing_textures": missing_textures,
	}


static func _read_entities(reader: GoldSrcBinaryReader, lump: Dictionary) -> Array[Dictionary]:
	var ofs: int = lump["ofs"]
	var ln: int = lump["len"]
	if ln <= 0 or ofs <= 0 or ofs + ln > reader.length:
		return []
	reader.seek(ofs)
	var bytes := reader.read_bytes(ln)
	var nul := bytes.find(0)
	if nul >= 0:
		bytes = bytes.slice(0, nul)
	var text := bytes.get_string_from_ascii()
	return BspEntityParser.parse(text)


static func _read_planes(reader: GoldSrcBinaryReader, lump: Dictionary) -> Array[Dictionary]:
	var count: int = lump["len"] / 20
	var list: Array[Dictionary] = []
	if count <= 0:
		return list
	reader.seek(lump["ofs"])
	list.resize(count)
	for i in range(count):
		list[i] = {
			"normal": reader.read_vec3(),
			"dist": reader.read_f32(),
			"type": reader.read_i32(),
		}
	return list


static func _read_vertices(reader: GoldSrcBinaryReader, lump: Dictionary) -> PackedVector3Array:
	var count: int = lump["len"] / 12
	var verts := PackedVector3Array()
	if count <= 0:
		return verts
	reader.seek(lump["ofs"])
	verts.resize(count)
	for i in range(count):
		verts[i] = reader.read_vec3()
	return verts


static func _read_tex_infos(reader: GoldSrcBinaryReader, lump: Dictionary) -> Array[Dictionary]:
	var count: int = lump["len"] / 40
	var list: Array[Dictionary] = []
	if count <= 0:
		return list
	reader.seek(lump["ofs"])
	list.resize(count)
	for i in range(count):
		list[i] = {
			"s_axis": reader.read_vec3(),
			"s_offset": reader.read_f32(),
			"t_axis": reader.read_vec3(),
			"t_offset": reader.read_f32(),
			"miptex_index": reader.read_i32(),
			"flags": reader.read_i32(),
		}
	return list


static func _read_faces(reader: GoldSrcBinaryReader, lump: Dictionary) -> Array[Dictionary]:
	var count: int = lump["len"] / 20
	var list: Array[Dictionary] = []
	if count <= 0:
		return list
	reader.seek(lump["ofs"])
	list.resize(count)
	for i in range(count):
		list[i] = {
			"plane_num": reader.read_i16(),
			"side": reader.read_i16(),
			"first_edge": reader.read_i32(),
			"num_edges": reader.read_i16(),
			"tex_info_index": reader.read_i16(),
			"styles": reader.read_bytes(MAX_LIGHTMAPS),
			"light_ofs": reader.read_i32(),
		}
	return list


static func _read_edges(reader: GoldSrcBinaryReader, lump: Dictionary) -> PackedInt32Array:
	var count: int = lump["len"] / 4
	var arr := PackedInt32Array()
	if count <= 0:
		return arr
	reader.seek(lump["ofs"])
	arr.resize(count * 2)
	for i in range(count):
		arr[i * 2] = reader.read_u16()
		arr[i * 2 + 1] = reader.read_u16()
	return arr


static func _read_surf_edges(reader: GoldSrcBinaryReader, lump: Dictionary) -> PackedInt32Array:
	var count: int = lump["len"] / 4
	var arr := PackedInt32Array()
	if count <= 0:
		return arr
	reader.seek(lump["ofs"])
	arr.resize(count)
	for i in range(count):
		arr[i] = reader.read_i32()
	return arr


static func _read_models(reader: GoldSrcBinaryReader, lump: Dictionary) -> Array[Dictionary]:
	var count: int = lump["len"] / 64
	var list: Array[Dictionary] = []
	if count <= 0:
		return list
	reader.seek(lump["ofs"])
	list.resize(count)
	for i in range(count):
		var mins := reader.read_vec3()
		var maxs := reader.read_vec3()
		var origin := reader.read_vec3()
		var h0 := reader.read_i32()
		var h1 := reader.read_i32()
		var h2 := reader.read_i32()
		var h3 := reader.read_i32()
		var vis_leafs := reader.read_i32()
		var first_face := reader.read_i32()
		var num_faces := reader.read_i32()
		list[i] = {
			"mins": mins,
			"maxs": maxs,
			"origin": origin,
			"head_nodes": [h0, h1, h2, h3],
			"vis_leafs": vis_leafs,
			"first_face": first_face,
			"num_faces": num_faces,
		}
	return list


static func _read_lighting(reader: GoldSrcBinaryReader, lump: Dictionary) -> PackedByteArray:
	var ofs: int = lump["ofs"]
	var ln: int = lump["len"]
	if ln <= 0 or ofs <= 0 or ofs + ln > reader.length:
		return PackedByteArray()
	reader.seek(ofs)
	return reader.read_bytes(ln)


static func _extract_required_wad_names(entities: Array[Dictionary]) -> Array[String]:
	var result: Array[String] = []
	var seen: Dictionary = {}
	for ent in entities:
		if String(ent.get("classname", "")).to_lower() != "worldspawn":
			continue
		var wad_raw := BspEntityParser.ent_get_string(ent, "wad", "")
		if wad_raw.is_empty():
			continue
		for part in wad_raw.split(";", false):
			var file_name := part.strip_edges().replace("\\", "/").get_file()
			if not file_name.is_empty() and not seen.has(file_name.to_lower()):
				seen[file_name.to_lower()] = true
				result.append(file_name)
	return result


static func _read_textures(
		reader: GoldSrcBinaryReader,
		lump: Dictionary,
		bsp_file_path: String,
		required_wads: Array[String],
		wad_search_folders: Array[String],
		resolved_wad_files: Array[String],
		missing_textures: Array[String]) -> Array[Dictionary]:
	var ofs: int = lump["ofs"]
	var ln: int = lump["len"]
	if ln <= 4 or ofs <= 0:
		return []

	reader.seek(ofs)
	var num_miptex := reader.read_i32()
	if num_miptex <= 0:
		return []

	var offsets: Array[int] = []
	offsets.resize(num_miptex)
	for i in range(num_miptex):
		offsets[i] = reader.read_i32()

	var textures: Array[Dictionary] = []
	textures.resize(num_miptex)
	var needs_external := false

	for i in range(num_miptex):
		if offsets[i] < 0:
			textures[i] = {}
			continue
		var abs_ofs := ofs + offsets[i]
		var tex := Wad3Archive.read_miptex_at_offset(reader, abs_ofs)
		textures[i] = tex
		if not tex.is_empty() and not tex["is_embedded"] and not tex["is_sky"] and not tex["is_tool"]:
			needs_external = true

	if needs_external:
		var wads := _load_candidate_wads(bsp_file_path, required_wads, wad_search_folders)
		for w in wads:
			resolved_wad_files.append(w.file_path)

		for i in range(num_miptex):
			var tex: Dictionary = textures[i]
			if tex.is_empty() or tex["is_embedded"] or tex["is_sky"] or tex["is_tool"]:
				continue
			var resolved := false
			for w in wads:
				var wad_tex := w.read_mip_texture(tex["name"])
				if not wad_tex.is_empty():
					textures[i] = wad_tex
					resolved = true
					break
			if not resolved:
				missing_textures.append(tex["name"])

	return textures


static func _load_candidate_wads(
		bsp_file_path: String,
		required_wads: Array[String],
		wad_search_folders: Array[String]) -> Array[Wad3Archive]:
	var search_dirs: Array[String] = []
	var added_dirs: Dictionary = {}

	var add_dir := func(dir_path: String) -> void:
		if dir_path.is_empty() or not DirAccess.dir_exists_absolute(dir_path):
			return
		var key := dir_path.simplify_path().to_lower()
		if not added_dirs.has(key):
			added_dirs[key] = true
			search_dirs.append(dir_path)

	if not bsp_file_path.is_empty():
		var bsp_dir := bsp_file_path.get_base_dir()
		add_dir.call(bsp_dir)
		if not bsp_dir.is_empty():
			add_dir.call(bsp_dir.get_base_dir())

	for folder in wad_search_folders:
		add_dir.call(folder)

	var loaded_paths: Dictionary = {}
	var archives: Array[Wad3Archive] = []

	var try_load := func(wad_path: String) -> void:
		if wad_path.is_empty() or not FileAccess.file_exists(wad_path):
			return
		var key := wad_path.simplify_path().to_lower()
		if loaded_paths.has(key):
			return
		loaded_paths[key] = true
		var arch := Wad3Archive.open(wad_path)
		if arch != null:
			archives.append(arch)

	for wad_name in required_wads:
		var lower_wad := wad_name.to_lower()
		for dir_path in search_dirs:
			var exact := dir_path.path_join(wad_name)
			if FileAccess.file_exists(exact):
				try_load.call(exact)
				continue
			var da := DirAccess.open(dir_path)
			if da != null:
				for f in da.get_files():
					if f.to_lower() == lower_wad:
						try_load.call(dir_path.path_join(f))

	for dir_path in search_dirs:
		var da := DirAccess.open(dir_path)
		if da != null:
			var wads: Array[String] = []
			for f in da.get_files():
				if f.get_extension().to_lower() == "wad":
					wads.append(f)
			wads.sort_custom(func(a: String, b: String) -> bool: return a.to_lower() < b.to_lower())
			for f in wads:
				try_load.call(dir_path.path_join(f))

	return archives
