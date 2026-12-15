@tool
class_name MdlBodyGroupController
extends Node

## Runtime helper attached to imported GoldSrc MDL root nodes for switching bodygroup variants.
## Each entry in `body_groups` is a Dictionary: {"name": String, "base": int, "nodes": Array[NodePath]}.

@export var body_groups: Array[Dictionary] = []


func set_body_group(group_index: int, model_index: int) -> void:
	if group_index < 0 or group_index >= body_groups.size():
		return
	var entry: Dictionary = body_groups[group_index]
	var nodes: Array = entry.get("nodes", [])
	for i in range(nodes.size()):
		var node := get_node_or_null(nodes[i])
		if node is Node3D:
			(node as Node3D).visible = (i == model_index)


func set_body_value(body_value: int) -> void:
	for entry in body_groups:
		var base: int = maxi(1, int(entry.get("base", 1)))
		var nodes: Array = entry.get("nodes", [])
		var count := nodes.size()
		if count <= 1:
			continue
		var model_idx := (body_value / base) % count
		for i in range(count):
			var node := get_node_or_null(nodes[i])
			if node is Node3D:
				(node as Node3D).visible = (i == model_idx)
