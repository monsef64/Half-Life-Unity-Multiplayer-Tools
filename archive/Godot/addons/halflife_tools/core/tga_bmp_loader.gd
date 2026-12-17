@tool
class_name GoldSrcTgaBmpLoader
extends RefCounted

## Minimal safe TGA and BMP loader for GoldSrc skybox textures (gfx/env/*.tga or *.bmp).


static func load_texture(file_path: String, tex_name: String = "") -> ImageTexture:
	if file_path.is_empty() or not FileAccess.file_exists(file_path):
		return null

	var ext := file_path.get_extension().to_lower()
	var img: Image = null
	if ext == "tga":
		img = _load_tga(file_path)
	elif ext == "bmp":
		img = _load_bmp(file_path)

	if img == null:
		return null

	img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	tex.resource_name = tex_name if not tex_name.is_empty() else file_path.get_file().get_basename()
	return tex


static func _load_tga(file_path: String) -> Image:
	var data := FileAccess.get_file_as_bytes(file_path)
	if data.size() < 18:
		return null

	var id_length := data[0]
	var color_map_type := data[1]
	var image_type := data[2]
	var width := data[12] | (data[13] << 8)
	var height := data[14] | (data[15] << 8)
	var bpp := data[16]
	var descriptor := data[17]

	if color_map_type != 0 or (image_type != 2 and image_type != 10) or width <= 0 or height <= 0:
		return null
	if bpp != 24 and bpp != 32:
		return null

	var bytes_per_pixel := bpp / 8
	var offset := 18 + id_length
	if offset >= data.size():
		return null

	var pixel_count := width * height
	var has_alpha := (bytes_per_pixel == 4)
	var out_bytes := PackedByteArray()
	out_bytes.resize(pixel_count * (4 if has_alpha else 3))
	var top_down := (descriptor & 0x20) != 0

	if image_type == 2:
		if offset + pixel_count * bytes_per_pixel > data.size():
			return null
		for y in range(height):
			var dst_y := y if top_down else (height - 1 - y)
			for x in range(width):
				var src_idx := offset + (y * width + x) * bytes_per_pixel
				var b := data[src_idx]
				var g := data[src_idx + 1]
				var r := data[src_idx + 2]
				if has_alpha:
					var d := (dst_y * width + x) * 4
					out_bytes[d] = r
					out_bytes[d + 1] = g
					out_bytes[d + 2] = b
					out_bytes[d + 3] = data[src_idx + 3]
				else:
					var d := (dst_y * width + x) * 3
					out_bytes[d] = r
					out_bytes[d + 1] = g
					out_bytes[d + 2] = b
	else:
		var p := 0
		while p < pixel_count and offset < data.size():
			var header := data[offset]
			offset += 1
			var count := (header & 0x7F) + 1
			if (header & 0x80) != 0:
				if offset + bytes_per_pixel > data.size():
					break
				var b := data[offset]
				var g := data[offset + 1]
				var r := data[offset + 2]
				var a := data[offset + 3] if has_alpha else 255
				offset += bytes_per_pixel
				for _k in range(count):
					if p >= pixel_count:
						break
					var y := p / width
					var x := p % width
					var dst_y := y if top_down else (height - 1 - y)
					if has_alpha:
						var d := (dst_y * width + x) * 4
						out_bytes[d] = r
						out_bytes[d + 1] = g
						out_bytes[d + 2] = b
						out_bytes[d + 3] = a
					else:
						var d := (dst_y * width + x) * 3
						out_bytes[d] = r
						out_bytes[d + 1] = g
						out_bytes[d + 2] = b
					p += 1
			else:
				for _k in range(count):
					if p >= pixel_count or offset + bytes_per_pixel > data.size():
						break
					var b := data[offset]
					var g := data[offset + 1]
					var r := data[offset + 2]
					var a := data[offset + 3] if has_alpha else 255
					offset += bytes_per_pixel
					var y := p / width
					var x := p % width
					var dst_y := y if top_down else (height - 1 - y)
					if has_alpha:
						var d := (dst_y * width + x) * 4
						out_bytes[d] = r
						out_bytes[d + 1] = g
						out_bytes[d + 2] = b
						out_bytes[d + 3] = a
					else:
						var d := (dst_y * width + x) * 3
						out_bytes[d] = r
						out_bytes[d + 1] = g
						out_bytes[d + 2] = b
					p += 1

	var fmt := Image.FORMAT_RGBA8 if has_alpha else Image.FORMAT_RGB8
	return Image.create_from_data(width, height, false, fmt, out_bytes)


static func _load_bmp(file_path: String) -> Image:
	var data := FileAccess.get_file_as_bytes(file_path)
	if data.size() < 54 or data[0] != 66 or data[1] != 77: # 'B', 'M'
		return null

	var pixel_ofs := data.decode_s32(10)
	var width := data.decode_s32(18)
	var raw_height := data.decode_s32(22)
	var bpp := data.decode_s16(28)
	var compression := data.decode_s32(30)

	if compression != 0 or (bpp != 24 and bpp != 32) or width <= 0 or raw_height == 0:
		return null

	var top_down := raw_height < 0
	var height := absi(raw_height)
	var bytes_per_pixel := bpp / 8
	var has_alpha := (bytes_per_pixel == 4)
	var row_stride := ((width * bpp + 31) / 32) * 4
	if pixel_ofs + row_stride * height > data.size():
		return null

	var out_bytes := PackedByteArray()
	out_bytes.resize(width * height * (4 if has_alpha else 3))

	for y in range(height):
		var dst_y := y if top_down else (height - 1 - y)
		var row_start := pixel_ofs + y * row_stride
		for x in range(width):
			var src_idx := row_start + x * bytes_per_pixel
			var b := data[src_idx]
			var g := data[src_idx + 1]
			var r := data[src_idx + 2]
			if has_alpha:
				var d := (dst_y * width + x) * 4
				out_bytes[d] = r
				out_bytes[d + 1] = g
				out_bytes[d + 2] = b
				out_bytes[d + 3] = data[src_idx + 3]
			else:
				var d := (dst_y * width + x) * 3
				out_bytes[d] = r
				out_bytes[d + 1] = g
				out_bytes[d + 2] = b

	var fmt := Image.FORMAT_RGBA8 if has_alpha else Image.FORMAT_RGB8
	return Image.create_from_data(width, height, false, fmt, out_bytes)
