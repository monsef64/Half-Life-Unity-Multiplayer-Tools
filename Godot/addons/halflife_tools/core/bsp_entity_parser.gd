@tool
class_name BspEntityParser
extends RefCounted

## Parses GoldSrc BSP LUMP_ENTITIES ASCII key-value text into structured entity Dictionaries.


static func parse(entity_text: String) -> Array[Dictionary]:
	var entities: Array[Dictionary] = []
	if entity_text.is_empty():
		return entities

	var i := 0
	var length := entity_text.length()

	while i < length:
		i = _skip_ws_and_comments(entity_text, i, length)
		if i >= length:
			break
		if entity_text[i] != "{":
			i += 1
			continue

		i += 1
		var props: Dictionary = {}
		var cls_name := ""

		while i < length:
			i = _skip_ws_and_comments(entity_text, i, length)
			if i >= length:
				break
			if entity_text[i] == "}":
				i += 1
				break

			var key_res := _read_token(entity_text, i, length)
			var key: String = key_res[0]
			i = key_res[1]

			i = _skip_ws_and_comments(entity_text, i, length)
			if i >= length or entity_text[i] == "}":
				break

			var val_res := _read_token(entity_text, i, length)
			var val: String = val_res[0]
			i = val_res[1]

			if not key.is_empty():
				props[key] = val
				if key.to_lower() == "classname":
					cls_name = val

		entities.append({
			"classname": cls_name,
			"properties": props,
		})

	return entities


static func ent_get_string(ent: Dictionary, key: String, fallback: String = "") -> String:
	var props: Dictionary = ent.get("properties", {})
	if props.has(key):
		return String(props[key])
	var lower_key := key.to_lower()
	for k in props.keys():
		if String(k).to_lower() == lower_key:
			return String(props[k])
	return fallback


static func ent_get_int(ent: Dictionary, key: String, fallback: int = 0) -> int:
	var raw := ent_get_string(ent, key, "")
	if raw.is_valid_int():
		return raw.to_int()
	if raw.is_valid_float():
		return int(raw.to_float())
	return fallback


static func ent_get_float(ent: Dictionary, key: String, fallback: float = 0.0) -> float:
	var raw := ent_get_string(ent, key, "")
	if raw.is_valid_float():
		return raw.to_float()
	return fallback


static func ent_try_get_vec3(ent: Dictionary, key: String) -> Dictionary:
	var raw := ent_get_string(ent, key, "").strip_edges()
	if raw.is_empty():
		return {"ok": false, "value": Vector3.ZERO}
	var normalized := raw.replace("\t", " ")
	var parts := normalized.split(" ", false)
	if parts.size() < 3:
		return {"ok": false, "value": Vector3.ZERO}
	if parts[0].is_valid_float() and parts[1].is_valid_float() and parts[2].is_valid_float():
		return {"ok": true, "value": Vector3(parts[0].to_float(), parts[1].to_float(), parts[2].to_float())}
	return {"ok": false, "value": Vector3.ZERO}


static func _skip_ws_and_comments(text: String, i: int, length: int) -> int:
	while i < length:
		var ch := text[i]
		if ch == " " or ch == "\t" or ch == "\n" or ch == "\r":
			i += 1
			continue
		if ch == "/" and i + 1 < length and text[i + 1] == "/":
			i += 2
			while i < length and text[i] != "\n" and text[i] != "\r":
				i += 1
			continue
		break
	return i


static func _read_token(text: String, i: int, length: int) -> Array:
	if i >= length:
		return ["", i]
	if text[i] == "\"":
		i += 1
		var start := i
		while i < length and text[i] != "\"":
			i += 1
		var tok := text.substr(start, i - start)
		if i < length and text[i] == "\"":
			i += 1
		return [tok, i]

	var start := i
	while i < length:
		var ch := text[i]
		if ch == " " or ch == "\t" or ch == "\n" or ch == "\r" or ch == "{" or ch == "}":
			break
		i += 1
	return [text.substr(start, i - start), i]
