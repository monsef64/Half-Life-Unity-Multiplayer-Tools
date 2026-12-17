@tool
class_name BspMapBuilder
extends RefCounted

## Converts parsed GoldSrc BSP v30 data into a Godot 4 Node3D hierarchy with
## lightmapped world geometry (optionally split into 3D chunks with ArrayOccluder3D),
## brush entities, point entities with BspEntity metadata, WorldEnvironment skybox,
## LightBrushes, and optional .mdl entity props.

enum FaceCategory {
	SOLID,
	WATER,
	SKY,
	CLIP,
	TRIGGER,
}

const ILLUSIONARY_SOLID := 0
const ILLUSIONARY_TRIGGER := 1
const ILLUSIONARY_NONE := 2

const DEFAULT_ENTITY_MODELS := {
	# Half-Life 1 Weapons
	"weapon_crowbar": ["models/w_crowbar.mdl"],
	"weapon_glock": ["models/w_9mmhandgun.mdl"],
	"weapon_9mmhandgun": ["models/w_9mmhandgun.mdl"],
	"weapon_mp5": ["models/w_9mmAR.mdl"],
	"weapon_9mmar": ["models/w_9mmAR.mdl"],
	"weapon_python": ["models/w_357.mdl"],
	"weapon_357": ["models/w_357.mdl"],
	"weapon_shotgun": ["models/w_shotgun.mdl"],
	"weapon_crossbow": ["models/w_crossbow.mdl"],
	"weapon_rpg": ["models/w_rpg.mdl"],
	"weapon_gauss": ["models/w_gauss.mdl"],
	"weapon_egon": ["models/w_egon.mdl"],
	"weapon_hornetgun": ["models/w_hgun.mdl"],
	"weapon_handgrenade": ["models/w_grenade.mdl"],
	"weapon_satchel": ["models/w_satchel.mdl"],
	"weapon_tripmine": ["models/w_tripmine.mdl", "models/p_tripmine.mdl"],
	"weapon_snark": ["models/w_sqknest.mdl"],
	"weaponbox": ["models/w_weaponbox.mdl"],

	# Half-Life 1 Ammo
	"ammo_glockclip": ["models/w_9mmclip.mdl"],
	"ammo_9mmclip": ["models/w_9mmclip.mdl"],
	"ammo_mp5clip": ["models/w_9mmARclip.mdl"],
	"ammo_9mmar": ["models/w_9mmARclip.mdl"],
	"ammo_9mmbox": ["models/w_chainammo.mdl"],
	"ammo_mp5grenades": ["models/w_ARgrenade.mdl"],
	"ammo_argrenades": ["models/w_ARgrenade.mdl"],
	"ammo_357": ["models/w_357ammobox.mdl"],
	"ammo_buckshot": ["models/w_shotbox.mdl"],
	"ammo_crossbow": ["models/w_crossbow_clip.mdl"],
	"ammo_rpgclip": ["models/w_rpgammo.mdl"],
	"ammo_gaussclip": ["models/w_gaussammo.mdl"],
	"ammo_egonclip": ["models/w_gaussammo.mdl"],

	# Half-Life 1 Items
	"item_healthkit": ["models/w_medkit.mdl"],
	"item_battery": ["models/w_battery.mdl"],
	"item_suit": ["models/w_suit.mdl"],
	"item_antidote": ["models/w_antidote.mdl"],
	"item_security": ["models/w_security.mdl"],
	"item_longjump": ["models/w_longjump.mdl"],

	# Opposing Force Weapons & Ammo
	"weapon_pipewrench": ["models/w_pipe_wrench.mdl"],
	"weapon_knife": ["models/w_knife.mdl"],
	"weapon_eagle": ["models/w_desert_eagle.mdl"],
	"weapon_m249": ["models/w_saw.mdl"],
	"weapon_sniperrifle": ["models/w_m40a1.mdl"],
	"weapon_grapple": ["models/w_bgrap.mdl"],
	"weapon_sporelauncher": ["models/w_spore_launcher.mdl"],
	"weapon_displacer": ["models/w_displacer.mdl"],
	"weapon_shockrifle": ["models/w_shock.mdl"],
	"weapon_penguin": ["models/w_penguin.mdl"],
	"ammo_556": ["models/w_saw_clip.mdl"],
	"ammo_762": ["models/w_m40a1clip.mdl"],
	"ammo_spore": ["models/spore_ammo.mdl"],

	# Xen Props
	"xen_plantlight": ["models/light.mdl"],
	"xen_hair": ["models/hair.mdl"],
	"xen_tree": ["models/tree.mdl"],
	"xen_spore_small": ["models/fungus(small).mdl"],
	"xen_spore_medium": ["models/fungus.mdl"],
	"xen_spore_large": ["models/fungus(large).mdl"],

	# Half-Life 1 NPCs & Monsters
	"monster_scientist": ["models/scientist.mdl"],
	"monster_scientist_dead": ["models/scientist.mdl"],
	"monster_sitting_scientist": ["models/scientist.mdl"],
	"monster_barney": ["models/barney.mdl"],
	"monster_barney_dead": ["models/barney.mdl"],
	"monster_human_grunt": ["models/hgrunt.mdl"],
	"monster_hgrunt_dead": ["models/hgrunt.mdl"],
	"monster_human_assassin": ["models/hassassin.mdl"],
	"monster_headcrab": ["models/headcrab.mdl"],
	"monster_babycrab": ["models/baby_headcrab.mdl"],
	"monster_zombie": ["models/zombie.mdl"],
	"monster_bullchicken": ["models/bullsquid.mdl"],
	"monster_houndeye": ["models/houndeye.mdl"],
	"monster_alien_grunt": ["models/agrunt.mdl"],
	"monster_alien_slave": ["models/islave.mdl"],
	"monster_vortigaunt": ["models/islave.mdl"],
	"monster_alien_controller": ["models/controller.mdl"],
	"monster_gargantua": ["models/garg.mdl"],
	"monster_nihilanth": ["models/nihilanth.mdl"],
	"monster_apache": ["models/apache.mdl"],
	"monster_osprey": ["models/osprey.mdl"],
	"monster_gman": ["models/gman.mdl"],
	"monster_tentacle": ["models/tentacle2.mdl"],
	"monster_barnacle": ["models/barnacle.mdl"],
	"monster_leech": ["models/leech.mdl"],
	"monster_ichthyosaur": ["models/icky.mdl"],
	"monster_bigmomma": ["models/big_mom.mdl"],
	"monster_turret": ["models/turret.mdl"],
	"monster_miniturret": ["models/miniturret.mdl"],
	"monster_sentry": ["models/sentry.mdl"],
	"monster_cockroach": ["models/roach.mdl"],
	"monster_rat": ["models/bigrat.mdl"],
	"monster_snark": ["models/w_squeak.mdl"],
	"monster_satchel": ["models/w_satchel.mdl"],
	"monster_tripmine": ["models/p_tripmine.mdl"],
}

const CS_ARMOURY_MODELS := [
	"models/w_mp5.mdl",
	"models/w_tmp.mdl",
	"models/w_p90.mdl",
	"models/w_mac10.mdl",
	"models/w_ak47.mdl",
	"models/w_sg552.mdl",
	"models/w_m4a1.mdl",
	"models/w_aug.mdl",
	"models/w_scout.mdl",
	"models/w_g3sg1.mdl",
	"models/w_awp.mdl",
	"models/w_m3.mdl",
	"models/w_xm1014.mdl",
	"models/w_m249.mdl",
	"models/w_flashbang.mdl",
	"models/w_hegrenade.mdl",
	"models/w_kevlar.mdl",
	"models/w_assault.mdl",
	"models/w_smokegrenade.mdl",
]


static func default_options() -> Dictionary:
	return {
		"scale": GoldSrcCoordinates.DEFAULT_SCALE,
		"hide_sky_brushes": true,
		"generate_colliders": true,
		"generate_clip_colliders": true,
		"illusionary_collider_mode": ILLUSIONARY_SOLID,
		"split_world_for_occlusion_culling": true,
		"world_chunk_size": 16.0,
		"generate_occluders_for_occlusion_culling": false,
		"import_lightmaps": true,
		"lightmap_atlas_size": 2048,
		"lightmap_overbright": 2.0,
		"dynamic_light_weight": 0.25,
		"texture_filter_mode": 0, # 0=Bilinear, 1=Point
		"import_skybox": true,
		"apply_skybox_to_world_environment": true,
		"import_entities": true,
		"include_bsp_entity_script": false,
		"create_lights_for_light_entities": false,
		"create_lights_for_light_brushes": true,
		"light_brush_intensity": 1.0,
		"import_entity_models": true,
		"import_entity_model_animations": false,
	}


static func build(data: Dictionary, options: Dictionary = {}, resolver: Dictionary = {}) -> Dictionary:
	if data.is_empty():
		return {}

	var opts := default_options()
	for k in options.keys():
		opts[k] = options[k]

	var scale: float = opts["scale"]
	if scale <= 0.0:
		scale = GoldSrcCoordinates.DEFAULT_SCALE

	var map_name := String(data.get("map_name", "HalfLifeMap")).strip_edges()
	if map_name.is_empty():
		map_name = "HalfLifeMap"

	var root := Node3D.new()
	root.name = map_name

	_mark_render_mode_alpha_textures(data)
	var diffuse_textures := BspMaterialFactory.build_diffuse_textures(data, opts)
	var lm_result := BspLightmapAtlasBuilder.build(data, opts)
	var lightmap_atlases: Array = lm_result["atlases"]
	var face_lightmaps: Array = lm_result["face_entries"]

	var all_textures: Array = []
	for dt in diffuse_textures:
		if dt != null:
			all_textures.append(dt)

	var all_materials: Array = []
	var used_mat_names: Dictionary = {}
	var material_cache: Dictionary = {}
	var all_meshes: Array = []
	var all_clips: Array = []

	var get_material := func(key: String, tex_idx: int, atlas_idx: int, alpha_byte: int) -> Material:
		if material_cache.has(key):
			return material_cache[key]
		var textures_arr: Array = data.get("textures", [])
		var bsp_tex: Dictionary = textures_arr[tex_idx] if tex_idx >= 0 and tex_idx < textures_arr.size() else {}
		var diff_tex: ImageTexture = diffuse_textures[tex_idx] if tex_idx >= 0 and tex_idx < diffuse_textures.size() else null
		var lm_atlas: ImageTexture = lightmap_atlases[atlas_idx] if atlas_idx >= 0 and atlas_idx < lightmap_atlases.size() else null
		var mat := BspMaterialFactory.create_surface_material(
			bsp_tex,
			diff_tex,
			lm_atlas,
			tex_idx,
			atlas_idx,
			opts,
			used_mat_names,
			float(alpha_byte) / 255.0
		)
		material_cache[key] = mat
		all_materials.append(mat)
		return mat

	var models: Array = data.get("models", [])
	var world_chunk_count := 0
	if not models.is_empty():
		world_chunk_count = _build_model_geometry(
			root,
			"WorldGeometry",
			data,
			models[0],
			face_lightmaps,
			opts,
			scale,
			false,
			opts["generate_colliders"],
			false,
			opts["split_world_for_occlusion_culling"],
			true,
			255,
			get_material,
			all_meshes
		)

	var entities: Array = data.get("entities", [])
	var worldspawn := _find_worldspawn(entities)
	var include_ent_script := bool(opts.get("include_bsp_entity_script", false))
	if include_ent_script and not worldspawn.is_empty():
		_attach_entity_metadata(root, worldspawn)

	var skybox_material: ShaderMaterial = null
	var resolve_sky: Callable = resolver.get("resolve_sky_face", Callable())
	if opts["import_skybox"] and resolve_sky.is_valid():
		var sky_name := BspEntityParser.ent_get_string(worldspawn, "skyname", "desert") if not worldspawn.is_empty() else "desert"
		if sky_name.strip_edges().is_empty():
			sky_name = "desert"
		skybox_material = BspMaterialFactory.create_skybox_material(sky_name, resolve_sky, all_textures)
		if skybox_material != null and opts["apply_skybox_to_world_environment"]:
			var world_env := WorldEnvironment.new()
			world_env.name = "WorldEnvironment"
			var env := Environment.new()
			env.background_mode = Environment.BG_SKY
			var sky := Sky.new()
			sky.sky_material = skybox_material
			env.sky = sky
			env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
			world_env.environment = env
			root.add_child(world_env)

	var target_name_lookup := _build_target_name_lookup(entities)
	var entity_count := 0
	var loaded_mdl_count := 0
	var missing_entity_models: Dictionary = {}
	var resolve_model: Callable = resolver.get("resolve_model_file", Callable())

	if opts["import_entities"] and not entities.is_empty():
		var brush_root: Node3D = null
		var point_root: Node3D = null
		var category_folders: Dictionary = {}
		var mdl_template_cache: Dictionary = {}

		for e in range(entities.size()):
			var ent: Dictionary = entities[e]
			var cls_raw := String(ent.get("classname", ""))
			if cls_raw.to_lower() == "worldspawn":
				continue

			entity_count += 1
			var cls_name := cls_raw.strip_edges()
			if cls_name.is_empty():
				cls_name = "unknown_entity"
			var cls_lower := cls_name.to_lower()
			var model_val := BspEntityParser.ent_get_string(ent, "model", "")

			var is_brush_model := false
			var model_idx := -1
			if model_val.begins_with("*"):
				var idx_str := model_val.substr(1)
				if idx_str.is_valid_int():
					model_idx = idx_str.to_int()
					if model_idx > 0 and model_idx < models.size():
						is_brush_model = true

			if is_brush_model:
				if brush_root == null:
					brush_root = Node3D.new()
					brush_root.name = "BrushEntities"
					root.add_child(brush_root)

				var bsp_model: Dictionary = models[model_idx]
				var is_trigger := cls_lower.begins_with("trigger_")
				var is_illusionary := cls_lower == "func_illusionary"
				var is_ladder := cls_lower == "func_ladder"
				var ill_mode: int = opts["illusionary_collider_mode"]
				var ill_solid := is_illusionary and ill_mode == ILLUSIONARY_SOLID
				var ill_trigger := is_illusionary and ill_mode == ILLUSIONARY_TRIGGER
				var is_trig_ent := is_trigger or is_ladder or ill_trigger
				var is_solid_col: bool = opts["generate_colliders"] and (not is_trigger) and (not is_ladder) and ((not is_illusionary) or ill_solid)

				var ent_node: Node3D
				if is_trig_ent:
					ent_node = Area3D.new()
				elif is_solid_col:
					ent_node = StaticBody3D.new()
				else:
					ent_node = Node3D.new()

				ent_node.name = "%s_%d" % [cls_name, e]
				brush_root.add_child(ent_node)

				var gs_origin := _resolve_brush_entity_origin(ent, cls_lower, bsp_model, target_name_lookup)
				ent_node.position = GoldSrcCoordinates.vec_to_godot(gs_origin, scale)
				ent_node.basis = Basis.IDENTITY
				if include_ent_script:
					_attach_entity_metadata(ent_node, ent)

				var render_mode := BspEntityParser.ent_get_int(ent, "rendermode", 0)
				var render_amt := BspEntityParser.ent_get_int(ent, "renderamt", 255)
				var alpha_byte := render_amt if (render_mode == 2 and render_amt > 0 and render_amt < 255) else 255

				_build_model_geometry(
					ent_node,
					"",
					data,
					bsp_model,
					face_lightmaps,
					opts,
					scale,
					is_trig_ent,
					is_solid_col,
					is_trigger or is_ladder,
					false,
					false,
					alpha_byte,
					get_material,
					all_meshes
				)
			else:
				if point_root == null:
					point_root = Node3D.new()
					point_root.name = "Entities"
					root.add_child(point_root)

				var cat_folder: Node3D
				if category_folders.has(cls_lower):
					cat_folder = category_folders[cls_lower]
				else:
					cat_folder = Node3D.new()
					cat_folder.name = cls_name
					point_root.add_child(cat_folder)
					category_folders[cls_lower] = cat_folder

				var tgt_name := BspEntityParser.ent_get_string(ent, "targetname", "")
				var ent_obj_name := ("%s_%s_%d" % [cls_name, tgt_name, e]) if not tgt_name.strip_edges().is_empty() else ("%s_%d" % [cls_name, e])

				var ent_node := Node3D.new()
				ent_node.name = ent_obj_name
				cat_folder.add_child(ent_node)

				var o_res := BspEntityParser.ent_try_get_vec3(ent, "origin")
				if o_res["ok"]:
					ent_node.position = GoldSrcCoordinates.vec_to_godot(o_res["value"], scale)
				ent_node.basis = _entity_angles_to_basis(ent)
				if include_ent_script:
					_attach_entity_metadata(ent_node, ent)

				if opts["create_lights_for_light_entities"] and cls_lower.begins_with("light"):
					_attach_godot_light(ent_node, ent, cls_lower)

				if opts["import_entity_models"] and resolve_model.is_valid():
					var candidates := _resolve_candidate_entity_model_paths(ent, cls_lower, model_val)
					if not candidates.is_empty():
						var mdl_disk_path := ""
						for cand in candidates:
							mdl_disk_path = String(resolve_model.call(cand))
							if not mdl_disk_path.is_empty():
								break
						if not mdl_disk_path.is_empty():
							var is_static_pickup := _is_static_pickup_class(cls_lower)
							var import_anims: bool = opts["import_entity_model_animations"] and not is_static_pickup
							if _attach_entity_mdl_visual(
								ent_node,
								mdl_disk_path,
								scale,
								is_static_pickup,
								import_anims,
								mdl_template_cache,
								all_textures,
								all_materials,
								all_meshes,
								all_clips
							):
								loaded_mdl_count += 1
						else:
							missing_entity_models[candidates[0]] = true

		for tpl in mdl_template_cache.values():
			if tpl is Node:
				(tpl as Node).free()

	var light_brush_count := 0
	if opts["create_lights_for_light_brushes"]:
		var resolve_rad: Callable = resolver.get("resolve_rad_files", Callable())
		light_brush_count = BspLightBrushBuilder.build(root, data, opts, scale, resolve_rad, target_name_lookup)

	return {
		"root": root,
		"skybox_material": skybox_material,
		"textures": all_textures,
		"lightmap_atlases": lightmap_atlases,
		"materials": all_materials,
		"meshes": all_meshes,
		"clips": all_clips,
		"world_chunk_count": world_chunk_count,
		"imported_entity_count": entity_count,
		"loaded_entity_model_count": loaded_mdl_count,
		"created_light_brush_count": light_brush_count,
		"missing_entity_models": missing_entity_models.keys(),
	}


static func _mark_render_mode_alpha_textures(data: Dictionary) -> void:
	var entities: Array = data.get("entities", [])
	var models: Array = data.get("models", [])
	var faces: Array = data.get("faces", [])
	var tex_infos: Array = data.get("tex_infos", [])
	var textures: Array = data.get("textures", [])
	if entities.is_empty() or models.is_empty() or faces.is_empty() or tex_infos.is_empty() or textures.is_empty():
		return

	for ent in entities:
		if BspEntityParser.ent_get_int(ent, "rendermode", 0) != 4:
			continue
		var model_val := BspEntityParser.ent_get_string(ent, "model", "")
		if not model_val.begins_with("*"):
			continue
		var idx_str := model_val.substr(1)
		if not idx_str.is_valid_int():
			continue
		var m_idx := idx_str.to_int()
		if m_idx <= 0 or m_idx >= models.size():
			continue

		var model: Dictionary = models[m_idx]
		var end_face := mini(faces.size(), int(model["first_face"]) + int(model["num_faces"]))
		for f in range(int(model["first_face"]), end_face):
			var face: Dictionary = faces[f]
			var ti_idx: int = face["tex_info_index"]
			if ti_idx < 0 or ti_idx >= tex_infos.size():
				continue
			var tex_idx: int = tex_infos[ti_idx]["miptex_index"]
			if tex_idx < 0 or tex_idx >= textures.size():
				continue
			var tex: Dictionary = textures[tex_idx]
			if not tex.is_empty() and not tex["is_masked"] and not tex["is_water"] and not tex["is_sky"] and not tex["is_tool"]:
				if BspMaterialFactory.is_palette_255_chroma_key_blue(tex["palette_rgb"]):
					tex["is_masked"] = true


static func _build_model_geometry(
		parent: Node3D,
		child_name_override: String,
		data: Dictionary,
		model: Dictionary,
		face_lightmaps: Array,
		options: Dictionary,
		scale: float,
		is_trigger_entity: bool,
		is_solid_collider: bool,
		is_invisible_brush: bool,
		split_for_occlusion: bool,
		create_world_static_body: bool,
		entity_alpha_byte: int,
		get_material: Callable,
		built_meshes: Array) -> int:
	var num_faces: int = model.get("num_faces", 0)
	if num_faces <= 0:
		return 0

	var faces: Array = data["faces"]
	var tex_infos: Array = data["tex_infos"]
	var textures: Array = data["textures"]

	var solid_buckets: Dictionary = {}
	var water_buckets: Dictionary = {}
	var clip_faces: Array[int] = []
	var trigger_faces: Array[int] = []
	var sky_faces: Array[int] = []

	var first_face: int = model["first_face"]
	var end_face := mini(faces.size(), first_face + num_faces)
	for f in range(first_face, end_face):
		var face: Dictionary = faces[f]
		if face["num_edges"] < 3 or face["tex_info_index"] < 0 or face["tex_info_index"] >= tex_infos.size():
			continue
		var tex_info: Dictionary = tex_infos[face["tex_info_index"]]
		var tex_idx: int = tex_info["miptex_index"]
		var bsp_tex: Dictionary = textures[tex_idx] if tex_idx >= 0 and tex_idx < textures.size() else {}

		var category := _classify_face(bsp_tex, is_invisible_brush)
		if category == FaceCategory.CLIP:
			clip_faces.append(f)
			continue
		if category == FaceCategory.TRIGGER:
			trigger_faces.append(f)
			continue
		if category == FaceCategory.SKY and options["hide_sky_brushes"]:
			sky_faces.append(f)
			continue

		var atlas_idx := -1
		if f < face_lightmaps.size() and face_lightmaps[f] is Dictionary and face_lightmaps[f].get("has_lightmap", false):
			atlas_idx = face_lightmaps[f]["atlas_index"]

		var key := "%d|%d|%d|%d" % [tex_idx, atlas_idx, category, entity_alpha_byte]
		var target_dict := water_buckets if category == FaceCategory.WATER else solid_buckets
		if not target_dict.has(key):
			target_dict[key] = {
				"tex_idx": tex_idx,
				"atlas_idx": atlas_idx,
				"category": category,
				"alpha_byte": entity_alpha_byte,
				"faces": [],
			}
		target_dict[key]["faces"].append(f)

	var built_chunk_count := 0
	var make_occluders: bool = options.get("generate_occluders_for_occlusion_culling", false)

	if not solid_buckets.is_empty():
		if split_for_occlusion:
			var chunk_size := maxf(2.0, float(options.get("world_chunk_size", 16.0)))
			var chunked := _partition_buckets_into_chunks(data, solid_buckets, scale, chunk_size)
			var root_name := child_name_override if not child_name_override.is_empty() else "WorldGeometry"
			var chunks_root := Node3D.new()
			chunks_root.name = root_name
			parent.add_child(chunks_root)

			var coords: Array = chunked.keys()
			coords.sort_custom(func(a: Vector3i, b: Vector3i) -> bool:
				if a.x != b.x: return a.x < b.x
				if a.y != b.y: return a.y < b.y
				return a.z < b.z
			)

			for coord in coords:
				var chunk_buckets: Dictionary = chunked[coord]
				var chunk_name := "Chunk_%d_%d_%d" % [coord.x, coord.y, coord.z]
				var chunk_node: Node3D
				if is_solid_collider and create_world_static_body:
					chunk_node = StaticBody3D.new()
				else:
					chunk_node = Node3D.new()
				chunk_node.name = chunk_name
				chunks_root.add_child(chunk_node)

				var mesh_res := _build_mesh_from_buckets(
					"%s_%s" % [root_name, chunk_name],
					data,
					face_lightmaps,
					chunk_buckets,
					scale,
					get_material
				)
				var chunk_mesh: ArrayMesh = mesh_res["mesh"]
				if chunk_mesh != null:
					var mi := MeshInstance3D.new()
					mi.name = "Mesh"
					mi.mesh = chunk_mesh
					chunk_node.add_child(mi)

					if is_solid_collider:
						var col := CollisionShape3D.new()
						col.name = "CollisionShape3D"
						col.shape = chunk_mesh.create_trimesh_shape()
						chunk_node.add_child(col)

					if make_occluders and not mesh_res["occ_verts"].is_empty():
						var occ_res := ArrayOccluder3D.new()
						occ_res.set_arrays(mesh_res["occ_verts"], mesh_res["occ_indices"])
						var occ_inst := OccluderInstance3D.new()
						occ_inst.name = "Occluder"
						occ_inst.occluder = occ_res
						chunk_node.add_child(occ_inst)

					built_meshes.append(chunk_mesh)
					built_chunk_count += 1
		else:
			var target_node: Node3D
			if not child_name_override.is_empty():
				target_node = StaticBody3D.new() if (is_solid_collider and create_world_static_body) else Node3D.new()
				target_node.name = child_name_override
				parent.add_child(target_node)
			else:
				target_node = parent

			var mesh_res := _build_mesh_from_buckets(
				child_name_override if not child_name_override.is_empty() else parent.name,
				data,
				face_lightmaps,
				solid_buckets,
				scale,
				get_material
			)
			var solid_mesh: ArrayMesh = mesh_res["mesh"]
			if solid_mesh != null:
				var mi := MeshInstance3D.new()
				mi.name = "Mesh"
				mi.mesh = solid_mesh
				target_node.add_child(mi)

				if is_solid_collider:
					var col := CollisionShape3D.new()
					col.name = "CollisionShape3D"
					col.shape = solid_mesh.create_trimesh_shape()
					target_node.add_child(col)

				if create_world_static_body and make_occluders and not mesh_res["occ_verts"].is_empty():
					var occ_res := ArrayOccluder3D.new()
					occ_res.set_arrays(mesh_res["occ_verts"], mesh_res["occ_indices"])
					var occ_inst := OccluderInstance3D.new()
					occ_inst.name = "Occluder"
					occ_inst.occluder = occ_res
					target_node.add_child(occ_inst)

				built_meshes.append(solid_mesh)
				built_chunk_count = 1

	if not water_buckets.is_empty():
		if split_for_occlusion:
			var chunk_size := maxf(2.0, float(options.get("world_chunk_size", 16.0)))
			var chunked_water := _partition_buckets_into_chunks(data, water_buckets, scale, chunk_size)
			var water_root := Node3D.new()
			water_root.name = "Water"
			parent.add_child(water_root)

			var coords: Array = chunked_water.keys()
			coords.sort_custom(func(a: Vector3i, b: Vector3i) -> bool:
				if a.x != b.x: return a.x < b.x
				if a.y != b.y: return a.y < b.y
				return a.z < b.z
			)
			for coord in coords:
				var chunk_buckets: Dictionary = chunked_water[coord]
				var chunk_name := "Water_%d_%d_%d" % [coord.x, coord.y, coord.z]
				var mesh_res := _build_mesh_from_buckets(
					"%s_%s" % [parent.name, chunk_name],
					data,
					face_lightmaps,
					chunk_buckets,
					scale,
					get_material
				)
				var w_mesh: ArrayMesh = mesh_res["mesh"]
				if w_mesh != null:
					var mi := MeshInstance3D.new()
					mi.name = chunk_name
					mi.mesh = w_mesh
					water_root.add_child(mi)
					built_meshes.append(w_mesh)
		else:
			var mesh_res := _build_mesh_from_buckets(
				"%s_Water" % parent.name,
				data,
				face_lightmaps,
				water_buckets,
				scale,
				get_material
			)
			var w_mesh: ArrayMesh = mesh_res["mesh"]
			if w_mesh != null:
				var mi := MeshInstance3D.new()
				mi.name = "Water"
				mi.mesh = w_mesh
				parent.add_child(mi)
				built_meshes.append(w_mesh)

	if not trigger_faces.is_empty() or is_trigger_entity:
		var col_faces := trigger_faces if not trigger_faces.is_empty() else _collect_all_model_faces(data, model)
		if not col_faces.is_empty():
			var trig_data := _build_collision_faces(data, col_faces, scale)
			var tri_verts: PackedVector3Array = trig_data["tri_verts"]
			var tri_count: int = tri_verts.size() / 3
			if tri_count > 0:
				var col := CollisionShape3D.new()
				col.name = "TriggerShape"
				if tri_count <= 255:
					var convex := ConvexPolygonShape3D.new()
					convex.points = tri_verts
					col.shape = convex
				else:
					var aabb := _compute_aabb(tri_verts)
					var box := BoxShape3D.new()
					box.size = aabb.size
					col.shape = box
					col.position = aabb.get_center()
				parent.add_child(col)

	if options["generate_clip_colliders"] and not clip_faces.is_empty():
		var clip_data := _build_collision_faces(data, clip_faces, scale)
		var tri_verts: PackedVector3Array = clip_data["tri_verts"]
		if not tri_verts.is_empty():
			var clip_body := StaticBody3D.new()
			clip_body.name = "PlayerClip"
			parent.add_child(clip_body)
			var col := CollisionShape3D.new()
			col.name = "CollisionShape3D"
			var concave := ConcavePolygonShape3D.new()
			concave.set_faces(tri_verts)
			col.shape = concave
			clip_body.add_child(col)

	if options["generate_colliders"] and options["hide_sky_brushes"] and not sky_faces.is_empty():
		var sky_data := _build_collision_faces(data, sky_faces, scale)
		var tri_verts: PackedVector3Array = sky_data["tri_verts"]
		if not tri_verts.is_empty():
			var sky_body := StaticBody3D.new()
			sky_body.name = "SkyCollider"
			parent.add_child(sky_body)
			var col := CollisionShape3D.new()
			col.name = "CollisionShape3D"
			var concave := ConcavePolygonShape3D.new()
			concave.set_faces(tri_verts)
			col.shape = concave
			sky_body.add_child(col)

	return built_chunk_count


static func _partition_buckets_into_chunks(data: Dictionary, source_buckets: Dictionary, scale: float, chunk_size: float) -> Dictionary:
	var chunked: Dictionary = {}
	var inv_chunk := 1.0 / maxf(0.1, chunk_size)
	var faces: Array = data["faces"]

	for key in source_buckets.keys():
		var bucket: Dictionary = source_buckets[key]
		var face_list: Array = bucket["faces"]
		for f_idx in face_list:
			var center := _compute_face_center_godot(data, faces[f_idx], scale)
			var coord := Vector3i(
				floori(center.x * inv_chunk),
				floori(center.y * inv_chunk),
				floori(center.z * inv_chunk)
			)
			if not chunked.has(coord):
				chunked[coord] = {}
			var chunk_dict: Dictionary = chunked[coord]
			if not chunk_dict.has(key):
				chunk_dict[key] = {
					"tex_idx": bucket["tex_idx"],
					"atlas_idx": bucket["atlas_idx"],
					"category": bucket["category"],
					"alpha_byte": bucket["alpha_byte"],
					"faces": [],
				}
			chunk_dict[key]["faces"].append(f_idx)

	return chunked


static func _compute_face_center_godot(data: Dictionary, face: Dictionary, scale: float) -> Vector3:
	var num_edges: int = face.get("num_edges", 0)
	if num_edges <= 0:
		return Vector3.ZERO
	var surf_edges: PackedInt32Array = data["surf_edges"]
	var edges: PackedInt32Array = data["edges"]
	var vertices: PackedVector3Array = data["vertices"]

	var sum := Vector3.ZERO
	var count := 0
	for i in range(num_edges):
		var se_idx: int = face["first_edge"] + i
		if se_idx < 0 or se_idx >= surf_edges.size():
			continue
		var se := surf_edges[se_idx]
		var edge_idx := se if se >= 0 else -se
		var v_idx := edges[edge_idx * 2] if se >= 0 else edges[edge_idx * 2 + 1]
		if v_idx < 0 or v_idx >= vertices.size():
			continue
		sum += GoldSrcCoordinates.vec_to_godot(vertices[v_idx], scale)
		count += 1
	return (sum / float(count)) if count > 0 else Vector3.ZERO


static func _classify_face(tex: Dictionary, force_trigger: bool) -> int:
	if force_trigger:
		return FaceCategory.TRIGGER
	if tex.is_empty():
		return FaceCategory.SOLID
	if tex["is_sky"]:
		return FaceCategory.SKY
	if String(tex["name"]).to_lower() == "aaatrigger":
		return FaceCategory.TRIGGER
	if tex["is_tool"]:
		return FaceCategory.CLIP
	if tex["is_water"]:
		return FaceCategory.WATER
	return FaceCategory.SOLID


static func _build_mesh_from_buckets(
		mesh_name: String,
		data: Dictionary,
		face_lightmaps: Array,
		buckets: Dictionary,
		scale: float,
		get_material: Callable) -> Dictionary:
	var array_mesh := ArrayMesh.new()
	array_mesh.resource_name = mesh_name

	var faces: Array = data["faces"]
	var tex_infos: Array = data["tex_infos"]
	var textures: Array = data["textures"]
	var planes: Array = data["planes"]
	var surf_edges: PackedInt32Array = data["surf_edges"]
	var edges: PackedInt32Array = data["edges"]
	var vertices_gs: PackedVector3Array = data["vertices"]

	var occ_verts := PackedVector3Array()
	var occ_indices := PackedInt32Array()

	for key in buckets.keys():
		var bucket: Dictionary = buckets[key]
		var face_list: Array = bucket["faces"]
		var tex_idx: int = bucket["tex_idx"]
		var atlas_idx: int = bucket["atlas_idx"]
		var alpha_byte: int = bucket["alpha_byte"]
		var cat: int = bucket["category"]

		var bsp_tex: Dictionary = textures[tex_idx] if tex_idx >= 0 and tex_idx < textures.size() else {}
		var is_opaque_occluder: bool = (alpha_byte == 255) and (cat == FaceCategory.SOLID) and (bsp_tex.is_empty() or not bool(bsp_tex.get("is_masked", false)))

		var verts := PackedVector3Array()
		var norms := PackedVector3Array()
		var uv0s := PackedVector2Array()
		var uv2s := PackedVector2Array()
		var indices := PackedInt32Array()

		for f_idx in face_list:
			var face: Dictionary = faces[f_idx]
			var tex_info: Dictionary = tex_infos[face["tex_info_index"]]

			var tex_w := 64.0
			var tex_h := 64.0
			if not bsp_tex.is_empty():
				tex_w = maxf(1.0, float(bsp_tex["width"]))
				tex_h = maxf(1.0, float(bsp_tex["height"]))

			var gs_normal := Vector3.UP
			var p_num: int = face["plane_num"]
			if p_num >= 0 and p_num < planes.size():
				gs_normal = planes[p_num]["normal"]
				if face["side"] != 0:
					gs_normal = -gs_normal
			var godot_normal := GoldSrcCoordinates.vec_dir_to_godot(gs_normal).normalized()

			var lm_entry: Dictionary = face_lightmaps[f_idx] if (f_idx < face_lightmaps.size() and face_lightmaps[f_idx] is Dictionary) else {}
			var has_lm: bool = lm_entry.get("has_lightmap", false)

			var poly_count: int = face["num_edges"]
			var base_v := verts.size()

			for i in range(poly_count):
				var se := surf_edges[face["first_edge"] + i]
				var edge_idx := se if se >= 0 else -se
				var v_idx := edges[edge_idx * 2] if se >= 0 else edges[edge_idx * 2 + 1]
				var gs_pos := vertices_gs[v_idx]

				verts.append(GoldSrcCoordinates.vec_to_godot(gs_pos, scale))
				norms.append(godot_normal)

				var s := gs_pos.dot(tex_info["s_axis"]) + float(tex_info["s_offset"])
				var t := gs_pos.dot(tex_info["t_axis"]) + float(tex_info["t_offset"])
				uv0s.append(Vector2(s / tex_w, t / tex_h))

				if has_lm:
					var lm_s := (s / 16.0) - float(lm_entry["bmin_s"]) + 0.5
					var lm_t := (t / 16.0) - float(lm_entry["bmin_t"]) + 0.5
					uv2s.append(Vector2(
						(float(lm_entry["atlas_x"]) + lm_s) / float(lm_entry["atlas_width"]),
						(float(lm_entry["atlas_y"]) + lm_t) / float(lm_entry["atlas_height"])
					))
				else:
					uv2s.append(Vector2.ZERO)

			# Fan triangulate convex BSP polygon with Godot 4 CW front-face winding (cross.dot(normal) <= 0)
			for i in range(1, poly_count - 1):
				var i0 := base_v
				var i1 := base_v + i
				var i2 := base_v + i + 1
				var cross := (verts[i1] - verts[i0]).cross(verts[i2] - verts[i0])
				if cross.dot(godot_normal) <= 0.0:
					indices.append(i0)
					indices.append(i1)
					indices.append(i2)
				else:
					indices.append(i0)
					indices.append(i2)
					indices.append(i1)

		if indices.is_empty():
			continue

		if is_opaque_occluder:
			var occ_base := occ_verts.size()
			occ_verts.append_array(verts)
			for idx in indices:
				occ_indices.append(occ_base + idx)

		var arrays := []
		arrays.resize(Mesh.ARRAY_MAX)
		arrays[Mesh.ARRAY_VERTEX] = verts
		arrays[Mesh.ARRAY_NORMAL] = norms
		arrays[Mesh.ARRAY_TEX_UV] = uv0s
		arrays[Mesh.ARRAY_TEX_UV2] = uv2s
		arrays[Mesh.ARRAY_INDEX] = indices

		var surf_idx := array_mesh.get_surface_count()
		array_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
		var mat: Material = get_material.call(key, tex_idx, atlas_idx, alpha_byte)
		if mat != null:
			array_mesh.surface_set_material(surf_idx, mat)

	return {
		"mesh": array_mesh if array_mesh.get_surface_count() > 0 else null,
		"occ_verts": occ_verts,
		"occ_indices": occ_indices,
	}


static func _build_collision_faces(data: Dictionary, face_indices: Array[int], scale: float) -> Dictionary:
	var tri_verts := PackedVector3Array()
	var faces: Array = data["faces"]
	var planes: Array = data["planes"]
	var surf_edges: PackedInt32Array = data["surf_edges"]
	var edges: PackedInt32Array = data["edges"]
	var vertices_gs: PackedVector3Array = data["vertices"]

	for f_idx in face_indices:
		var face: Dictionary = faces[f_idx]
		if face["num_edges"] < 3:
			continue

		var gs_normal := Vector3.UP
		var p_num: int = face["plane_num"]
		if p_num >= 0 and p_num < planes.size():
			gs_normal = planes[p_num]["normal"]
			if face["side"] != 0:
				gs_normal = -gs_normal
		var godot_normal := GoldSrcCoordinates.vec_dir_to_godot(gs_normal).normalized()

		var poly := PackedVector3Array()
		poly.resize(face["num_edges"])
		for i in range(face["num_edges"]):
			var se := surf_edges[face["first_edge"] + i]
			var edge_idx := se if se >= 0 else -se
			var v_idx := edges[edge_idx * 2] if se >= 0 else edges[edge_idx * 2 + 1]
			poly[i] = GoldSrcCoordinates.vec_to_godot(vertices_gs[v_idx], scale)

		for i in range(1, poly.size() - 1):
			var p0 := poly[0]
			var p1 := poly[i]
			var p2 := poly[i + 1]
			if (p1 - p0).cross(p2 - p0).dot(godot_normal) <= 0.0:
				tri_verts.append(p0)
				tri_verts.append(p1)
				tri_verts.append(p2)
			else:
				tri_verts.append(p0)
				tri_verts.append(p2)
				tri_verts.append(p1)

	return {"tri_verts": tri_verts}


static func _collect_all_model_faces(data: Dictionary, model: Dictionary) -> Array[int]:
	var faces: Array = data["faces"]
	var end_face := mini(faces.size(), int(model["first_face"]) + int(model["num_faces"]))
	var res: Array[int] = []
	for f in range(int(model["first_face"]), end_face):
		if faces[f]["num_edges"] >= 3:
			res.append(f)
	return res


static func _compute_aabb(pts: PackedVector3Array) -> AABB:
	if pts.is_empty():
		return AABB()
	var min_v := pts[0]
	var max_v := pts[0]
	for p in pts:
		min_v = min_v.min(p)
		max_v = max_v.max(p)
	return AABB(min_v, max_v - min_v)


static func _find_worldspawn(entities: Array) -> Dictionary:
	for ent in entities:
		if String(ent.get("classname", "")).to_lower() == "worldspawn":
			return ent
	return {}


static func _attach_entity_metadata(node: Node3D, ent: Dictionary) -> void:
	var target_node: Node3D = node
	if node.get_class() != "Node3D":
		target_node = Node3D.new()
		target_node.name = "BspEntity"
		node.add_child(target_node)
	target_node.set_script(BspEntity)
	target_node.set("bsp_class_name", String(ent.get("classname", "")))
	target_node.set("target_name", BspEntityParser.ent_get_string(ent, "targetname", ""))
	target_node.set("target", BspEntityParser.ent_get_string(ent, "target", ""))
	target_node.set("model", BspEntityParser.ent_get_string(ent, "model", ""))
	target_node.set("spawn_flags", BspEntityParser.ent_get_int(ent, "spawnflags", 0))
	var o_res := BspEntityParser.ent_try_get_vec3(ent, "origin")
	if o_res["ok"]:
		target_node.set("goldsrc_origin", o_res["value"])
	var a_res := BspEntityParser.ent_try_get_vec3(ent, "angles")
	if a_res["ok"]:
		target_node.set("goldsrc_angles", a_res["value"])
	else:
		target_node.set("goldsrc_angles", Vector3(0.0, BspEntityParser.ent_get_float(ent, "angle", 0.0), 0.0))
	target_node.set("properties", ent.get("properties", {}).duplicate())


static func _attach_godot_light(parent: Node3D, ent: Dictionary, cls_lower: String) -> void:
	var light: Light3D
	if cls_lower == "light_environment":
		light = DirectionalLight3D.new()
	elif cls_lower == "light_spot":
		light = SpotLight3D.new()
	else:
		light = OmniLight3D.new()
	light.name = "Light"

	var raw := BspEntityParser.ent_get_string(ent, "_light", "").strip_edges().replace("\t", " ")
	if not raw.is_empty():
		var parts := raw.split(" ", false)
		if parts.size() >= 3 and parts[0].is_valid_float() and parts[1].is_valid_float() and parts[2].is_valid_float():
			light.light_color = Color(parts[0].to_float() / 255.0, parts[1].to_float() / 255.0, parts[2].to_float() / 255.0, 1.0)
			if parts.size() >= 4 and parts[3].is_valid_float():
				var intensity := parts[3].to_float()
				light.light_energy = clampf(intensity / 200.0, 0.2, 4.0)
				if light is OmniLight3D:
					(light as OmniLight3D).omni_range = clampf(intensity * 0.05, 3.0, 30.0)
				elif light is SpotLight3D:
					(light as SpotLight3D).spot_range = clampf(intensity * 0.05, 3.0, 30.0)
	parent.add_child(light)


static func _build_target_name_lookup(entities: Array) -> Dictionary:
	var lookup: Dictionary = {}
	for ent in entities:
		var tn := BspEntityParser.ent_get_string(ent, "targetname", "").strip_edges()
		if not tn.is_empty() and not lookup.has(tn.to_lower()):
			lookup[tn.to_lower()] = ent
	return lookup


static func _resolve_brush_entity_origin(ent: Dictionary, cls_lower: String, bsp_model: Dictionary, target_name_lookup: Dictionary) -> Vector3:
	var o_res := BspEntityParser.ent_try_get_vec3(ent, "origin")
	var gs_origin: Vector3 = o_res["value"] if o_res["ok"] else bsp_model.get("origin", Vector3.ZERO)

	if cls_lower == "func_train":
		var tgt := BspEntityParser.ent_get_string(ent, "target", "").to_lower()
		if not tgt.is_empty() and target_name_lookup.has(tgt):
			var tgt_o := BspEntityParser.ent_try_get_vec3(target_name_lookup[tgt], "origin")
			if tgt_o["ok"]:
				var model_center: Vector3 = (bsp_model["mins"] + bsp_model["maxs"]) * 0.5
				gs_origin = tgt_o["value"] - model_center
	elif cls_lower == "func_tracktrain":
		var tgt := BspEntityParser.ent_get_string(ent, "target", "").to_lower()
		if not tgt.is_empty() and target_name_lookup.has(tgt):
			var tgt_o := BspEntityParser.ent_try_get_vec3(target_name_lookup[tgt], "origin")
			if tgt_o["ok"]:
				var height := BspEntityParser.ent_get_float(ent, "height", 0.0)
				gs_origin = tgt_o["value"] + Vector3(0.0, 0.0, height)

	return gs_origin


static func _entity_angles_to_basis(ent: Dictionary) -> Basis:
	var a_res := BspEntityParser.ent_try_get_vec3(ent, "angles")
	if a_res["ok"]:
		var a: Vector3 = a_res["value"]
		return GoldSrcCoordinates.entity_angles_to_basis(a.x, a.y, a.z)

	var angle := BspEntityParser.ent_get_float(ent, "angle", 0.0)
	if is_equal_approx(angle, -1.0):
		return GoldSrcCoordinates.entity_angles_to_basis(-90.0, 0.0, 0.0)
	if is_equal_approx(angle, -2.0):
		return GoldSrcCoordinates.entity_angles_to_basis(90.0, 0.0, 0.0)
	return GoldSrcCoordinates.entity_angles_to_basis(0.0, angle, 0.0)


static func _is_static_pickup_class(cls_lower: String) -> bool:
	return cls_lower.begins_with("weapon_") or cls_lower.begins_with("ammo_") or cls_lower.begins_with("item_") or cls_lower == "weaponbox" or cls_lower == "armoury_entity"


static func _resolve_candidate_entity_model_paths(ent: Dictionary, cls_lower: String, explicit_model: String) -> Array[String]:
	if not explicit_model.strip_edges().is_empty() and explicit_model.to_lower().ends_with(".mdl"):
		return [explicit_model]
	if cls_lower == "armoury_entity":
		var item_idx := BspEntityParser.ent_get_int(ent, "item", 0)
		if item_idx >= 0 and item_idx < CS_ARMOURY_MODELS.size():
			return [CS_ARMOURY_MODELS[item_idx]]
	if DEFAULT_ENTITY_MODELS.has(cls_lower):
		var arr: Array[String] = []
		for s in DEFAULT_ENTITY_MODELS[cls_lower]:
			arr.append(String(s))
		return arr
	return []


static func _attach_entity_mdl_visual(
		parent: Node3D,
		mdl_disk_path: String,
		scale: float,
		is_static_pickup: bool,
		import_animations: bool,
		template_cache: Dictionary,
		all_textures: Array,
		all_materials: Array,
		all_meshes: Array,
		all_clips: Array) -> bool:
	var cache_key := "%s|%s|%s" % [mdl_disk_path, str(is_static_pickup), str(import_animations)]
	if template_cache.has(cache_key):
		var cached = template_cache[cache_key]
		if cached is Node3D:
			var clone := (cached as Node3D).duplicate()
			parent.add_child(clone)
			return true
		return false

	var mdl_data := MdlV10Parser.parse_file(mdl_disk_path)
	if mdl_data.is_empty():
		template_cache[cache_key] = null
		return false

	var mdl_opts := MdlPlayerModelBuilder.default_options()
	mdl_opts["scale"] = scale
	mdl_opts["import_hitboxes"] = false
	mdl_opts["import_animations"] = import_animations
	if is_static_pickup:
		mdl_opts["only_default_bodypart_models"] = true
		mdl_opts["import_attachments"] = false

	var build_res := MdlPlayerModelBuilder.build(mdl_data, mdl_opts)
	var built_root: Node3D = build_res.get("root", null)
	if built_root == null:
		template_cache[cache_key] = null
		return false

	all_textures.append_array(build_res.get("textures", []))
	all_materials.append_array(build_res.get("materials", []))
	all_meshes.append_array(build_res.get("meshes", []))
	all_clips.append_array(build_res.get("clips", []))

	template_cache[cache_key] = built_root
	var inst := built_root.duplicate()
	parent.add_child(inst)
	return true
