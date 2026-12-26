shader_type spatial;
render_mode unshaded, cull_disabled;
uniform sampler2D cloth : source_color, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.);
uniform float pile=0.;
uniform float glaze=0.;
uniform float shine=0.;
varying vec3 obj;
void vertex(){obj=VERTEX;}
void fragment(){
 vec3 n=normalize(NORMAL);
 float d=dot(n,normalize(vec3(-.57,.78,.59)));
 float rim=pow(1.-max(dot(n,VIEW),0.),2.1);
 vec3 c=texture(cloth,UV).rgb*tint.rgb;
 vec3 lit=mix(vec3(.66,.555,.54),vec3(1.09,1.055,1.04),smoothstep(-.85,.82,d));
 float ao=1.-.19*exp(-pow(abs((obj.y-1.12)*5.),2.))-.13*exp(-max(0.,obj.y)*7.);
 vec3 col=c*lit*ao;
 col+=vec3(1.,.904,.74)*rim*(.14+.25*max(n.y,0.))*pile;
 col+=glaze*(vec3(.57,.42,.31)*pow(max(0.,dot(n,normalize(vec3(-.32,.47,.86)))),28.)+rim*.08);
 col+=c*shine;
 ALBEDO=col;
}
