@tool
class_name MdlV10Parser
extends RefCounted

## Parses GoldSrc (Half-Life 1) MDL v10 binary files including bones, meshes,
## palette textures (embedded or *T.mdl), skin families, hitboxes, attachments,
## and skeletal animations (embedded or *01.mdl sequence groups).

const MAGIC_IDST := 0x54534449 # "IDST"
const MAGIC_IDSQ := 0x51534449 # "IDSQ"
const VERSION_GOLDSRC := 10
const MDL_ANIM_STRUCT_SIZE := 12

const TEX_FLATSHADE := 1
const TEX_CHROME := 2
const TEX_FULLBRIGHT := 4
const TEX_NOMIPS := 8
const TEX_ALPHA := 16
const TEX_ADDITIVE := 32
const TEX_MASKED := 64

const SEQ_LOOPING := 1

const MOTION_X := 0x0001
const MOTION_Y := 0x0002
const MOTION_Z := 0x0004


static func parse_file(file_path: String) -> Dictionary:
	var reader := GoldSrcBinaryReader.from_file(file_path)
	if reader == null:
		push_error("[MdlV10Parser] Cannot open MDL file: %s" % file_path)
		return {}
	return parse_reader(reader, file_path)


static func parse_reader(reader: GoldSrcBinaryReader, file_path: String = "") -> Dictionary:
	var header := _read_header(reader)
	if header["id"] == MAGIC_IDSQ:
		return {
			"header": header,
			"is_sequence_group_file": true,
			"model_name": header["name"],
			"bones": [],
			"bone_controllers": [],
			"hitboxes": [],
			"attachments": [],
			"textures": [],
			"body_parts": [],
			"sequences": [],
			"skin_ref_table": PackedInt32Array(),
			"num_skin_ref": 0,
			"num_skin_families": 0,
			"external_files": [],
		}

	if header["id"] != MAGIC_IDST:
		push_error("[MdlV10Parser] Invalid MDL header magic 0x%08X (expected IDST)." % header["id"])
		return {}

	if header["version"] != VERSION_GOLDSRC:
		push_error("[MdlV10Parser] Unsupported MDL version %d (expected 10)." % header["version"])
		return {}

	var external_files: Array[String] = []
	var bones := _read_bones(reader, header["bone_index"], header["num_bones"])
	var bone_controllers := _read_bone_controllers(reader, header["bone_controller_index"], header["num_bone_controllers"])
	var hitboxes := _read_hitboxes(reader, header["hitbox_index"], header["num_hitboxes"])
	var seq_descs := _read_sequence_descs(reader, header["seq_index"], header["num_seq"])
	var seq_groups := _read_sequence_groups(reader, header["seq_group_index"], header["num_seq_groups"])
	var tex_infos := _read_texture_infos(reader, header["texture_index"], header["num_textures"])
	var bp_infos := _read_body_part_infos(reader, header["body_part_index"], header["num_body_parts"])
	var attachments := _read_attachments(reader, header["attachment_index"], header["num_attachments"])

	var textures := _parse_textures(reader, header, tex_infos, file_path, external_files)
	var body_parts := _parse_body_parts(reader, bp_infos)
	var sequences := _parse_sequences(reader, seq_descs, seq_groups, bones.size(), file_path, external_files)
	var skin_ref_table := _read_skin_ref_table(reader, header)

	var model_name: String = header["name"]
	if model_name.is_empty() and not file_path.is_empty():
		model_name = file_path.get_file().get_basename()

	return {
		"header": header,
		"is_sequence_group_file": false,
		"model_name": model_name,
		"bones": bones,
		"bone_controllers": bone_controllers,
		"hitboxes": hitboxes,
		"attachments": attachments,
		"textures": textures,
		"body_parts": body_parts,
		"sequences": sequences,
		"skin_ref_table": skin_ref_table,
		"num_skin_ref": header["num_skin_ref"],
		"num_skin_families": header["num_skin_families"],
		"external_files": external_files,
	}


static func _read_header(reader: GoldSrcBinaryReader) -> Dictionary:
	reader.seek(0)
	return {
		"id": reader.read_u32(),
		"version": reader.read_i32(),
		"name": reader.read_fixed_string(64),
		"length": reader.read_i32(),
		"eye_position": reader.read_vec3(),
		"min": reader.read_vec3(),
		"max": reader.read_vec3(),
		"bb_min": reader.read_vec3(),
		"bb_max": reader.read_vec3(),
		"flags": reader.read_i32(),
		"num_bones": reader.read_i32(),
		"bone_index": reader.read_i32(),
		"num_bone_controllers": reader.read_i32(),
		"bone_controller_index": reader.read_i32(),
		"num_hitboxes": reader.read_i32(),
		"hitbox_index": reader.read_i32(),
		"num_seq": reader.read_i32(),
		"seq_index": reader.read_i32(),
		"num_seq_groups": reader.read_i32(),
		"seq_group_index": reader.read_i32(),
		"num_textures": reader.read_i32(),
		"texture_index": reader.read_i32(),
		"texture_data_index": reader.read_i32(),
		"num_skin_ref": reader.read_i32(),
		"num_skin_families": reader.read_i32(),
		"skin_index": reader.read_i32(),
		"num_body_parts": reader.read_i32(),
		"body_part_index": reader.read_i32(),
		"num_attachments": reader.read_i32(),
		"attachment_index": reader.read_i32(),
		"sound_table": reader.read_i32(),
		"sound_index": reader.read_i32(),
		"sound_groups": reader.read_i32(),
		"sound_group_index": reader.read_i32(),
		"num_transitions": reader.read_i32(),
		"transition_index": reader.read_i32(),
	}


static func _read_bones(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var bones: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return bones
	reader.seek(offset)
	for _i in range(count):
		bones.append({
			"name": reader.read_fixed_string(32),
			"parent": reader.read_i32(),
			"flags": reader.read_i32(),
			"bone_controller": reader.read_i32_array(6),
			"value": reader.read_f32_array(6),
			"scale": reader.read_f32_array(6),
		})
	return bones


static func _read_bone_controllers(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"bone": reader.read_i32(),
			"type": reader.read_i32(),
			"start": reader.read_f32(),
			"end": reader.read_f32(),
			"rest": reader.read_i32(),
			"index": reader.read_i32(),
		})
	return list


static func _read_hitboxes(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"bone": reader.read_i32(),
			"group": reader.read_i32(),
			"bb_min": reader.read_vec3(),
			"bb_max": reader.read_vec3(),
		})
	return list


static func _read_sequence_descs(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"label": reader.read_fixed_string(32),
			"fps": reader.read_f32(),
			"flags": reader.read_i32(),
			"activity": reader.read_i32(),
			"act_weight": reader.read_i32(),
			"num_events": reader.read_i32(),
			"event_index": reader.read_i32(),
			"num_frames": reader.read_i32(),
			"num_pivots": reader.read_i32(),
			"pivot_index": reader.read_i32(),
			"motion_type": reader.read_i32(),
			"motion_bone": reader.read_i32(),
			"linear_movement": reader.read_vec3(),
			"automove_pos_index": reader.read_i32(),
			"automove_angle_index": reader.read_i32(),
			"bb_min": reader.read_vec3(),
			"bb_max": reader.read_vec3(),
			"num_blends": reader.read_i32(),
			"anim_index": reader.read_i32(),
			"blend_type": reader.read_i32_array(2),
			"blend_start": reader.read_f32_array(2),
			"blend_end": reader.read_f32_array(2),
			"blend_parent": reader.read_i32(),
			"seq_group": reader.read_i32(),
			"entry_node": reader.read_i32(),
			"exit_node": reader.read_i32(),
			"node_flags": reader.read_i32(),
			"next_seq": reader.read_i32(),
		})
	return list


static func _read_sequence_groups(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"label": reader.read_fixed_string(32),
			"name": reader.read_fixed_string(64),
			"unused1": reader.read_i32(),
			"unused2": reader.read_i32(),
		})
	return list


static func _read_texture_infos(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"name": reader.read_fixed_string(64),
			"flags": reader.read_i32(),
			"width": reader.read_i32(),
			"height": reader.read_i32(),
			"index": reader.read_i32(),
		})
	return list


static func _read_body_part_infos(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"name": reader.read_fixed_string(64),
			"num_models": reader.read_i32(),
			"base": reader.read_i32(),
			"model_index": reader.read_i32(),
		})
	return list


static func _read_attachments(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"name": reader.read_fixed_string(32),
			"type": reader.read_i32(),
			"bone": reader.read_i32(),
			"org": reader.read_vec3(),
			"vector0": reader.read_vec3(),
			"vector1": reader.read_vec3(),
			"vector2": reader.read_vec3(),
		})
	return list


static func _parse_textures(
		reader: GoldSrcBinaryReader,
		header: Dictionary,
		tex_infos: Array[Dictionary],
		file_path: String,
		external_files: Array[String]) -> Array[Dictionary]:
	var tex_reader := reader
	if tex_infos.is_empty() and header["num_textures"] == 0 and not file_path.is_empty():
		var ext_path := _find_companion_texture_file(file_path)
		if not ext_path.is_empty():
			var ext_reader := GoldSrcBinaryReader.from_file(ext_path)
			if ext_reader != null:
				external_files.append(ext_path)
				var ext_header := _read_header(ext_reader)
				if ext_header["id"] == MAGIC_IDST and ext_header["version"] == VERSION_GOLDSRC:
					tex_reader = ext_reader
					tex_infos = _read_texture_infos(tex_reader, ext_header["texture_index"], ext_header["num_textures"])

	var parsed: Array[Dictionary] = []
	for tex in tex_infos:
		parsed.append(_parse_single_texture(tex_reader, tex))
	return parsed


static func _parse_single_texture(reader: GoldSrcBinaryReader, tex: Dictionary) -> Dictionary:
	var w: int = tex["width"]
	var h: int = tex["height"]
	var pixel_count := maxi(0, w * h)
	if pixel_count == 0 or tex["index"] <= 0:
		return {
			"name": tex["name"],
			"width": w,
			"height": h,
			"flags": tex["flags"],
			"rgb_pixels": PackedByteArray(),
			"palette_indices": PackedByteArray(),
		}

	reader.seek(tex["index"])
	var indices := reader.read_bytes(pixel_count)
	var palette := reader.read_bytes(256 * 3)
	var rgb := PackedByteArray()
	rgb.resize(pixel_count * 3)

	var pal_len := palette.size()
	for i in range(mini(pixel_count, indices.size())):
		var pal_ofs := int(indices[i]) * 3
		if pal_ofs + 2 < pal_len:
			rgb[i * 3] = palette[pal_ofs]
			rgb[i * 3 + 1] = palette[pal_ofs + 1]
			rgb[i * 3 + 2] = palette[pal_ofs + 2]

	return {
		"name": tex["name"],
		"width": w,
		"height": h,
		"flags": tex["flags"],
		"rgb_pixels": rgb,
		"palette_indices": indices,
	}


static func _parse_body_parts(reader: GoldSrcBinaryReader, bp_infos: Array[Dictionary]) -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	for bp_info in bp_infos:
		var model_infos := _read_model_infos(reader, bp_info["model_index"], bp_info["num_models"])
		var parsed_models: Array[Dictionary] = []
		for m_info in model_infos:
			parsed_models.append(_parse_model(reader, m_info))
		result.append({
			"name": bp_info["name"],
			"base": bp_info["base"],
			"models": parsed_models,
		})
	return result


static func _read_model_infos(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"name": reader.read_fixed_string(64),
			"type": reader.read_i32(),
			"bounding_radius": reader.read_f32(),
			"num_mesh": reader.read_i32(),
			"mesh_index": reader.read_i32(),
			"num_verts": reader.read_i32(),
			"vert_info_index": reader.read_i32(),
			"vert_index": reader.read_i32(),
			"num_norms": reader.read_i32(),
			"norm_info_index": reader.read_i32(),
			"norm_index": reader.read_i32(),
			"num_groups": reader.read_i32(),
			"group_index": reader.read_i32(),
		})
	return list


static func _parse_model(reader: GoldSrcBinaryReader, model: Dictionary) -> Dictionary:
	var vertices: Array[Vector3] = []
	if model["num_verts"] > 0 and model["vert_index"] > 0:
		reader.seek(model["vert_index"])
		vertices.resize(model["num_verts"])
		for i in range(model["num_verts"]):
			vertices[i] = reader.read_vec3()

	var normals: Array[Vector3] = []
	if model["num_norms"] > 0 and model["norm_index"] > 0:
		reader.seek(model["norm_index"])
		normals.resize(model["num_norms"])
		for i in range(model["num_norms"]):
			normals[i] = reader.read_vec3()

	var vert_bone_indices := PackedByteArray()
	if model["num_verts"] > 0 and model["vert_info_index"] > 0:
		reader.seek(model["vert_info_index"])
		vert_bone_indices = reader.read_bytes(model["num_verts"])

	var norm_bone_indices := PackedByteArray()
	if model["num_norms"] > 0 and model["norm_info_index"] > 0:
		reader.seek(model["norm_info_index"])
		norm_bone_indices = reader.read_bytes(model["num_norms"])

	var mesh_infos := _read_mesh_infos(reader, model["mesh_index"], model["num_mesh"])
	var parsed_meshes: Array[Dictionary] = []
	for m_info in mesh_infos:
		reader.seek(m_info["tri_index"])
		parsed_meshes.append({
			"info": m_info,
			"triangles": _decode_triangle_commands(reader),
		})

	return {
		"name": model["name"],
		"info": model,
		"vertices": vertices,
		"normals": normals,
		"vert_bone_indices": vert_bone_indices,
		"norm_bone_indices": norm_bone_indices,
		"meshes": parsed_meshes,
	}


static func _read_mesh_infos(reader: GoldSrcBinaryReader, offset: int, count: int) -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	if count <= 0 or offset <= 0:
		return list
	reader.seek(offset)
	for _i in range(count):
		list.append({
			"num_tris": reader.read_i32(),
			"tri_index": reader.read_i32(),
			"skin_ref": reader.read_i32(),
			"num_norms": reader.read_i32(),
			"norm_index": reader.read_i32(),
		})
	return list


static func _decode_triangle_commands(reader: GoldSrcBinaryReader) -> Array[Dictionary]:
	var triangles: Array[Dictionary] = []
	while reader.tell() + 2 <= reader.length:
		var cmd := reader.read_i16()
		if cmd == 0:
			break
		var is_strip := cmd > 0
		var count := absi(cmd)
		var verts: Array[Dictionary] = []
		verts.resize(count)
		for i in range(count):
			verts[i] = {
				"v": reader.read_i16(),
				"n": reader.read_i16(),
				"s": reader.read_i16(),
				"t": reader.read_i16(),
			}

		if is_strip:
			for i in range(2, count):
				if (i & 1) == 0:
					triangles.append({"v0": verts[i - 2], "v1": verts[i - 1], "v2": verts[i]})
				else:
					triangles.append({"v0": verts[i], "v1": verts[i - 1], "v2": verts[i - 2]})
		else:
			for i in range(2, count):
				triangles.append({"v0": verts[0], "v1": verts[i - 1], "v2": verts[i]})

	return triangles


static func _parse_sequences(
		reader: GoldSrcBinaryReader,
		seq_descs: Array[Dictionary],
		seq_groups: Array[Dictionary],
		num_bones: int,
		file_path: String,
		external_files: Array[String]) -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	if seq_descs.is_empty():
		return result

	var external_readers: Dictionary = {}
	for s in range(seq_descs.size()):
		var seq: Dictionary = seq_descs[s]
		var seq_name: String = seq["label"] if not String(seq["label"]).is_empty() else ("sequence_%d" % s)
		var is_looping := (int(seq["flags"]) & SEQ_LOOPING) != 0
		var events := _read_sequence_events(reader, seq)

		if seq["num_frames"] <= 0 or num_bones <= 0:
			result.append({
				"name": seq_name,
				"descriptor": seq,
				"fps": seq["fps"],
				"num_frames": 0,
				"is_looping": is_looping,
				"bone_frames": [],
				"events": events,
			})
			continue

		var anim_reader := reader
		var seq_group: int = seq["seq_group"]
		if seq_group > 0:
			if external_readers.has(seq_group):
				anim_reader = external_readers[seq_group]
			else:
				var sg_name: String = seq_groups[seq_group]["name"] if seq_group < seq_groups.size() else ""
				var ext_path := _find_companion_sequence_file(file_path, seq_group, sg_name) if not file_path.is_empty() else ""
				anim_reader = GoldSrcBinaryReader.from_file(ext_path) if not ext_path.is_empty() else null
				external_readers[seq_group] = anim_reader
				if anim_reader != null:
					external_files.append(ext_path)

		if anim_reader == null:
			result.append({
				"name": seq_name,
				"descriptor": seq,
				"fps": seq["fps"],
				"num_frames": 0,
				"is_looping": is_looping,
				"bone_frames": [],
				"events": events,
			})
			continue

		var bone_frames := _decompress_animation(anim_reader, seq, num_bones)
		result.append({
			"name": seq_name,
			"descriptor": seq,
			"fps": seq["fps"],
			"num_frames": seq["num_frames"],
			"is_looping": is_looping,
			"bone_frames": bone_frames,
			"events": events,
		})

	return result


static func _decompress_animation(reader: GoldSrcBinaryReader, seq: Dictionary, num_bones: int) -> Array:
	var num_frames: int = seq["num_frames"]
	var frames: Array = []
	frames.resize(num_frames)
	for f in range(num_frames):
		var bone_arr: Array = []
		bone_arr.resize(num_bones)
		frames[f] = bone_arr

	var anim_base: int = seq["anim_index"]
	for bone in range(num_bones):
		var anim_struct_ofs := anim_base + bone * MDL_ANIM_STRUCT_SIZE
		reader.seek(anim_struct_ofs)
		var offsets: Array[int] = []
		offsets.resize(6)
		for ch in range(6):
			offsets[ch] = reader.read_u16()

		var pos_vals := PackedFloat32Array()
		pos_vals.resize(num_frames * 3)
		var rot_vals := PackedFloat32Array()
		rot_vals.resize(num_frames * 3)

		for ch in range(6):
			var ch_ofs := offsets[ch]
			if ch_ofs == 0:
				continue
			reader.seek(anim_struct_ofs + ch_ofs)
			var frame := 0
			while frame < num_frames and reader.tell() + 2 <= reader.length:
				var valid := reader.read_u8()
				var total := reader.read_u8()
				if total == 0:
					break
				var valid_count := mini(valid, total)
				var last_val := 0
				for j in range(total):
					if frame >= num_frames:
						break
					if j < valid_count:
						last_val = reader.read_i16()
					if ch < 3:
						pos_vals[frame * 3 + ch] = float(last_val)
					else:
						rot_vals[frame * 3 + (ch - 3)] = float(last_val)
					frame += 1

		for f in range(num_frames):
			frames[f][bone] = {
				"pos": Vector3(pos_vals[f * 3], pos_vals[f * 3 + 1], pos_vals[f * 3 + 2]),
				"rot": Vector3(rot_vals[f * 3], rot_vals[f * 3 + 1], rot_vals[f * 3 + 2]),
			}

	return frames


static func _read_sequence_events(reader: GoldSrcBinaryReader, seq: Dictionary) -> Array[Dictionary]:
	var events: Array[Dictionary] = []
	if seq["num_events"] <= 0 or seq["event_index"] <= 0:
		return events
	reader.seek(seq["event_index"])
	for _i in range(seq["num_events"]):
		events.append({
			"frame": reader.read_i32(),
			"event_id": reader.read_i32(),
			"type": reader.read_i32(),
			"options": reader.read_fixed_string(64),
		})
	return events


static func _read_skin_ref_table(reader: GoldSrcBinaryReader, header: Dictionary) -> PackedInt32Array:
	var count: int = header["num_skin_ref"] * header["num_skin_families"]
	var arr := PackedInt32Array()
	if count <= 0 or header["skin_index"] <= 0:
		return arr
	reader.seek(header["skin_index"])
	arr.resize(count)
	for i in range(count):
		arr[i] = reader.read_i16()
	return arr


static func _find_companion_texture_file(main_file_path: String) -> String:
	var dir := main_file_path.get_base_dir()
	var base := main_file_path.get_file().get_basename()
	var ext := main_file_path.get_extension()
	var dot_ext := ("." + ext) if not ext.is_empty() else ""
	return _find_file_case_insensitive(dir, [base + "T" + dot_ext, base + "t" + dot_ext])


static func _find_companion_sequence_file(main_file_path: String, group_index: int, seq_group_name: String) -> String:
	var dir := main_file_path.get_base_dir()
	var base := main_file_path.get_file().get_basename()
	var ext := main_file_path.get_extension()
	var dot_ext := ("." + ext) if not ext.is_empty() else ""
	var candidates: Array[String] = ["%s%02d%s" % [base, group_index, dot_ext]]
	if not seq_group_name.is_empty():
		var file_only := seq_group_name.replace("\\", "/").get_file()
		if not file_only.is_empty():
			candidates.append(file_only)
	return _find_file_case_insensitive(dir, candidates)


static func _find_file_case_insensitive(directory: String, candidate_names: Array[String]) -> String:
	if directory.is_empty():
		directory = "."
	for cand in candidate_names:
		var exact := directory.path_join(cand)
		if FileAccess.file_exists(exact):
			return exact
	var da := DirAccess.open(directory)
	if da == null:
		return ""
	var files := da.get_files()
	for cand in candidate_names:
		var lower_cand := cand.to_lower()
		for f in files:
			if f.to_lower() == lower_cand:
				return directory.path_join(f)
	return ""
