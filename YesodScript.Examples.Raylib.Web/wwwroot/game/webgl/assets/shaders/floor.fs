#version 100
precision highp float;

varying vec2 fragTexCoord;
varying vec3 fragNormal;
varying vec4 fragColor;
varying float fragWorldHeight;

uniform sampler2D texture0;
uniform vec4 colDiffuse;

void main()
{
    vec4 texel = texture2D(texture0, fragTexCoord) * colDiffuse * fragColor;

    float ndot = clamp(dot(normalize(fragNormal), vec3(0.0, 1.0, 0.0)), 0.0, 1.0);
    float fakeLight = 0.65 + 0.35 * ndot;

    vec3 base = texel.rgb * fakeLight;

    vec3 fogColor = vec3(0.55, 0.68, 0.78);
    float heightT = clamp((fragWorldHeight - 0.2) / (1.0 - 0.2), 0.0, 1.0);
    float smoothFog = 1.0 - smoothstep(0.2, 1.0, fragWorldHeight);
    float bottomFog = mix(smoothFog, 1.0 - heightT, 0.2);

    gl_FragColor = vec4(mix(base, fogColor, bottomFog), texel.a);
}
