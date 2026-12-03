#version 100
precision highp float;

attribute vec3 vertexPosition;
attribute vec2 vertexTexCoord;
attribute vec3 vertexNormal;
attribute vec4 vertexColor;

uniform mat4 mvp;
uniform mat4 matModel;

varying vec2 fragTexCoord;
varying vec3 fragNormal;
varying vec4 fragColor;
varying float fragWorldHeight;

void main()
{
    fragTexCoord = vertexTexCoord;
    fragNormal = normalize(vec3(matModel * vec4(vertexNormal, 0.0)));
    fragColor = vertexColor;
    fragWorldHeight = (matModel * vec4(vertexPosition, 1.0)).y;
    gl_Position = mvp * vec4(vertexPosition, 1.0);
}
