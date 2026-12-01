#version 450 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoord;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;
uniform vec4 uCharAnim; // x=walkPhase, y=strideAmount, z=isBeldam, w=idleTime

out vec3 vNormal;
out vec3 vFragPos;
out vec2 vTexCoord;

vec3 AnimateBeldam(vec3 p, vec2 uv)
{
    if (uCharAnim.z <= 0.5) return p;

    float phase = uCharAnim.x;
    float stride = uCharAnim.y;
    float idleTime = uCharAnim.w;

    float hemMask = smoothstep(0.42, 0.06, uv.y);
    float drift = sin(phase - uv.x * 8.0) * 0.032 * stride;
    p.x += hemMask * drift;
    p.y += smoothstep(0.40, 0.85, uv.y) * sin(idleTime * 1.8) * 0.010 * (1.0 - min(stride, 1.0));
    return p;
}

void main()
{
    vec3 animPos = AnimateBeldam(aPosition, aTexCoord);
    vec4 worldPos = uModel * vec4(animPos, 1.0);
    vFragPos = worldPos.xyz;
    vNormal = mat3(transpose(inverse(uModel))) * aNormal;
    vTexCoord = aTexCoord;
    gl_Position = uProjection * uView * worldPos;
}
