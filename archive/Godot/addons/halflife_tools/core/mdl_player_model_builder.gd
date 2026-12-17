@tool
class_name MdlPlayerModelBuilder
extends RefCounted

## Converts parsed GoldSrc MDL v10 data into a Godot 4 Node3D hierarchy with
## Skeleton3D, skinned ArrayMeshes, StandardMaterial3D assets, AnimationPlayer,
## HitBoxes (Area3D / StaticBody3D), Attachments (Marker3D), and BodyGroups.


static func default_options() -> Dictionary:
	return {
		"scale": GoldSrcCoordinates.DEFAULT_SCALE,
		"skin_family": 0,
		"only_default_bodypart_models": false,
		"import_animations": true,
		"zero_motion_bone_movement": true,
		"import_animation_events": true,
		"use_cutout_for_masked_textures": true,
		"texture_filter_mode": 0, # 0=Auto, 1=Point, 2=Bilinear
		"import_hitboxes": true,
		"hitbox_colliders_as_triggers": true,
		"import_attachments": true,
		"import_player_weapons": false,
		"p_weapon_files": [],
	}


static func build(data: Dictionary, options: Dictionary = {}) -> Dictionary:
	if data.is_empty() or data.get("is_sequence_group_file", false):
		return {}

	var opts := default_options()
	for k in options.keys():
		opts[k] = options[k]

	var scale: float = opts["scale"]
	if scale <= 0.0:
		scale = GoldSrcCoordinates.DEFAULT_SCALE

	var model_name: String = _clean_node_name(data.get("model_name", ""), "HalfLifeModel")
	var root := Node3D.new()
	root.name = model_name

	var parsed_textures: Array = data.get("textures", [])
	var textures := MdlMaterialFactory.build_textures(parsed_textures, opts)
	var materials := MdlMaterialFactory.build_materials(textures, parsed_textures, opts)

	var skeleton := Skeleton3D.new()
	skeleton.name = "Skeleton3D"
	root.add_child(skeleton)

	_build_skeleton(skeleton, data, scale)
	_align_reference_standing_pose(skeleton, data)

	var mesh_result := _build_bodypart_meshes(root, skeleton, data, materials, opts, scale)
	var meshes: Array[ArrayMesh] = mesh_result["meshes"]

	if opts["import_hitboxes"]:
		_build_hitboxes(skeleton, data, opts, scale)

	if opts["import_attachments"]:
		_build_attachments(skeleton, data, scale)

	var clips: Array[Animation] = []
	if opts["import_animations"]:
		clips = MdlAnimationBuilder.build_animations(root, skeleton, data, opts)

	var attached_weapons: Array[Node3D] = []
	var weapon_entries: Array = opts.get("p_weapon_files", [])
	if bool(opts.get("import_player_weapons", false)) and not weapon_entries.is_empty():
		var w_res := attach_p_weapons(root, skeleton, data, weapon_entries, opts)
		attached_weapons = w_res.get("weapons", [])
		for wt in w_res.get("textures", []):
			textures.append(wt)
		for wm in w_res.get("materials", []):
			materials.append(wm)
		for wmesh in w_res.get("meshes", []):
			meshes.append(wmesh)
		for wc in w_res.get("clips", []):
			clips.append(wc)

	return {
		"root": root,
		"skeleton": skeleton,
		"textures": textures,
		"materials": materials,
		"meshes": meshes,
		"clips": clips,
		"attached_weapons": attached_weapons,
	}


static func _build_skeleton(skeleton: Skeleton3D, data: Dictionary, scale: float) -> void:
	var bones_data: Array = data.get("bones", [])
	var used_names: Dictionary = {}

	for i in range(bones_data.size()):
		var b: Dictionary = bones_data[i]
		var raw_name: String = b.get("name", "")
		var clean := _clean_node_name(raw_name, "bone_%d" % i)
		# Bone names in Skeleton3D must be unique
		var unique := _make_unique_name(clean, used_names)
		skeleton.add_bone(unique)

	for i in range(bones_data.size()):
		var b: Dictionary = bones_data[i]
		var parent_idx: int = b.get("parent", -1)
		if parent_idx >= 0 and parent_idx < bones_data.size() and parent_idx != i:
			skeleton.set_bone_parent(i, parent_idx)

		var val: Array = b["value"]
		var pos := GoldSrcCoordinates.pos_to_godot(val[0], val[1], val[2], scale)
		var rot := GoldSrcCoordinates.rot_to_godot(val[3], val[4], val[5])
		skeleton.set_bone_rest(i, Transform3D(Basis(rot), pos))

	skeleton.reset_bone_poses()


static func _align_reference_standing_pose(skeleton: Skeleton3D, data: Dictionary) -> void:
	var sequences: Array = data.get("sequences", [])
	var bones_data: Array = data.get("bones", [])
	if sequences.is_empty() or bones_data.is_empty():
		return

	var ref_seq: Dictionary = {}
	for s in sequences:
		var bf: Array = s.get("bone_frames", [])
		if bf.is_empty():
			continue
		var s_name := String(s.get("name", "")).to_lower()
		if ref_seq.is_empty() or s_name == "idle" or s_name == "idle1" or s_name == "look_idle":
			ref_seq = s
			if s_name == "idle" or s_name == "idle1":
				break

	if ref_seq.is_empty():
		return

	var frame0: Array = ref_seq["bone_frames"][0]
	for i in range(mini(bones_data.size(), frame0.size())):
		if bones_data[i]["parent"] >= 0:
			continue
		var bone: Dictionary = bones_data[i]
		var frame: Dictionary = frame0[i]
		var val: Array = bone["value"]
		var b_scale: Array = bone["scale"]
		var f_rot: Vector3 = frame["rot"]

		var q_bind := GoldSrcCoordinates.rot_to_godot(val[3], val[4], val[5])
		var q_ref := GoldSrcCoordinates.rot_to_godot(
			val[3] + f_rot.x * b_scale[3],
			val[4] + f_rot.y * b_scale[4],
			val[5] + f_rot.z * b_scale[5]
		)

		var q_diff := q_ref * q_bind.inverse()
		var yaw_len := sqrt(q_diff.y * q_diff.y + q_diff.w * q_diff.w)
		if yaw_len < 0.0001:
			continue

		var yaw_only := Quaternion(0.0, q_diff.y / yaw_len, 0.0, q_diff.w / yaw_len)
		var rest := skeleton.get_bone_rest(i)
		rest.basis = Basis(yaw_only * q_bind)
		skeleton.set_bone_rest(i, rest)

	skeleton.reset_bone_poses()


static func _build_bodypart_meshes(
		root: Node3D,
		skeleton: Skeleton3D,
		data: Dictionary,
		materials: Array[StandardMaterial3D],
		options: Dictionary,
		scale: float) -> Dictionary:
	var built_meshes: Array[ArrayMesh] = []
	var body_parts: Array = data.get("body_parts", [])
	if body_parts.is_empty():
		return {"meshes": built_meshes}

	var skin_family := _clamp_skin_family(data, int(options.get("skin_family", 0)))
	var only_default: bool = options.get("only_default_bodypart_models", false)
	var controller_groups: Array[Dictionary] = []
	var used_mesh_names: Dictionary = {}
	var has_bones := skeleton.get_bone_count() > 0

	for bp_idx in range(body_parts.size()):
		var bp: Dictionary = body_parts[bp_idx]
		var models: Array = bp.get("models", [])
		if models.is_empty():
			continue

		var parent_node: Node3D = skeleton if has_bones else root
		if body_parts.size() > 1 or models.size() > 1:
			var bp_node := Node3D.new()
			bp_node.name = _clean_node_name(bp.get("name", ""), "bodypart_%d" % bp_idx)
			parent_node.add_child(bp_node)
			parent_node = bp_node

		var used_child_names: Dictionary = {}
		var model_count := 1 if only_default else models.size()
		var group_node_paths: Array[NodePath] = []

		for m_idx in range(model_count):
			var model: Dictionary = models[m_idx]
			var model_meshes: Array = model.get("meshes", [])
			if model_meshes.is_empty():
				continue

			var child_name: String = _make_unique_name(_clean_node_name(String(model.get("name", "")), "model_%d" % m_idx), used_child_names)
			var mesh := _build_single_model_mesh(model, data, skeleton, skin_family, scale, materials)
			if mesh == null:
				continue

			mesh.resource_name = _make_unique_name(_clean_node_name(String(model.get("name", "")), "mesh_%d" % built_meshes.size()), used_mesh_names)

			var mesh_inst := MeshInstance3D.new()
			mesh_inst.name = child_name
			mesh_inst.mesh = mesh
			mesh_inst.visible = (m_idx == 0)
			parent_node.add_child(mesh_inst)
			if has_bones:
				mesh_inst.skeleton = mesh_inst.get_path_to(skeleton)

			group_node_paths.append(root.get_path_to(mesh_inst))
			built_meshes.append(mesh)

		if group_node_paths.size() > 1:
			controller_groups.append({
				"name": bp.get("name", "bodypart_%d" % bp_idx),
				"base": int(bp.get("base", 1)),
				"nodes": group_node_paths,
			})

	if not controller_groups.is_empty():
		root.set_script(MdlBodyGroupController)
		root.set("body_groups", controller_groups)

	return {"meshes": built_meshes}


static func _build_single_model_mesh(
		model: Dictionary,
		data: Dictionary,
		skeleton: Skeleton3D,
		skin_family: int,
		scale: float,
		materials: Array[StandardMaterial3D]) -> ArrayMesh:
	var raw_verts: Array = model.get("vertices", [])
	var raw_norms: Array = model.get("normals", [])
	var vert_bones: PackedByteArray = model.get("vert_bone_indices", PackedByteArray())
	var norm_bones: PackedByteArray = model.get("norm_bone_indices", PackedByteArray())
	var sub_meshes: Array = model.get("meshes", [])
	if raw_verts.is_empty() or sub_meshes.is_empty():
		return null

	var bone_count := skeleton.get_bone_count()
	var global_rests: Array[Transform3D] = []
	global_rests.resize(bone_count)
	for b in range(bone_count):
		global_rests[b] = skeleton.get_bone_global_rest(b)

	var bind_verts := PackedVector3Array()
	bind_verts.resize(raw_verts.size())
	for k in range(raw_verts.size()):
		var v: Vector3 = raw_verts[k]
		var local_v := GoldSrcCoordinates.pos_to_godot(v.x, v.y, v.z, scale)
		var b_idx := int(vert_bones[k]) if k < vert_bones.size() else 0
		if b_idx >= 0 and b_idx < bone_count:
			bind_verts[k] = global_rests[b_idx] * local_v
		else:
			bind_verts[k] = local_v

	var bind_norms := PackedVector3Array()
	bind_norms.resize(raw_norms.size())
	for k in range(raw_norms.size()):
		var n: Vector3 = raw_norms[k]
		var local_n := GoldSrcCoordinates.dir_to_godot(n.x, n.y, n.z)
		var b_idx := int(norm_bones[k]) if k < norm_bones.size() else 0
		if b_idx >= 0 and b_idx < bone_count:
			bind_norms[k] = (global_rests[b_idx].basis * local_n).normalized()
		else:
			bind_norms[k] = local_n.normalized()

	var array_mesh := ArrayMesh.new()
	var parsed_textures: Array = data.get("textures", [])

	for m in range(sub_meshes.size()):
		var parsed_mesh: Dictionary = sub_meshes[m]
		var tris: Array = parsed_mesh.get("triangles", [])
		if tris.is_empty():
			continue

		var tex_w := 1.0
		var tex_h := 1.0
		var is_flat_shade := false
		var skin_ref: int = parsed_mesh["info"]["skin_ref"]
		var tex_idx := _resolve_skin_ref(data, skin_ref, skin_family)

		if tex_idx >= 0 and tex_idx < parsed_textures.size():
			var ptex: Dictionary = parsed_textures[tex_idx]
			tex_w = maxf(1.0, float(ptex.get("width", 1)))
			tex_h = maxf(1.0, float(ptex.get("height", 1)))
			is_flat_shade = (int(ptex.get("flags", 0)) & MdlV10Parser.TEX_FLATSHADE) != 0

		var verts := PackedVector3Array()
		var norms := PackedVector3Array()
		var uvs := PackedVector2Array()
		var bones_arr := PackedInt32Array()
		var weights_arr := PackedFloat32Array()
		var indices := PackedInt32Array()

		verts.resize(tris.size() * 3)
		norms.resize(tris.size() * 3)
		uvs.resize(tris.size() * 3)
		indices.resize(tris.size() * 3)
		if bone_count > 0:
			bones_arr.resize(tris.size() * 3 * 4)
			weights_arr.resize(tris.size() * 3 * 4)

		for t in range(tris.size()):
			var tri: Dictionary = tris[t]
			var v0: Dictionary = tri["v0"]
			var v1: Dictionary = tri["v1"]
			var v2: Dictionary = tri["v2"]
			# GoldSrc triangle commands emit CW in RH space and pos_to_godot preserves handedness (det = +1);
			# Godot 4 ArrayMesh uses CW front-faces -> keep (v0, v1, v2)
			var ordered := [v0, v1, v2]
			var base_v := t * 3

			var flat_norm := Vector3.UP
			if is_flat_shade:
				var p0 := bind_verts[clampi(int(v0["v"]), 0, bind_verts.size() - 1)]
				var p1 := bind_verts[clampi(int(v1["v"]), 0, bind_verts.size() - 1)]
				var p2 := bind_verts[clampi(int(v2["v"]), 0, bind_verts.size() - 1)]
				var n_cand := (p2 - p0).cross(p1 - p0)
				if n_cand.length_squared() > 0.000001:
					flat_norm = n_cand.normalized()

			for corner in range(3):
				var tv: Dictionary = ordered[corner]
				var dst := base_v + corner
				var vi := clampi(int(tv["v"]), 0, bind_verts.size() - 1)
				verts[dst] = bind_verts[vi]

				if is_flat_shade:
					norms[dst] = flat_norm
				elif not bind_norms.is_empty():
					var ni := clampi(int(tv["n"]), 0, bind_norms.size() - 1)
					norms[dst] = bind_norms[ni]
				else:
					norms[dst] = Vector3.UP

				uvs[dst] = Vector2(float(tv["s"]) / tex_w, float(tv["t"]) / tex_h)
				indices[dst] = dst

				if bone_count > 0:
					var b_idx := int(vert_bones[vi]) if vi < vert_bones.size() else 0
					b_idx = clampi(b_idx, 0, bone_count - 1)
					bones_arr[dst * 4] = b_idx
					weights_arr[dst * 4] = 1.0

		var arrays := []
		arrays.resize(Mesh.ARRAY_MAX)
		arrays[Mesh.ARRAY_VERTEX] = verts
		arrays[Mesh.ARRAY_NORMAL] = norms
		arrays[Mesh.ARRAY_TEX_UV] = uvs
		arrays[Mesh.ARRAY_INDEX] = indices
		if bone_count > 0:
			arrays[Mesh.ARRAY_BONES] = bones_arr
			arrays[Mesh.ARRAY_WEIGHTS] = weights_arr

		var surf_idx := array_mesh.get_surface_count()
		array_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)

		var mat: StandardMaterial3D = null
		if tex_idx >= 0 and tex_idx < materials.size():
			mat = materials[tex_idx]
		elif not materials.is_empty():
			mat = materials[0]
		if mat != null:
			array_mesh.surface_set_material(surf_idx, mat)

	return array_mesh if array_mesh.get_surface_count() > 0 else null


static func _build_hitboxes(skeleton: Skeleton3D, data: Dictionary, options: Dictionary, scale: float) -> void:
	var hitboxes: Array = data.get("hitboxes", [])
	var bone_count := skeleton.get_bone_count()
	if hitboxes.is_empty() or bone_count == 0:
		return

	var as_trigger: bool = options.get("hitbox_colliders_as_triggers", true)
	for i in range(hitboxes.size()):
		var hb: Dictionary = hitboxes[i]
		var b_idx: int = hb["bone"]
		if b_idx < 0 or b_idx >= bone_count:
			continue

		var ba := BoneAttachment3D.new()
		ba.name = "HitBoxAttachment_%d" % i
		ba.bone_name = skeleton.get_bone_name(b_idx)
		skeleton.add_child(ba)

		var col_node: Node3D = Area3D.new() if as_trigger else StaticBody3D.new()
		col_node.name = "HitBox_%d_Group%d" % [i, int(hb["group"])]
		ba.add_child(col_node)

		var p_min := GoldSrcCoordinates.vec_to_godot(hb["bb_min"], scale)
		var p_max := GoldSrcCoordinates.vec_to_godot(hb["bb_max"], scale)
		var center := (p_min + p_max) * 0.5
		var size := Vector3(absf(p_max.x - p_min.x), absf(p_max.y - p_min.y), absf(p_max.z - p_min.z))

		var shape := CollisionShape3D.new()
		shape.name = "Shape"
		var box := BoxShape3D.new()
		box.size = Vector3(maxf(0.005, size.x), maxf(0.005, size.y), maxf(0.005, size.z))
		shape.shape = box
		shape.position = center
		col_node.add_child(shape)


static func _build_attachments(skeleton: Skeleton3D, data: Dictionary, scale: float) -> void:
	var attachments: Array = data.get("attachments", [])
	var bone_count := skeleton.get_bone_count()
	if attachments.is_empty() or bone_count == 0:
		return

	for i in range(attachments.size()):
		var att: Dictionary = attachments[i]
		var b_idx: int = att["bone"]
		if b_idx < 0 or b_idx >= bone_count:
			continue

		var ba := BoneAttachment3D.new()
		ba.name = "AttachmentBone_%d" % i
		ba.bone_name = skeleton.get_bone_name(b_idx)
		skeleton.add_child(ba)

		var marker := Marker3D.new()
		var att_name: String = att.get("name", "")
		marker.name = _clean_node_name(att_name, "attachment_%d" % i)
		marker.position = GoldSrcCoordinates.vec_to_godot(att["org"], scale)
		ba.add_child(marker)


static func attach_p_weapons(
		player_root: Node3D,
		player_skeleton: Skeleton3D,
		player_data: Dictionary,
		weapon_entries: Array,
		options: Dictionary) -> Dictionary:
	var result := {
		"weapons": [] as Array[Node3D],
		"textures": [] as Array[ImageTexture],
		"materials": [] as Array[StandardMaterial3D],
		"meshes": [] as Array[ArrayMesh],
		"clips": [] as Array[Animation],
	}
	if player_root == null or player_skeleton == null or player_skeleton.get_bone_count() == 0:
		return result
	if weapon_entries.is_empty():
		return result

	var player_file := String(player_data.get("model_name", "")).get_file().to_lower()
	if player_file.begins_with("p_") or player_file.begins_with("v_") or player_file.begins_with("w_"):
		return result

	var player_bone_lookup: Dictionary = {}
	for b in range(player_skeleton.get_bone_count()):
		var b_key := player_skeleton.get_bone_name(b).to_lower()
		if not player_bone_lookup.has(b_key):
			player_bone_lookup[b_key] = b

	var r_hand_idx := _find_right_hand_bone_index(player_skeleton, player_bone_lookup)
	var scale: float = float(options.get("scale", GoldSrcCoordinates.DEFAULT_SCALE))
	if scale <= 0.0:
		scale = GoldSrcCoordinates.DEFAULT_SCALE

	var weapon_attachment: BoneAttachment3D = null
	var weapons_container: Node3D = null
	var primary_anchor_pb := r_hand_idx
	var used_weapon_names: Dictionary = {}

	for entry in weapon_entries:
		var w_path := ""
		var w_name := ""
		if entry is Dictionary:
			w_path = String(entry.get("path", ""))
			w_name = String(entry.get("id", ""))
		elif entry is String:
			w_path = String(entry)

		if w_path.is_empty() or not FileAccess.file_exists(w_path):
			continue
		var w_data := MdlV10Parser.parse_file(w_path)
		if w_data.is_empty() or bool(w_data.get("is_sequence_group_file", false)):
			continue

		var w_bones: Array = w_data.get("bones", [])
		var matched_bones: Dictionary = {}
		for wb in range(w_bones.size()):
			var wb_name := _clean_node_name(String(w_bones[wb].get("name", "")), "bone_%d" % wb).to_lower()
			var raw_wb_name := String(w_bones[wb].get("name", "")).strip_edges().to_lower()
			if player_bone_lookup.has(raw_wb_name):
				matched_bones[wb] = int(player_bone_lookup[raw_wb_name])
			elif player_bone_lookup.has(wb_name):
				matched_bones[wb] = int(player_bone_lookup[wb_name])

		if matched_bones.is_empty() and r_hand_idx < 0:
			continue

		if weapon_attachment == null:
			if primary_anchor_pb < 0:
				for wb in range(w_bones.size()):
					if matched_bones.has(wb):
						primary_anchor_pb = int(matched_bones[wb])
						break
			if primary_anchor_pb < 0:
				continue

			weapon_attachment = BoneAttachment3D.new()
			weapon_attachment.name = "WeaponAttachment"
			weapon_attachment.bone_name = player_skeleton.get_bone_name(primary_anchor_pb)
			player_skeleton.add_child(weapon_attachment)

			weapons_container = Node3D.new()
			weapons_container.name = "Weapons"
			weapon_attachment.add_child(weapons_container)

		if w_name.is_empty():
			w_name = w_path.get_file().get_basename()
		var node_name := _make_unique_name(_clean_node_name(w_name, "p_weapon"), used_weapon_names)

		var built := _build_attached_p_weapon(
			w_data,
			node_name,
			player_skeleton,
			primary_anchor_pb,
			matched_bones,
			scale,
			options
		)
		var w_root: Node3D = built.get("root", null)
		if w_root == null:
			continue

		w_root.visible = (result["weapons"].is_empty())
		weapons_container.add_child(w_root)
		result["weapons"].append(w_root)

		for wt in built.get("textures", []):
			result["textures"].append(wt)
		for wm in built.get("materials", []):
			result["materials"].append(wm)
		for wmesh in built.get("meshes", []):
			result["meshes"].append(wmesh)
		for wc in built.get("clips", []):
			result["clips"].append(wc)

	return result


static func _build_attached_p_weapon(
		w_data: Dictionary,
		node_name: String,
		player_skeleton: Skeleton3D,
		primary_anchor_pb: int,
		matched_bones: Dictionary,
		scale: float,
		options: Dictionary) -> Dictionary:
	var w_opts := default_options()
	for k in options.keys():
		w_opts[k] = options[k]
	w_opts["skin_family"] = 0
	w_opts["import_hitboxes"] = false
	w_opts["import_player_weapons"] = false

	var w_root := Node3D.new()
	w_root.name = node_name

	var parsed_textures: Array = w_data.get("textures", [])
	var textures := MdlMaterialFactory.build_textures(parsed_textures, w_opts)
	var materials := MdlMaterialFactory.build_materials(textures, parsed_textures, w_opts)

	var w_skeleton := Skeleton3D.new()
	w_skeleton.name = "Skeleton3D"
	w_root.add_child(w_skeleton)

	_build_skeleton(w_skeleton, w_data, scale)
	_apply_merged_bone_rests(w_skeleton, w_data, player_skeleton, primary_anchor_pb, matched_bones)

	var mesh_result := _build_bodypart_meshes(w_root, w_skeleton, w_data, materials, w_opts, scale)
	var meshes: Array[ArrayMesh] = mesh_result["meshes"]
	for m in meshes:
		if m != null and not m.resource_name.begins_with(node_name + "_"):
			m.resource_name = "%s_%s" % [node_name, m.resource_name]

	if bool(w_opts.get("import_attachments", true)):
		_build_attachments(w_skeleton, w_data, scale)

	var clips: Array[Animation] = []
	var w_bones: Array = w_data.get("bones", [])
	if bool(w_opts.get("import_animations", true)) and matched_bones.size() < w_bones.size():
		var anim_opts := w_opts.duplicate()
		anim_opts["skip_bone_indices"] = matched_bones
		clips = MdlAnimationBuilder.build_animations(w_root, w_skeleton, w_data, anim_opts)

	return {
		"root": w_root,
		"textures": textures,
		"materials": materials,
		"meshes": meshes,
		"clips": clips,
	}


static func _apply_merged_bone_rests(
		w_skeleton: Skeleton3D,
		w_data: Dictionary,
		player_skeleton: Skeleton3D,
		primary_anchor_pb: int,
		matched_bones: Dictionary) -> void:
	var w_bones: Array = w_data.get("bones", [])
	var bone_count := w_skeleton.get_bone_count()
	if bone_count == 0:
		return

	if matched_bones.is_empty():
		for wb in range(bone_count):
			var parent_wb := int(w_bones[wb].get("parent", -1)) if wb < w_bones.size() else -1
			if parent_wb < 0:
				w_skeleton.set_bone_rest(wb, Transform3D.IDENTITY)
		w_skeleton.reset_bone_poses()
		return

	var anchor_inv := player_skeleton.get_bone_global_rest(primary_anchor_pb).inverse()
	for wb in range(bone_count):
		if not matched_bones.has(wb):
			continue
		var pb: int = int(matched_bones[wb])
		var target_in_anchor := anchor_inv * player_skeleton.get_bone_global_rest(pb)
		var parent_wb := int(w_bones[wb].get("parent", -1)) if wb < w_bones.size() else -1
		if parent_wb < 0 or parent_wb >= bone_count or parent_wb == wb:
			w_skeleton.set_bone_rest(wb, target_in_anchor)
		else:
			var parent_g := w_skeleton.get_bone_global_rest(parent_wb)
			w_skeleton.set_bone_rest(wb, parent_g.inverse() * target_in_anchor)

	w_skeleton.reset_bone_poses()


static func _find_right_hand_bone_index(skeleton: Skeleton3D, bone_lookup: Dictionary) -> int:
	var candidates := [
		"bip01 r hand",
		"bip01 r_hand",
		"bip01_r_hand",
		"valvebiped.bip01_r_hand",
		"r hand",
		"r_hand",
		"hand_r",
		"righthand",
		"right_hand",
		"weapon_hand",
	]
	for key in candidates:
		if bone_lookup.has(key):
			return int(bone_lookup[key])
	for b in range(skeleton.get_bone_count()):
		var lower := skeleton.get_bone_name(b).to_lower()
		if lower.contains("r hand") or lower.contains("r_hand") or lower.contains("righthand"):
			return b
	return -1


static func _clamp_skin_family(data: Dictionary, requested: int) -> int:
	var families: int = data.get("num_skin_families", 0)
	if families <= 0:
		return 0
	return clampi(requested, 0, families - 1)


static func _resolve_skin_ref(data: Dictionary, skin_ref: int, skin_family: int) -> int:
	var table: PackedInt32Array = data.get("skin_ref_table", PackedInt32Array())
	var num_skin_ref: int = data.get("num_skin_ref", 0)
	var num_families: int = data.get("num_skin_families", 0)
	if table.is_empty() or num_skin_ref <= 0 or num_families <= 0:
		return skin_ref
	var idx := skin_family * num_skin_ref + skin_ref
	if idx >= 0 and idx < table.size():
		return table[idx]
	return skin_ref


static func _clean_node_name(raw: String, fallback: String) -> String:
	var cleaned := raw.strip_edges().replace("/", "_").replace("\\", "_").replace(":", "_").replace(".", "_").replace("@", "_")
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
