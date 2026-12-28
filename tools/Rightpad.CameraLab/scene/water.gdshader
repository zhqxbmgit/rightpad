shader_type spatial;
render_mode unshaded,cull_disabled,blend_mix,depth_draw_never;
varying vec3 wp;
void vertex() {
	wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
float rnd(vec2 p) {
	vec3 a=fract(vec3(p.xyx)*vec3(.1031,.103,.0973));
	a+=dot(a,a.yzx+33.33);
	return fract((a.x+a.y)*a.z);
}
float wave(vec2 uv) {
	vec2 i=floor(uv), f=fract(uv);
	f=f*f*(3.-2.*f);
	return mix(mix(rnd(i),rnd(i+vec2(1,0)),f.x),mix(rnd(i+vec2(0,1)),rnd(i+1.),f.x),f.y);
}
void fragment(){
	float r=length(wp.xz);
	vec2 t=wp.xz;
	float g=wave(t*vec2(.9,5.7))*.5+wave(t*vec2(2.3,12.))*.3+wave(t*vec2(.3,1.2))*.2;
	float w=exp(-r*.043);
	vec3 base = mix(vec3(.393,.668,.799),vec3(.025,.415,.527),w);
	float k=(g-.5)*(.19*w+.063);
	base+=k+smoothstep(.75,.84,g)*vec3(.45,.40,.28)*w;
	ALBEDO=pow(max(base,vec3(.01)),vec3(2.2));
	ALPHA=clamp(.72+.26*w+k*1.16,.55,.99);
}
