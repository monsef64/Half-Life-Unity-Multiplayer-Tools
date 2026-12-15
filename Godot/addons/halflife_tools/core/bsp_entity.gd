@tool
class_name BspEntity
extends Node3D

## Runtime metadata component attached to imported GoldSrc BSP entities.

@export var bsp_class_name: String = ""
@export var target_name: String = ""
@export var target: String = ""
@export var model: String = ""
@export var spawn_flags: int = 0
@export var goldsrc_origin: Vector3 = Vector3.ZERO
@export var goldsrc_angles: Vector3 = Vector3.ZERO
@export var properties: Dictionary = {}


func get_prop_string(key: String, fallback: String = "") -> String:
	for k in properties.keys():
		if String(k).to_lower() == key.to_lower():
			return String(properties[k])
	return fallback


func get_prop_float(key: String, fallback: float = 0.0) -> float:
	var val := get_prop_string(key, "")
	if val.is_valid_float():
		return val.to_float()
	return fallback


func get_prop_int(key: String, fallback: int = 0) -> int:
	var val := get_prop_string(key, "")
	if val.is_valid_int():
		return val.to_int()
	return fallback


func get_prop_vec3(key: String, fallback: Vector3 = Vector3.ZERO) -> Vector3:
	var raw := get_prop_string(key, "").strip_edges()
	if raw.is_empty():
		return fallback
	var parts := raw.split(" ", false)
	if parts.size() < 3:
		return fallback
	if parts[0].is_valid_float() and parts[1].is_valid_float() and parts[2].is_valid_float():
		return Vector3(parts[0].to_float(), parts[1].to_float(), parts[2].to_float())
	return fallback
