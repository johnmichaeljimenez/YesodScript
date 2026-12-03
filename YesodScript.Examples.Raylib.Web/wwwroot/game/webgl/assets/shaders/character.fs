#version 100
precision highp float;

varying vec2 fragTexCoord;
varying vec3 fragNormal;
varying vec4 fragColor;

uniform sampler2D texture0;
uniform vec4 colDiffuse;

void main()
{
    vec4 texel = texture2D(texture0, fragTexCoord) * colDiffuse * fragColor;

    float ndot = clamp(dot(normalize(fragNormal), vec3(0.0, 1.0, 0.0)), 0.0, 1.0);
    float fakeLight = 0.65 + 0.35 * ndot;
    gl_FragColor = vec4(texel.rgb * fakeLight, texel.a);
}
