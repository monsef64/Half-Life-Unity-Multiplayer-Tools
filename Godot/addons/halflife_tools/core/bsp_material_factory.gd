@tool
class_name BspMaterialFactory
extends RefCounted

## Decodes GoldSrc BSP/WAD3 textures into ImageTexture resources (with chroma-key blue-fringe cleanup
## and RGB dilation on masked textures) and builds lightmapped, cutout, water, translucent, and skybox materials.

const SHADER_LIGHTMAPPED_PATH := "res://addons/halflife_tools/shaders/goldsrc_lightmapped.gdshader"
const SHADER_LIGHTMAPPED_CUTOUT_PATH := "res://addons/halflife_tools/shaders/goldsrc_lightmapped_cutout.gdshader"
const SHADER_SKYBOX_PATH := "res://addons/halflife_tools/shaders/goldsrc_skybox.gdshader"


static func build_diffuse_textures(data: Dictionary, _options: Dictionary) -> Array:
	var result: Array = []
	var textures: Array = data.get("textures", [])
	if textures.is_empty():
		return result

	var used_names: Dictionary = {}
	for i in range(textures.size()):
		var src: Dictionary = textures[i]
		if src.is_empty():
			result.append(null)
			continue

		var pal_indices: PackedByteArray = src.get("palette_indices", PackedByteArray())
		var pal_rgb: PackedByteArray = src.get("palette_rgb", PackedByteArray())
		var w: int = src.get("width", 0)
		var h: int = src.get("height", 0)
		if pal_indices.is_empty() or pal_rgb.is_empty() or w <= 0 or h <= 0:
			result.append(null)
			continue

		var has_alpha: bool = src.get("is_masked", false)
		var pixel_count := w * h
		var bytes := PackedByteArray()

		if has_alpha:
			bytes.resize(pixel_count * 4)
			for p in range(mini(pixel_count, pal_indices.size())):
				var pal_idx := int(pal_indices[p])
				var ofs := pal_idx * 3
				var di := p * 4
				if ofs + 2 < pal_rgb.size():
					bytes[di] = pal_rgb[ofs]
					bytes[di + 1] = pal_rgb[ofs + 1]
					bytes[di + 2] = pal_rgb[ofs + 2]
				else:
					bytes[di] = 255
					bytes[di + 1] = 255
					bytes[di + 2] = 255
				bytes[di + 3] = 0 if pal_idx == 255 else 255

			if is_palette_255_chroma_key_blue(pal_rgb):
				MdlMaterialFactory.cleanup_chroma_key_blue_fringes_rgba(bytes, w, h)
			MdlMaterialFactory.dilate_opaque_rgb_into_transparent_pixels_rgba(bytes, w, h)
		else:
			bytes.resize(pixel_count * 3)
			for p in range(mini(pixel_count, pal_indices.size())):
				var pal_idx := int(pal_indices[p])
				var ofs := pal_idx * 3
				var di := p * 3
				if ofs + 2 < pal_rgb.size():
					bytes[di] = pal_rgb[ofs]
					bytes[di + 1] = pal_rgb[ofs + 1]
					bytes[di + 2] = pal_rgb[ofs + 2]
				else:
					bytes[di] = 255
					bytes[di + 1] = 255
					bytes[di + 2] = 255

		var img := Image.create_from_data(w, h, false, Image.FORMAT_RGBA8 if has_alpha else Image.FORMAT_RGB8, bytes)
		img.generate_mipmaps()
		var tex := ImageTexture.create_from_image(img)
		tex.resource_name = _make_unique_name(_sanitize_tex_name(src.get("name", ""), "tex_%d" % i), used_names)
		result.append(tex)

	return result


static func create_surface_material(
		bsp_tex: Dictionary,
		diffuse_tex: ImageTexture,
		lightmap_atlas: ImageTexture,
		tex_idx: int,
		atlas_idx: int,
		options: Dictionary,
		used_names: Dictionary,
		entity_alpha: float = 1.0) -> Material:
	var is_masked: bool = (not bsp_tex.is_empty()) and bool(bsp_tex.get("is_masked", false))
	var is_water: bool = (not bsp_tex.is_empty()) and bool(bsp_tex.get("is_water", false))
	var is_translucent: bool = (not is_water) and (entity_alpha < 0.995)
	var has_lightmap: bool = (lightmap_atlas != null) and (not is_water) and (not is_translucent)

	var base_name := String(bsp_tex.get("name", "")) if not bsp_tex.is_empty() else ("mat_%d" % tex_idx)
	if base_name.is_empty():
		base_name = "mat_%d" % tex_idx
	if has_lightmap:
		base_name = "%s_lm%d" % [base_name, atlas_idx]
	var mat_name := _make_unique_name(_sanitize_tex_name(base_name, "mat_%d" % tex_idx), used_names)

	if has_lightmap:
		var shader := _load_addon_shader("goldsrc_lightmapped_cutout.gdshader" if is_masked else "goldsrc_lightmapped.gdshader")
		if shader != null:
			var smat := ShaderMaterial.new()
			smat.shader = shader
			smat.resource_name = mat_name
			if diffuse_tex != null:
				smat.set_shader_parameter("albedo_tex", diffuse_tex)
			smat.set_shader_parameter("lightmap_tex", lightmap_atlas)
			smat.set_shader_parameter("albedo_color", Color.WHITE)
			smat.set_shader_parameter("lightmap_scale", float(options.get("lightmap_overbright", 2.0)))
			smat.set_shader_parameter("dynamic_light_weight", float(options.get("dynamic_light_weight", 0.25)))
			if is_masked:
				smat.set_shader_parameter("alpha_cutoff", 0.5)
			return smat

	var std := StandardMaterial3D.new()
	std.resource_name = mat_name
	if diffuse_tex != null:
		std.albedo_texture = diffuse_tex

	if is_water:
		std.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		std.albedo_color = Color(1.0, 1.0, 1.0, 0.75)
	elif is_translucent:
		std.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		std.albedo_color = Color(1.0, 1.0, 1.0, clampf(entity_alpha, 0.0, 1.0))
	elif is_masked:
		std.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		std.alpha_scissor_threshold = 0.5
		std.albedo_color = Color.WHITE
	else:
		std.albedo_color = Color.WHITE

	var filter_mode: int = options.get("texture_filter_mode", 0) # 0=Bilinear, 1=Point
	std.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS if filter_mode == 1 else BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	return std


static func create_skybox_material(
		sky_name: String,
		resolve_sky_face: Callable,
		created_textures: Array) -> ShaderMaterial:
	if sky_name.strip_edges().is_empty() or not resolve_sky_face.is_valid():
		return null

	var sky_shader := _load_addon_shader("goldsrc_skybox.gdshader")
	if sky_shader == null:
		return null

	var suffixes := ["ft", "bk", "lf", "rt", "up", "dn"]
	var params := ["tex_ft", "tex_bk", "tex_lf", "tex_rt", "tex_up", "tex_dn"]
	var loaded := []
	loaded.resize(6)
	var found_count := 0

	for i in range(6):
		var path: String = resolve_sky_face.call("%s%s" % [sky_name, suffixes[i]])
		if not path.is_empty():
			var tex := GoldSrcTgaBmpLoader.load_texture(path, "%s_%s" % [sky_name, suffixes[i]])
			if tex != null:
				loaded[i] = tex
				created_textures.append(tex)
				found_count += 1

	if found_count == 0:
		return null

	var mat := ShaderMaterial.new()
	mat.shader = sky_shader
	mat.resource_name = "Skybox_%s" % sky_name
	for i in range(6):
		if loaded[i] != null:
			mat.set_shader_parameter(params[i], loaded[i])
	return mat


static func _load_addon_shader(shader_file_name: String) -> Shader:
	var script_res: Script = BspMaterialFactory
	if script_res != null and not script_res.resource_path.is_empty():
		var addon_root := script_res.resource_path.get_base_dir().get_base_dir()
		var candidate := addon_root.path_join("shaders").path_join(shader_file_name)
		if ResourceLoader.exists(candidate):
			var s := load(candidate) as Shader
			if s != null:
				return s
	var fallback := "res://addons/halflife_tools/shaders".path_join(shader_file_name)
	if ResourceLoader.exists(fallback):
		return load(fallback) as Shader
	return null


static func is_palette_255_chroma_key_blue(palette_rgb: PackedByteArray) -> bool:
	if palette_rgb.size() < 256 * 3:
		return false
	var ofs := 255 * 3
	return MdlMaterialFactory.is_near_chroma_blue(palette_rgb[ofs], palette_rgb[ofs + 1], palette_rgb[ofs + 2])


static func _sanitize_tex_name(raw_name: String, fallback: String) -> String:
	if raw_name.strip_edges().is_empty():
		return fallback
	var cleaned := raw_name.strip_edges().replace("{", "_").replace("!", "_").replace("/", "_").replace("\\", "_")
	return cleaned if not cleaned.is_empty() else fallback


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
