shader_type spatial;
render_mode cull_back, depth_draw_opaque;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D lightmap_tex : source_color, filter_linear, repeat_disable;
uniform vec4 albedo_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float alpha_cutoff : hint_range(0.0, 1.0) = 0.5;
uniform float lightmap_scale : hint_range(0.5, 4.0) = 2.0;
uniform float dynamic_light_weight : hint_range(0.0, 1.0) = 0.25;

void fragment() {
	vec4 tex = texture(albedo_tex, UV) * albedo_color;
	if (tex.a < alpha_cutoff) {
		discard;
	}
	vec3 lm = texture(lightmap_tex, UV2).rgb * lightmap_scale;
	ALBEDO = tex.rgb * dynamic_light_weight;
	EMISSION = tex.rgb * lm;
	ALPHA = 1.0;
}
