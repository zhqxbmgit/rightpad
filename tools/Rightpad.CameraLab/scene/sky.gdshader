shader_type sky;
render_mode disable_fog;
float hash(vec2 p){
	vec3 a = fract(vec3(p.xyx)*vec3(.1031,.103,.0973));
	a += dot(a,a.yzx+33.33);
	return fract((a.x+a.y)*a.z);
}
float field(vec2 uv){
	vec2 i=floor(uv), f=fract(uv);
	f=f*f*(3.-2.*f);
	return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.),f.x),f.y);
}
void sky(){
	vec3 d = normalize(EYEDIR);
	float h = max(.0,d.y);
	float light = pow(max(dot(d,normalize(vec3(-.58,.77,.25))),0.),10.);
	vec3 s = mix(vec3(.79,.90,.98),vec3(.115,.437,.803),1.-exp(-h*2.95));
	s += vec3(.26,.21,.12)*light;
	vec2 p=d.xz / (h+.052) * 1.3;
	float f=field(p)*.53+field(p*2.2)*.24+field(p*4.9)*.13+field(p*10.7)*.066+field(p*25.)*.034;
	float cloud = smoothstep(.59,.755,f) * smoothstep(.09,.34,h);
	s=mix(s,vec3(.985,.988,1.),cloud*.82);
	COLOR=pow(s,vec3(2.2));
}
