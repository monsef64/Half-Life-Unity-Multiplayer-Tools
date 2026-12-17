@tool
class_name BspLightmapAtlasBuilder
extends RefCounted

## Computes exact GoldSrc face extents (matching utils/qrad/lightmap.c) and packs
## LUMP_LIGHTING RGB888 samples into bilinear-safe padded ImageTexture atlases.

const PADDING := 1


static func build(data: Dictionary, options: Dictionary) -> Dictionary:
	var faces: Array = data.get("faces", [])
	var lighting_data: PackedByteArray = data.get("lighting_data", PackedByteArray())
	var face_count := faces.size()
	var face_entries: Array = []
	face_entries.resize(face_count)
	var atlases: Array[ImageTexture] = []

	if not options.get("import_lightmaps", true) or lighting_data.is_empty() or face_count == 0:
		return {"atlases": atlases, "face_entries": face_entries}

	var max_atlas_size := clampi(nearest_po2(int(options.get("lightmap_atlas_size", 2048))), 256, 4096)
	var tex_infos: Array = data.get("tex_infos", [])
	var textures: Array = data.get("textures", [])
	var pending: Array[Dictionary] = []

	for f in range(face_count):
		var face: Dictionary = faces[f]
		var styles: PackedByteArray = face["styles"]
		if face["num_edges"] < 3 or face["tex_info_index"] < 0 or face["tex_info_index"] >= tex_infos.size() or face["light_ofs"] < 0:
			continue
		if styles.is_empty() or styles[0] == 255:
			continue

		var tex_info: Dictionary = tex_infos[face["tex_info_index"]]
		if (int(tex_info["flags"]) & BspV30Parser.TEX_SPECIAL_FLAG) != 0:
			continue

		var mip_idx: int = tex_info["miptex_index"]
		if mip_idx >= 0 and mip_idx < textures.size():
			var bsp_tex: Dictionary = textures[mip_idx]
			if not bsp_tex.is_empty() and (bsp_tex["is_sky"] or bsp_tex["is_tool"] or bsp_tex["is_water"]):
				continue

		var ext := _try_compute_extents(data, face, tex_info)
		if not ext["ok"]:
			continue

		var lm_w: int = ext["w"]
		var lm_h: int = ext["h"]
		if lm_w + PADDING * 2 > max_atlas_size or lm_h + PADDING * 2 > max_atlas_size:
			continue

		var required_end: int = int(face["light_ofs"]) + lm_w * lm_h * 3
		if required_end > lighting_data.size():
			continue

		pending.append({
			"face_index": f,
			"light_ofs": int(face["light_ofs"]),
			"bmin_s": ext["bmin_s"],
			"bmin_t": ext["bmin_t"],
			"width": lm_w,
			"height": lm_h,
		})

	if pending.is_empty():
		return {"atlases": atlases, "face_entries": face_entries}

	pending.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		if a["height"] != b["height"]:
			return a["height"] > b["height"]
		return a["width"] > b["width"]
	)

	var pages: Array[Dictionary] = []
	var current := _create_page(max_atlas_size)
	pages.append(current)

	for item in pending:
		var slot_w: int = item["width"] + PADDING * 2
		var slot_h: int = item["height"] + PADDING * 2
		var placement := _try_place_in_page(current, slot_w, slot_h)
		if not placement["ok"]:
			current = _create_page(max_atlas_size)
			pages.append(current)
			placement = _try_place_in_page(current, slot_w, slot_h)

		current["assigned"].append(item)
		current["placements"].append(Vector2i(placement["x"] + PADDING, placement["y"] + PADDING))

	var map_name: String = data.get("map_name", "HalfLifeMap")
	for p in range(pages.size()):
		var page: Dictionary = pages[p]
		var used_h := maxi(4, int(page["cursor_y"]) + int(page["row_height"]))
		var final_h := mini(int(page["height"]), nearest_po2(used_h))
		var page_w: int = page["width"]

		var pixels := PackedByteArray()
		pixels.resize(page_w * final_h * 3)
		pixels.fill(255)

		var assigned: Array = page["assigned"]
		var placements: Array = page["placements"]
		for idx in range(assigned.size()):
			var item: Dictionary = assigned[idx]
			var pos: Vector2i = placements[idx]
			_copy_with_clamped_border(lighting_data, item, pixels, page_w, final_h, pos.x, pos.y)

			face_entries[item["face_index"]] = {
				"has_lightmap": true,
				"atlas_index": p,
				"atlas_x": pos.x,
				"atlas_y": pos.y,
				"atlas_width": page_w,
				"atlas_height": final_h,
				"bmin_s": item["bmin_s"],
				"bmin_t": item["bmin_t"],
				"lm_width": item["width"],
				"lm_height": item["height"],
			}

		var img := Image.create_from_data(page_w, final_h, false, Image.FORMAT_RGB8, pixels)
		var tex := ImageTexture.create_from_image(img)
		tex.resource_name = "%s_Lightmap_%d" % [map_name, p]
		atlases.append(tex)

	return {"atlases": atlases, "face_entries": face_entries}


static func _try_compute_extents(data: Dictionary, face: Dictionary, tex_info: Dictionary) -> Dictionary:
	var min_s := 1e20
	var max_s := -1e20
	var min_t := 1e20
	var max_t := -1e20

	var surf_edges: PackedInt32Array = data["surf_edges"]
	var edges: PackedInt32Array = data["edges"]
	var vertices: PackedVector3Array = data["vertices"]
	var s_axis: Vector3 = tex_info["s_axis"]
	var s_offset: float = tex_info["s_offset"]
	var t_axis: Vector3 = tex_info["t_axis"]
	var t_offset: float = tex_info["t_offset"]

	for i in range(face["num_edges"]):
		var se_idx: int = face["first_edge"] + i
		if se_idx < 0 or se_idx >= surf_edges.size():
			return {"ok": false}
		var se := surf_edges[se_idx]
		var edge_idx := se if se >= 0 else -se
		if edge_idx * 2 + 1 >= edges.size():
			return {"ok": false}
		var vert_idx := edges[edge_idx * 2] if se >= 0 else edges[edge_idx * 2 + 1]
		if vert_idx < 0 or vert_idx >= vertices.size():
			return {"ok": false}

		var v := vertices[vert_idx]
		var s := v.dot(s_axis) + s_offset
		var t := v.dot(t_axis) + t_offset
		min_s = minf(min_s, s)
		max_s = maxf(max_s, s)
		min_t = minf(min_t, t)
		max_t = maxf(max_t, t)

	var bmin_s := floori(min_s / 16.0)
	var bmax_s := ceili(max_s / 16.0)
	var bmin_t := floori(min_t / 16.0)
	var bmax_t := ceili(max_t / 16.0)

	var lm_w := bmax_s - bmin_s + 1
	var lm_h := bmax_t - bmin_t + 1
	if lm_w <= 0 or lm_h <= 0:
		return {"ok": false}

	return {
		"ok": true,
		"bmin_s": bmin_s,
		"bmin_t": bmin_t,
		"w": lm_w,
		"h": lm_h,
	}


static func _create_page(size: int) -> Dictionary:
	return {
		"width": size,
		"height": size,
		"cursor_x": 0,
		"cursor_y": 0,
		"row_height": 0,
		"assigned": [],
		"placements": [],
	}


static func _try_place_in_page(page: Dictionary, slot_w: int, slot_h: int) -> Dictionary:
	if page["cursor_x"] + slot_w > page["width"]:
		page["cursor_x"] = 0
		page["cursor_y"] += page["row_height"]
		page["row_height"] = 0

	if page["cursor_y"] + slot_h > page["height"]:
		return {"ok": false, "x": 0, "y": 0}

	var x: int = page["cursor_x"]
	var y: int = page["cursor_y"]
	page["cursor_x"] += slot_w
	if slot_h > page["row_height"]:
		page["row_height"] = slot_h
	return {"ok": true, "x": x, "y": y}


static func _copy_with_clamped_border(
		lighting_data: PackedByteArray,
		item: Dictionary,
		dst: PackedByteArray,
		dst_w: int,
		dst_h: int,
		dst_x: int,
		dst_y: int) -> void:
	var item_w: int = item["width"]
	var item_h: int = item["height"]
	var light_ofs: int = item["light_ofs"]

	for py in range(-PADDING, item_h + PADDING):
		var src_y := clampi(py, 0, item_h - 1)
		var target_y := dst_y + py
		if target_y < 0 or target_y >= dst_h:
			continue
		for px in range(-PADDING, item_w + PADDING):
			var src_x := clampi(px, 0, item_w - 1)
			var target_x := dst_x + px
			if target_x < 0 or target_x >= dst_w:
				continue
			var src_ofs := light_ofs + (src_y * item_w + src_x) * 3
			var dst_ofs := (target_y * dst_w + target_x) * 3
			dst[dst_ofs] = lighting_data[src_ofs]
			dst[dst_ofs + 1] = lighting_data[src_ofs + 1]
			dst[dst_ofs + 2] = lighting_data[src_ofs + 2]
