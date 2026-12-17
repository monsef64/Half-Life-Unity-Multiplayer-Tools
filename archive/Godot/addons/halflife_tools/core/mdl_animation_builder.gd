@tool
class_name MdlAnimationBuilder
extends RefCounted

## Builds Godot 4 AnimationPlayer + AnimationLibrary + Animation tracks targeting Skeleton3D bones.


static func build_animations(
		root: Node3D,
		skeleton: Skeleton3D,
		data: Dictionary,
		options: Dictionary) -> Array[Animation]:
	var clips: Array[Animation] = []
	var sequences: Array = data.get("sequences", [])
	var bones_data: Array = data.get("bones", [])
	if sequences.is_empty() or bones_data.is_empty() or skeleton == null:
		return clips

	var scale: float = options.get("scale", GoldSrcCoordinates.DEFAULT_SCALE)
	if scale <= 0.0:
		scale = GoldSrcCoordinates.DEFAULT_SCALE
	var zero_motion: bool = options.get("zero_motion_bone_movement", true)
	var import_events: bool = options.get("import_animation_events", true)
	var skip_bones: Dictionary = options.get("skip_bone_indices", {})

	var anim_player := AnimationPlayer.new()
	anim_player.name = "AnimationPlayer"
	root.add_child(anim_player)

	var library := AnimationLibrary.new()
	var used_names: Dictionary = {}
	var skel_path := root.get_path_to(skeleton)
	var default_clip_name := ""

	for seq_idx in range(sequences.size()):
		var seq: Dictionary = sequences[seq_idx]
		var bone_frames: Array = seq.get("bone_frames", [])
		var num_frames: int = seq.get("num_frames", 0)
		if bone_frames.is_empty() or num_frames <= 0:
			continue

		var clip_name: String = _make_unique_name(String(seq.get("name", "sequence_%d" % seq_idx)), seq_idx, used_names)
		var anim := Animation.new()
		anim.resource_name = clip_name

		var fps: float = seq.get("fps", 30.0)
		if fps <= 0.0:
			fps = 30.0
		var frame_dur := 1.0 / fps
		var is_looping: bool = seq.get("is_looping", false)
		anim.length = maxf(0.01, float(num_frames - 1) * frame_dur) if num_frames > 1 else frame_dur
		anim.loop_mode = Animation.LOOP_LINEAR if is_looping else Animation.LOOP_NONE

		var desc: Dictionary = seq.get("descriptor", {})
		var num_bones: int = mini(skeleton.get_bone_count(), bone_frames[0].size())
		var motion_bone_idx: int = int(desc.get("motion_bone", -1))
		var strip_motion: bool = zero_motion and motion_bone_idx >= 0 and motion_bone_idx < num_bones
		var motion_bone: int = motion_bone_idx if strip_motion else -1
		var motion_type: int = int(desc.get("motion_type", 0)) if strip_motion else 0

		for b_idx in range(num_bones):
			if skip_bones.has(b_idx):
				continue
			var bone: Dictionary = bones_data[b_idx]
			var bone_val: Array = bone["value"]
			var bone_scale: Array = bone["scale"]
			var bone_name := skeleton.get_bone_name(b_idx)
			var track_path := NodePath("%s:%s" % [String(skel_path), bone_name])

			var strip_x := (b_idx == motion_bone) and ((motion_type & MdlV10Parser.MOTION_X) != 0)
			var strip_y := (b_idx == motion_bone) and ((motion_type & MdlV10Parser.MOTION_Y) != 0)
			var strip_z := (b_idx == motion_bone) and ((motion_type & MdlV10Parser.MOTION_Z) != 0)

			var pos_track := anim.add_track(Animation.TYPE_POSITION_3D)
			anim.track_set_path(pos_track, track_path)
			anim.track_set_interpolation_type(pos_track, Animation.INTERPOLATION_LINEAR)

			var rot_track := anim.add_track(Animation.TYPE_ROTATION_3D)
			anim.track_set_path(rot_track, track_path)
			anim.track_set_interpolation_type(rot_track, Animation.INTERPOLATION_LINEAR)

			var prev_quat := Quaternion.IDENTITY
			for f in range(num_frames):
				var time := float(f) * frame_dur
				var frame: Dictionary = bone_frames[f][b_idx]
				var f_pos: Vector3 = frame["pos"]
				var f_rot: Vector3 = frame["rot"]

				var gx: float = bone_val[0] if strip_x else (bone_val[0] + f_pos.x * bone_scale[0])
				var gy: float = bone_val[1] if strip_y else (bone_val[1] + f_pos.y * bone_scale[1])
				var gz: float = bone_val[2] if strip_z else (bone_val[2] + f_pos.z * bone_scale[2])
				anim.position_track_insert_key(pos_track, time, GoldSrcCoordinates.pos_to_godot(gx, gy, gz, scale))

				var rx: float = bone_val[3] + f_rot.x * bone_scale[3]
				var ry: float = bone_val[4] + f_rot.y * bone_scale[4]
				var rz: float = bone_val[5] + f_rot.z * bone_scale[5]
				var q := GoldSrcCoordinates.rot_to_godot(rx, ry, rz)
				if f > 0 and q.dot(prev_quat) < 0.0:
					q = -q
				prev_quat = q
				anim.rotation_track_insert_key(rot_track, time, q)

		if import_events:
			var events: Array = seq.get("events", [])
			if not events.is_empty():
				var ev_track := anim.add_track(Animation.TYPE_METHOD)
				anim.track_set_path(ev_track, NodePath("."))
				for ev in events:
					var ev_time := clampf(float(ev["frame"]) * frame_dur, 0.0, anim.length)
					anim.track_insert_key(ev_track, ev_time, {
						"method": "_on_mdl_anim_event",
						"args": [int(ev["event_id"]), String(ev["options"])],
					})

		library.add_animation(clip_name, anim)
		clips.append(anim)

		var lower := clip_name.to_lower()
		if default_clip_name.is_empty() or lower == "idle" or lower == "idle1":
			default_clip_name = clip_name

	anim_player.add_animation_library("", library)
	if not default_clip_name.is_empty():
		anim_player.autoplay = default_clip_name

	return clips


static func _make_unique_name(raw_name: String, idx: int, used: Dictionary) -> String:
	var base := raw_name.strip_edges()
	if base.is_empty():
		base = "sequence_%d" % idx
	# Godot Animation names cannot contain '/', ':', '[', ']'
	base = base.replace("/", "_").replace(":", "_").replace("[", "_").replace("]", "_")
	var key := base.to_lower()
	if not used.has(key):
		used[key] = true
		return base
	var suffix := 1
	while used.has(("%s_%d" % [base, suffix]).to_lower()):
		suffix += 1
	var candidate := "%s_%d" % [base, suffix]
	used[candidate.to_lower()] = true
	return candidate
