@tool
class_name MdlMaterialFactory
extends RefCounted

## Builds Godot ImageTexture and StandardMaterial3D resources for parsed GoldSrc MDL textures,
## including chroma-key blue-fringe cleanup and opaque RGB edge dilation on masked textures.


static func build_textures(parsed_textures: Array, options: Dictionary) -> Array[ImageTexture]:
	var textures: Array[ImageTexture] = []
	if parsed_textures.is_empty():
		return textures

	var used_names: Dictionary = {}
	var filter_mode: int = options.get("texture_filter_mode", 0) # 0=Auto, 1=Point, 2=Bilinear

	for i in range(parsed_textures.size()):
		var src: Dictionary = parsed_textures[i]
		var w: int = src.get("width", 0)
		var h: int = src.get("height", 0)
		var rgb: PackedByteArray = src.get("rgb_pixels", PackedByteArray())
		var pal_indices: PackedByteArray = src.get("palette_indices", PackedByteArray())
		var flags: int = src.get("flags", 0)
		var tex_name: String = _make_unique_name(_clean_tex_name(String(src.get("name", "")), i), used_names)

		if w <= 0 or h <= 0 or rgb.is_empty():
			var fallback_img := Image.create(2, 2, false, Image.FORMAT_RGB8)
			fallback_img.fill(Color.WHITE)
			var fallback_tex := ImageTexture.create_from_image(fallback_img)
			fallback_tex.resource_name = tex_name
			textures.append(fallback_tex)
			continue

		var has_alpha := (flags & (MdlV10Parser.TEX_ALPHA | MdlV10Parser.TEX_MASKED)) != 0
		var generate_mips := (flags & MdlV10Parser.TEX_NOMIPS) == 0

		var pixel_count := w * h
		var bytes := PackedByteArray()
		if has_alpha:
			bytes.resize(pixel_count * 4)
			for p in range(pixel_count):
				var si := p * 3
				var di := p * 4
				if si + 2 < rgb.size():
					bytes[di] = rgb[si]
					bytes[di + 1] = rgb[si + 1]
					bytes[di + 2] = rgb[si + 2]
				else:
					bytes[di] = 255
					bytes[di + 1] = 255
					bytes[di + 2] = 255
				var is_trans := (p < pal_indices.size() and pal_indices[p] == 255)
				bytes[di + 3] = 0 if is_trans else 255

			cleanup_chroma_key_blue_fringes_rgba(bytes, w, h)
			dilate_opaque_rgb_into_transparent_pixels_rgba(bytes, w, h)
		else:
			bytes.resize(pixel_count * 3)
			var copy_len := mini(rgb.size(), pixel_count * 3)
			for p in range(copy_len):
				bytes[p] = rgb[p]

		var img := Image.create_from_data(w, h, false, Image.FORMAT_RGBA8 if has_alpha else Image.FORMAT_RGB8, bytes)
		if generate_mips:
			img.generate_mipmaps()
		var tex := ImageTexture.create_from_image(img)
		tex.resource_name = tex_name
		textures.append(tex)

	return textures


static func build_materials(textures: Array[ImageTexture], parsed_textures: Array, options: Dictionary) -> Array[StandardMaterial3D]:
	var materials: Array[StandardMaterial3D] = []
	if parsed_textures.is_empty():
		return materials

	var use_cutout: bool = options.get("use_cutout_for_masked_textures", true)
	var filter_mode: int = options.get("texture_filter_mode", 0) # 0=Auto, 1=Point, 2=Bilinear
	var used_names: Dictionary = {}

	for i in range(parsed_textures.size()):
		var ptex: Dictionary = parsed_textures[i]
		var flags: int = ptex.get("flags", 0)
		var is_cutout := use_cutout and ((flags & (MdlV10Parser.TEX_ALPHA | MdlV10Parser.TEX_MASKED)) != 0)
		var is_fullbright := (flags & MdlV10Parser.TEX_FULLBRIGHT) != 0
		var is_additive := (flags & MdlV10Parser.TEX_ADDITIVE) != 0
		var generate_mips := (flags & MdlV10Parser.TEX_NOMIPS) == 0

		var mat := StandardMaterial3D.new()
		var base_name: String = textures[i].resource_name if i < textures.size() and textures[i] != null else _clean_tex_name(String(ptex.get("name", "")), i)
		mat.resource_name = _make_unique_name(base_name, used_names)
		if i < textures.size() and textures[i] != null:
			mat.albedo_texture = textures[i]

		if is_cutout:
			mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
			mat.alpha_scissor_threshold = 0.5
		elif is_additive:
			mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA

		if is_fullbright:
			mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED

		var use_nearest := (filter_mode == 1) or (filter_mode == 0 and not generate_mips)
		mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS if use_nearest else BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS

		materials.append(mat)

	return materials


static func is_near_chroma_blue(r: int, g: int, b: int) -> bool:
	return b >= 200 and r <= 48 and g <= 48 and b > r * 3 and b > g * 3


static func cleanup_chroma_key_blue_fringes_rgba(bytes: PackedByteArray, width: int, height: int) -> void:
	var total := width * height
	var has_chroma_blue := false
	var queue: Array[int] = []
	var visited := PackedByteArray()
	visited.resize(total)

	for i in range(total):
		var a := bytes[i * 4 + 3]
		if a == 0:
			visited[i] = 1
			queue.append(i)
			if not has_chroma_blue and is_near_chroma_blue(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2]):
				has_chroma_blue = true

	if not has_chroma_blue:
		return

	var head := 0
	while head < queue.size():
		var idx := queue[head]
		head += 1
		var x := idx % width
		var y := idx / width

		for dy in range(-1, 2):
			var ny := y + dy
			if ny < 0 or ny >= height:
				continue
			for dx in range(-1, 2):
				if dx == 0 and dy == 0:
					continue
				var nx := x + dx
				if nx < 0 or nx >= width:
					continue
				var n_idx := ny * width + nx
				if visited[n_idx] != 0:
					continue
				visited[n_idx] = 1
				var o := n_idx * 4
				if bytes[o + 3] > 0 and is_near_chroma_blue(bytes[o], bytes[o + 1], bytes[o + 2]):
					bytes[o + 3] = 0
					queue.append(n_idx)


static func dilate_opaque_rgb_into_transparent_pixels_rgba(bytes: PackedByteArray, width: int, height: int) -> void:
	var total := width * height
	var valid := PackedByteArray()
	valid.resize(total)
	var opaque_count := 0

	for i in range(total):
		var o := i * 4
		if bytes[o + 3] > 0:
			valid[i] = 1
			opaque_count += 1
		else:
			bytes[o] = 0
			bytes[o + 1] = 0
			bytes[o + 2] = 0

	if opaque_count == 0 or opaque_count == total:
		return

	var next_valid := valid.duplicate()
	var next_bytes := bytes.duplicate()
	var max_passes := mini(16, maxi(width, height))

	for _pass in range(max_passes):
		var any_filled := false
		for y in range(height):
			for x in range(width):
				var idx := y * width + x
				if valid[idx] != 0:
					continue
				var sum_r := 0
				var sum_g := 0
				var sum_b := 0
				var count := 0
				for dy in range(-1, 2):
					var ny := posmod(y + dy, height)
					for dx in range(-1, 2):
						if dx == 0 and dy == 0:
							continue
						var nx := posmod(x + dx, width)
						var n_idx := ny * width + nx
						if valid[n_idx] != 0:
							var no := n_idx * 4
							sum_r += bytes[no]
							sum_g += bytes[no + 1]
							sum_b += bytes[no + 2]
							count += 1
				if count > 0:
					var o := idx * 4
					next_bytes[o] = sum_r / count
					next_bytes[o + 1] = sum_g / count
					next_bytes[o + 2] = sum_b / count
					next_bytes[o + 3] = 0
					next_valid[idx] = 1
					any_filled = true
		if not any_filled:
			break
		bytes = next_bytes.duplicate()
		valid = next_valid.duplicate()


static func _clean_tex_name(raw_name: String, fallback_idx: int) -> String:
	if raw_name.is_empty():
		return "texture_%d" % fallback_idx
	var cleaned := raw_name.replace("\\", "/").get_file().get_basename()
	return cleaned if not cleaned.is_empty() else ("texture_%d" % fallback_idx)


static func _make_unique_name(base_name: String, used: Dictionary) -> String:
	var key := base_name.to_lower()
	if not used.has(key):
		used[key] = true
		return base_name
	var suffix := 1
	while used.has(("%s_%d" % [base_name, suffix]).to_lower()):
		suffix += 1
	var candidate := "%s_%d" % [base_name, suffix]
	used[candidate.to_lower()] = true
	return candidate
