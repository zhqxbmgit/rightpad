shader_type spatial;
render_mode unshaded, cull_disabled;
varying vec3 wp;
void vertex(){
	wp = (MODEL_MATRIX * vec4(VERTEX,1.)).xyz;
}
void fragment(){
	float dist = length(wp);
	float haze = 1.0-exp(-max(0.0,dist-10.)*0.0035);
	vec3 tint = mix(COLOR.rgb,vec3(.61,.795,.95),haze);
	ALBEDO = pow(tint,vec3(2.2));
}
