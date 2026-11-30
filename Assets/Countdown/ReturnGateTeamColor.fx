float uTime;
float uHandoff;
float uShine;
float uTeamStrength;
float3 uLeftHilt;
float3 uLeftMiddle;
float3 uLeftTip;
float3 uRightHilt;
float3 uRightMiddle;
float3 uRightTip;

float3 BladeRamp(float3 hilt, float3 middle, float3 tip, float height)
{
    float3 lower = lerp(hilt, middle, smoothstep(0.0, 0.5, height));
    return lerp(lower, tip, smoothstep(0.5, 1.0, height));
}

float2 Aperture(float2 coord)
{
    // Let the upper and lower edges sway around a fixed center.
    float curl = 0.030 * sin(coord.y * 3.6) * cos(uTime * 2.3);
    return float2((coord.x + curl) / (0.47 - 0.07 * coord.y * coord.y), coord.y / 0.71);
}

float4 TeamGate(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    const float3 violet = float3(0.49, 0.27, 0.88);
    float2 coord = uv * 2.0 - 1.0;
    float distance = length(Aperture(coord));

    float height = smoothstep(-0.70, 0.70, -coord.y);
    float3 left = BladeRamp(uLeftHilt, uLeftMiddle, uLeftTip, height);
    float3 right = BladeRamp(uRightHilt, uRightMiddle, uRightTip, height);
    float3 team = lerp(left, right, smoothstep(-0.16, 0.16, coord.x));
    float teamWeight = lerp(0.26 + 0.42 * uHandoff, 0.78 + 0.14 * uHandoff, uTeamStrength);
    float3 glowColor = lerp(violet, team, teamWeight);
    float veil = (1.0 - smoothstep(0.12, 0.95, distance)) * 0.15;
    float halo = (1.0 - smoothstep(0.10, 1.30, distance)) * (0.09 + 0.02 * uShine);
    float3 color = float3(0.09, 0.04, 0.18) * veil + glowColor * halo;
    return float4(color, veil + halo) * tint;
}

technique ReturnGateTeamColor
{
    pass TintGate
    {
        PixelShader = compile ps_3_0 TeamGate();
    }
}
