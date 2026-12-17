shader_type sky;

uniform sampler2D tex_ft : source_color, filter_linear, repeat_disable;
uniform sampler2D tex_bk : source_color, filter_linear, repeat_disable;
uniform sampler2D tex_lf : source_color, filter_linear, repeat_disable;
uniform sampler2D tex_rt : source_color, filter_linear, repeat_disable;
uniform sampler2D tex_up : source_color, filter_linear, repeat_disable;
uniform sampler2D tex_dn : source_color, filter_linear, repeat_disable;

void sky() {
	// Godot EYEDIR: +X right, +Y up, -Z forward
	// GoldSrc sky faces: ft (-Z), bk (+Z), lf (-X), rt (+X), up (+Y), dn (-Y)
	vec3 dir = normalize(EYEDIR);
	vec3 ad = abs(dir);
	vec3 col = vec3(0.0);

	if (ad.z >= ad.x && ad.z >= ad.y) {
		if (dir.z < 0.0) {
			// Front (-Z)
			vec2 uv = vec2(dir.x / ad.z, -dir.y / ad.z) * 0.5 + 0.5;
			col = texture(tex_ft, uv).rgb;
		} else {
			// Back (+Z)
			vec2 uv = vec2(-dir.x / ad.z, -dir.y / ad.z) * 0.5 + 0.5;
			col = texture(tex_bk, uv).rgb;
		}
	} else if (ad.x >= ad.y) {
		if (dir.x < 0.0) {
			// Left (-X)
			vec2 uv = vec2(-dir.z / ad.x, -dir.y / ad.x) * 0.5 + 0.5;
			col = texture(tex_lf, uv).rgb;
		} else {
			// Right (+X)
			vec2 uv = vec2(dir.z / ad.x, -dir.y / ad.x) * 0.5 + 0.5;
			col = texture(tex_rt, uv).rgb;
		}
	} else {
		if (dir.y > 0.0) {
			// Up (+Y)
			vec2 uv = vec2(dir.x / ad.y, dir.z / ad.y) * 0.5 + 0.5;
			col = texture(tex_up, uv).rgb;
		} else {
			// Down (-Y)
			vec2 uv = vec2(dir.x / ad.y, -dir.z / ad.y) * 0.5 + 0.5;
			col = texture(tex_dn, uv).rgb;
		}
	}

	COLOR = col;
}
