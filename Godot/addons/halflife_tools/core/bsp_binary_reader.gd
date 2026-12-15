@tool
class_name GoldSrcBinaryReader
extends RefCounted

## Fast, bounds-checked little-endian binary reader over a PackedByteArray.

var data: PackedByteArray
var pos: int = 0
var length: int = 0


func _init(bytes: PackedByteArray = PackedByteArray()) -> void:
	data = bytes
	length = bytes.size()
	pos = 0


static func from_file(path: String) -> GoldSrcBinaryReader:
	if path.is_empty() or not FileAccess.file_exists(path):
		return null
	var bytes := FileAccess.get_file_as_bytes(path)
	if bytes.is_empty():
		return null
	return GoldSrcBinaryReader.new(bytes)


func seek(offset: int) -> void:
	pos = clampi(offset, 0, length)


func tell() -> int:
	return pos


func read_u8() -> int:
	if pos + 1 > length:
		pos = length
		return 0
	var v := data[pos]
	pos += 1
	return v


func read_i16() -> int:
	if pos + 2 > length:
		pos = length
		return 0
	var v := data.decode_s16(pos)
	pos += 2
	return v


func read_u16() -> int:
	if pos + 2 > length:
		pos = length
		return 0
	var v := data.decode_u16(pos)
	pos += 2
	return v


func read_i32() -> int:
	if pos + 4 > length:
		pos = length
		return 0
	var v := data.decode_s32(pos)
	pos += 4
	return v


func read_u32() -> int:
	if pos + 4 > length:
		pos = length
		return 0
	var v := data.decode_u32(pos)
	pos += 4
	return v


func read_f32() -> float:
	if pos + 4 > length:
		pos = length
		return 0.0
	var v := data.decode_float(pos)
	pos += 4
	return v


func read_vec3() -> Vector3:
	return Vector3(read_f32(), read_f32(), read_f32())


func read_bytes(count: int) -> PackedByteArray:
	if count <= 0 or pos >= length:
		return PackedByteArray()
	var avail := mini(count, length - pos)
	var slice := data.slice(pos, pos + avail)
	pos += avail
	return slice


func read_i32_array(count: int) -> Array[int]:
	var arr: Array[int] = []
	arr.resize(maxi(0, count))
	for i in range(arr.size()):
		arr[i] = read_i32()
	return arr


func read_f32_array(count: int) -> Array[float]:
	var arr: Array[float] = []
	arr.resize(maxi(0, count))
	for i in range(arr.size()):
		arr[i] = read_f32()
	return arr


func read_fixed_string(byte_len: int) -> String:
	var raw := read_bytes(byte_len)
	var nul := raw.find(0)
	if nul >= 0:
		raw = raw.slice(0, nul)
	return raw.get_string_from_ascii()
