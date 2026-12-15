@tool
class_name Wad3Archive
extends RefCounted

## Reads GoldSrc WAD3 (.wad) texture archives.

const TYPE_MIPTEX := 0x43 # 67

var file_path: String = ""
var _reader: GoldSrcBinaryReader = null
var _entries: Dictionary = {} # lowercase name -> Dictionary


static func open(path: String) -> Wad3Archive:
	var reader := GoldSrcBinaryReader.from_file(path)
	if reader == null or reader.length < 12:
		return null

	var magic := reader.read_fixed_string(4)
	if magic != "WAD3":
		return null

	var num_lumps := reader.read_i32()
	var info_table_ofs := reader.read_i32()

	var archive := Wad3Archive.new()
	archive.file_path = path
	archive._reader = reader

	if num_lumps <= 0 or info_table_ofs < 12 or info_table_ofs >= reader.length:
		return archive

	reader.seek(info_table_ofs)
	for _i in range(num_lumps):
		if reader.tell() + 32 > reader.length:
			break
		var file_pos := reader.read_i32()
		var disk_size := reader.read_i32()
		var _uncomp_size := reader.read_i32()
		var lump_type := reader.read_u8()
		var compression := reader.read_u8()
		var _pad := reader.read_i16()
		var lump_name := reader.read_fixed_string(16)

		if not lump_name.is_empty():
			var key := lump_name.to_lower()
			if not archive._entries.has(key):
				archive._entries[key] = {
					"file_pos": file_pos,
					"disk_size": disk_size,
					"type": lump_type,
					"compression": compression,
					"name": lump_name,
				}

	return archive


func contains_texture(tex_name: String) -> bool:
	return not tex_name.is_empty() and _entries.has(tex_name.to_lower())


func read_mip_texture(tex_name: String) -> Dictionary:
	if tex_name.is_empty():
		return {}
	var key := tex_name.to_lower()
	if not _entries.has(key):
		return {}

	var entry: Dictionary = _entries[key]
	if entry["compression"] != 0 or entry["type"] != TYPE_MIPTEX:
		return {}

	var reader := _reader if _reader != null else GoldSrcBinaryReader.from_file(file_path)
	if reader == null:
		return {}
	_reader = reader

	var file_pos: int = entry["file_pos"]
	if file_pos < 0 or file_pos + 40 > reader.length:
		return {}

	return read_miptex_at_offset(reader, file_pos, tex_name)


static func read_miptex_at_offset(reader: GoldSrcBinaryReader, miptex_start: int, fallback_name: String = "") -> Dictionary:
	if miptex_start < 0 or miptex_start + 40 > reader.length:
		return {}

	reader.seek(miptex_start)
	var tex_name := reader.read_fixed_string(16)
	if tex_name.is_empty():
		tex_name = fallback_name if not fallback_name.is_empty() else "unnamed"

	var w := reader.read_u32()
	var h := reader.read_u32()
	var ofs0 := reader.read_u32()
	var _ofs1 := reader.read_u32()
	var _ofs2 := reader.read_u32()
	var ofs3 := reader.read_u32()

	var is_masked := tex_name.begins_with("{")
	var is_water := tex_name.begins_with("!")
	var is_sky := tex_name.to_lower().begins_with("sky")
	var is_tool := is_tool_texture_name(tex_name)

	if ofs0 == 0 or w <= 0 or h <= 0 or w > 4096 or h > 4096:
		return {
			"name": tex_name,
			"width": w,
			"height": h,
			"is_embedded": false,
			"is_masked": is_masked,
			"is_water": is_water,
			"is_sky": is_sky,
			"is_tool": is_tool,
			"palette_indices": PackedByteArray(),
			"palette_rgb": PackedByteArray(),
		}

	var mip0_abs := miptex_start + ofs0
	var pixel_count := w * h
	if mip0_abs + pixel_count > reader.length:
		return {}

	reader.seek(mip0_abs)
	var indices := reader.read_bytes(pixel_count)

	var mip3_pixels := maxi(1, w / 8) * maxi(1, h / 8)
	var palette_count_abs := miptex_start + ofs3 + mip3_pixels

	var palette_rgb := PackedByteArray()
	if ofs3 > 0 and palette_count_abs + 2 <= reader.length:
		reader.seek(palette_count_abs)
		var pal_colors := reader.read_u16()
		var read_colors := mini(pal_colors, 256)
		var remaining := reader.length - reader.tell()
		if read_colors > 0 and remaining >= read_colors * 3:
			var raw_pal := reader.read_bytes(read_colors * 3)
			palette_rgb.resize(256 * 3)
			for i in range(raw_pal.size()):
				palette_rgb[i] = raw_pal[i]

	if palette_rgb.is_empty():
		palette_rgb.resize(256 * 3)
		for i in range(256):
			palette_rgb[i * 3] = i
			palette_rgb[i * 3 + 1] = i
			palette_rgb[i * 3 + 2] = i

	return {
		"name": tex_name,
		"width": w,
		"height": h,
		"is_embedded": true,
		"is_masked": is_masked,
		"is_water": is_water,
		"is_sky": is_sky,
		"is_tool": is_tool,
		"palette_indices": indices,
		"palette_rgb": palette_rgb,
	}


static func is_tool_texture_name(tex_name: String) -> bool:
	if tex_name.is_empty():
		return false
	var lower := tex_name.to_lower()
	return lower == "clip" or lower == "null" or lower == "nodraw" or lower == "hint" or lower == "skip" or lower == "origin" or lower == "bevel" or lower == "aaatrigger"
