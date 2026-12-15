@tool
class_name BspLightBrushBuilder
extends RefCounted

## Detects GoldSrc light-emitting brush textures (via lights.rad, <map>.rad, ZHLT info_texlights,
## and ~ / +0~ self-lit texture naming) and creates colored Godot OmniLight3D nodes at those light brushes.


static func build(
		root: Node3D,
		data: Dictionary,
		options: Dictionary,
		scale: float,
		resolve_rad_files: Callable,
		target_name_lookup: Dictionary) -> int:
	var faces: Array = data.get("faces", [])
	var models: Array = data.get("models", [])
	if root == null or faces.is_empty() or models.is_empty():
		return 0

	var rad_lights := _load_tex_lights(data, resolve_rad_files)
	var tex_cache: Dictionary = {}
	var samples: Array[Dictionary] = []

	var model_offsets: Dictionary = {0: Vector3.ZERO}
	var entities: Array = data.get("entities", [])
	for ent in entities:
		var model_val := BspEntityParser.ent_get_string(ent, "model", "")
		if not model_val.begins_with("*"):
			continue
		var idx_str := model_val.substr(1)
		if not idx_str.is_valid_int():
			continue
		var model_idx := idx_str.to_int()
		if model_idx <= 0 or model_idx >= models.size():
			continue

		var cls := String(ent.get("classname", "")).to_lower()
		if cls.begins_with("trigger_") or cls == "func_ladder":
			continue

		var o_res := BspEntityParser.ent_try_get_vec3(ent, "origin")
		var gs_origin: Vector3 = o_res["value"] if o_res["ok"] else models[model_idx]["origin"]
		if cls == "func_train" and not target_name_lookup.is_empty():
			var tgt := BspEntityParser.ent_get_string(ent, "target", "")
			if not tgt.is_empty() and target_name_lookup.has(tgt.to_lower()):
				var tgt_ent: Dictionary = target_name_lookup[tgt.to_lower()]
				var tgt_o := BspEntityParser.ent_try_get_vec3(tgt_ent, "origin")
				if tgt_o["ok"]:
					var center: Vector3 = (models[model_idx]["mins"] + models[model_idx]["maxs"]) * 0.5
					gs_origin = tgt_o["value"] - center
		model_offsets[model_idx] = gs_origin

	var tex_infos: Array = data.get("tex_infos", [])
	var textures: Array = data.get("textures", [])

	for model_idx in model_offsets.keys():
		var gs_offset: Vector3 = model_offsets[model_idx]
		var model: Dictionary = models[model_idx]
		var end_face := mini(faces.size(), int(model["first_face"]) + int(model["num_faces"]))
		for f_idx in range(int(model["first_face"]), end_face):
			var face: Dictionary = faces[f_idx]
			if face["num_edges"] < 3 or face["tex_info_index"] < 0 or face["tex_info_index"] >= tex_infos.size():
				continue
			var ti: Dictionary = tex_infos[face["tex_info_index"]]
			var tex_idx: int = ti["miptex_index"]
			if tex_idx < 0 or tex_idx >= textures.size():
				continue
			var bsp_tex: Dictionary = textures[tex_idx]
			if bsp_tex.is_empty() or bsp_tex["is_sky"] or bsp_tex["is_tool"] or bsp_tex["is_water"]:
				continue

			if not tex_cache.has(tex_idx):
				tex_cache[tex_idx] = _evaluate_texture_light(bsp_tex, rad_lights)
			var light_def: Dictionary = tex_cache[tex_idx]
			if light_def.is_empty():
				continue

			var geom := _try_compute_face_geometry(data, face, gs_offset, scale)
			if not geom["ok"] or geom["area"] < 0.005:
				continue

			samples.append({
				"owner_model_idx": model_idx,
				"texture_name": String(bsp_tex.get("name", "tex_%d" % tex_idx)),
				"center": geom["center"],
				"normal": geom["normal"],
				"area": geom["area"],
				"color": light_def["color"],
				"raw_intensity": light_def["intensity"],
			})

	if samples.is_empty():
		return 0

	var clusters := _cluster_samples(samples)
	var folder := Node3D.new()
	folder.name = "LightBrushes"
	root.add_child(folder)

	var offset_dist := 4.0 * scale
	var intensity_mul := maxf(0.05, float(options.get("light_brush_intensity", 1.0)))

	for i in range(clusters.size()):
		var c: Dictionary = clusters[i]
		var center: Vector3 = c["weighted_center"] / maxf(0.0001, c["total_area"])
		var n_vec: Vector3 = c["weighted_normal"]
		var normal := n_vec.normalized() if n_vec.length_squared() > 0.0001 else Vector3.DOWN

		var light := OmniLight3D.new()
		light.name = "LightBrush_%s_%d" % [_sanitize_name(c["texture_name"]), i]
		light.position = center + normal * offset_dist
		light.light_color = c["color"]
		light.shadow_enabled = false

		var normalized_power := clampf(float(c["max_raw_intensity"]) / 255.0, 0.25, 5.0)
		var area_boost := sqrt(clampf(float(c["total_area"]), 0.15, 12.0))
		light.light_energy = clampf(normalized_power * area_boost * 0.85 * intensity_mul, 0.35, 4.0 * intensity_mul)
		light.omni_range = clampf(4.5 + normalized_power * 4.5 * pow(clampf(float(c["total_area"]), 0.25, 8.0), 0.25), 4.0, 22.0)
		folder.add_child(light)

	return clusters.size()


static func _load_tex_lights(data: Dictionary, resolve_rad_files: Callable) -> Dictionary:
	var dict: Dictionary = {}
	if resolve_rad_files.is_valid():
		var files: Array = resolve_rad_files.call()
		for f in files:
			if not String(f).is_empty() and FileAccess.file_exists(String(f)):
				_parse_rad_file(String(f), dict)

	var entities: Array = data.get("entities", [])
	for ent in entities:
		if String(ent.get("classname", "")).to_lower() != "info_texlights":
			continue
		var props: Dictionary = ent.get("properties", {})
		for k in props.keys():
			var kl := String(k).to_lower()
			if kl in ["classname", "origin", "targetname", "angles", "angle", "spawnflags"]:
				continue
			var parsed := _try_parse_rad_numbers(String(props[k]))
			if not parsed.is_empty():
				dict[String(k).strip_edges().to_lower()] = parsed
	return dict


static func _parse_rad_file(file_path: String, dict: Dictionary) -> void:
	var text := FileAccess.get_file_as_string(file_path)
	if text.is_empty():
		return
	for raw_line in text.split("\n"):
		var line := raw_line.strip_edges()
		if line.is_empty() or line.begins_with("//") or line.begins_with(";") or line.begins_with("#"):
			continue
		var comment_idx := line.find("//")
		if comment_idx >= 0:
			line = line.substr(0, comment_idx).strip_edges()
		line = line.replace("\t", " ")
		var parts := line.split(" ", false)
		if parts.size() < 2:
			continue
		var tex_name := parts[0].strip_edges().to_lower()
		var nums := " ".join(parts.slice(1))
		var parsed := _try_parse_rad_numbers(nums)
		if not parsed.is_empty():
			dict[tex_name] = parsed


static func _try_parse_rad_numbers(raw: String) -> Dictionary:
	var clean := raw.strip_edges().replace("\t", " ")
	if clean.is_empty():
		return {}
	var parts := clean.split(" ", false)
	if parts.size() == 1:
		if parts[0].is_valid_float():
			var v := parts[0].to_float()
			if v > 0.0:
				return {"color": Color.WHITE, "intensity": v}
		return {}

	if parts.size() >= 3 and parts[0].is_valid_float() and parts[1].is_valid_float() and parts[2].is_valid_float():
		var r := parts[0].to_float()
		var g := parts[1].to_float()
		var b := parts[2].to_float()
		if parts.size() >= 4 and parts[3].is_valid_float():
			var sc := parts[3].to_float() / 255.0
			r *= sc
			g *= sc
			b *= sc
		var max_c := maxf(r, maxf(g, b))
		if max_c <= 0.001:
			return {}
		return {
			"color": Color(clampf(r / max_c, 0.0, 1.0), clampf(g / max_c, 0.0, 1.0), clampf(b / max_c, 0.0, 1.0), 1.0),
			"intensity": max_c,
		}
	return {}


static func _evaluate_texture_light(tex: Dictionary, rad_lights: Dictionary) -> Dictionary:
	var name := String(tex.get("name", "")).strip_edges()
	if name.is_empty():
		return {}
	var lower := name.to_lower()
	if rad_lights.has(lower):
		return rad_lights[lower]
	if name.begins_with("+") and name.length() > 2:
		var stripped := lower.substr(2)
		if rad_lights.has(stripped):
			return rad_lights[stripped]
	if _is_goldsrc_self_lit_name(name):
		return {"color": _sample_bright_texture_color(tex), "intensity": 250.0}
	return {}


static func _is_goldsrc_self_lit_name(tex_name: String) -> bool:
	if tex_name.is_empty():
		return false
	if tex_name[0] == "~":
		return true
	if tex_name[0] == "+" and tex_name.length() >= 3 and tex_name[2] == "~":
		return true
	return false


static func _sample_bright_texture_color(tex: Dictionary) -> Color:
	var indices: PackedByteArray = tex.get("palette_indices", PackedByteArray())
	var pal_rgb: PackedByteArray = tex.get("palette_rgb", PackedByteArray())
	if indices.is_empty() or pal_rgb.is_empty():
		return Color.WHITE

	var is_masked: bool = tex.get("is_masked", false)
	var max_lum := 0.0
	for i in range(indices.size()):
		var idx := int(indices[i])
		if is_masked and idx == 255:
			continue
		var ofs := idx * 3
		if ofs + 2 >= pal_rgb.size():
			continue
		var r := float(pal_rgb[ofs]) / 255.0
		var g := float(pal_rgb[ofs + 1]) / 255.0
		var b := float(pal_rgb[ofs + 2]) / 255.0
		var lum := 0.299 * r + 0.587 * g + 0.114 * b
		max_lum = maxf(max_lum, lum)

	if max_lum <= 0.05:
		return Color.WHITE

	var threshold := max_lum * 0.55
	var sum_r := 0.0
	var sum_g := 0.0
	var sum_b := 0.0
	var count := 0

	for i in range(indices.size()):
		var idx := int(indices[i])
		if is_masked and idx == 255:
			continue
		var ofs := idx * 3
		if ofs + 2 >= pal_rgb.size():
			continue
		var r := float(pal_rgb[ofs]) / 255.0
		var g := float(pal_rgb[ofs + 1]) / 255.0
		var b := float(pal_rgb[ofs + 2]) / 255.0
		var lum := 0.299 * r + 0.587 * g + 0.114 * b
		if lum >= threshold:
			sum_r += r
			sum_g += g
			sum_b += b
			count += 1

	if count == 0:
		return Color.WHITE

	var avg_r := sum_r / count
	var avg_g := sum_g / count
	var avg_b := sum_b / count
	var max_c := maxf(avg_r, maxf(avg_g, avg_b))
	if max_c <= 0.001:
		return Color.WHITE

	return Color(clampf(avg_r / max_c, 0.0, 1.0), clampf(avg_g / max_c, 0.0, 1.0), clampf(avg_b / max_c, 0.0, 1.0), 1.0)


static func _try_compute_face_geometry(data: Dictionary, face: Dictionary, gs_offset: Vector3, scale: float) -> Dictionary:
	var surf_edges: PackedInt32Array = data["surf_edges"]
	var edges: PackedInt32Array = data["edges"]
	var vertices: PackedVector3Array = data["vertices"]
	var planes: Array = data["planes"]

	var verts: Array[Vector3] = []
	for e in range(face["num_edges"]):
		var se_idx: int = face["first_edge"] + e
		if se_idx < 0 or se_idx >= surf_edges.size():
			return {"ok": false}
		var se := surf_edges[se_idx]
		var edge_idx := se if se >= 0 else -se
		if edge_idx * 2 + 1 >= edges.size():
			return {"ok": false}
		var v_idx := edges[edge_idx * 2] if se >= 0 else edges[edge_idx * 2 + 1]
		if v_idx < 0 or v_idx >= vertices.size():
			return {"ok": false}
		verts.append(GoldSrcCoordinates.vec_to_godot(vertices[v_idx] + gs_offset, scale))

	if verts.size() < 3:
		return {"ok": false}

	var normal := Vector3.DOWN
	var plane_num: int = face["plane_num"]
	if plane_num >= 0 and plane_num < planes.size():
		var gs_n: Vector3 = planes[plane_num]["normal"]
		if face["side"] != 0:
			gs_n = -gs_n
		normal = GoldSrcCoordinates.vec_dir_to_godot(gs_n)
		if normal.length_squared() > 0.0001:
			normal = normal.normalized()

	var v0 := verts[0]
	var weighted_center := Vector3.ZERO
	var total_area := 0.0
	for i in range(1, verts.size() - 1):
		var a := verts[i]
		var b := verts[i + 1]
		var tri_area := (a - v0).cross(b - v0).length() * 0.5
		if tri_area <= 0.000001:
			continue
		weighted_center += ((v0 + a + b) / 3.0) * tri_area
		total_area += tri_area

	if total_area <= 0.0001:
		return {"ok": false}

	return {
		"ok": true,
		"center": weighted_center / total_area,
		"normal": normal,
		"area": total_area,
	}


static func _cluster_samples(samples: Array[Dictionary]) -> Array[Dictionary]:
	var clusters: Array[Dictionary] = []
	const MERGE_DIST_SQ := 1.25 * 1.25

	for s in samples:
		var match_cluster: Dictionary = {}
		for cand in clusters:
			if cand["owner_model_idx"] != s["owner_model_idx"]:
				continue
			if String(cand["texture_name"]).to_lower() != String(s["texture_name"]).to_lower():
				continue
			var cand_n := (cand["weighted_normal"] as Vector3).normalized()
			if cand_n.dot(s["normal"]) < 0.85:
				continue
			var cand_c := (cand["weighted_center"] as Vector3) / float(cand["total_area"])
			if cand_c.distance_squared_to(s["center"]) <= MERGE_DIST_SQ:
				match_cluster = cand
				break

		if match_cluster.is_empty():
			clusters.append({
				"owner_model_idx": s["owner_model_idx"],
				"texture_name": s["texture_name"],
				"weighted_center": s["center"] * float(s["area"]),
				"weighted_normal": s["normal"] * float(s["area"]),
				"total_area": float(s["area"]),
				"color": s["color"],
				"max_raw_intensity": float(s["raw_intensity"]),
			})
		else:
			match_cluster["weighted_center"] += s["center"] * float(s["area"])
			match_cluster["weighted_normal"] += s["normal"] * float(s["area"])
			match_cluster["total_area"] += float(s["area"])
			match_cluster["max_raw_intensity"] = maxf(float(match_cluster["max_raw_intensity"]), float(s["raw_intensity"]))

	return clusters


static func _sanitize_name(raw: String) -> String:
	var c := raw.replace("/", "_").replace("\\", "_").replace(":", "_").strip_edges()
	return c if not c.is_empty() else "tex"
