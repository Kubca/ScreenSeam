sampler2D behind : register(s0);

float4 shape : register(c0);
float4 tint : register(c1);
float4 look : register(c2);

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 middle = shape.xy * 0.5;
    float2 p = uv * shape.xy - middle;
    float2 q = abs(p) - middle + shape.z;
    float2 outer = max(q, 0);
    float corner = length(outer);
    float distance = corner + min(max(q.x, q.y), 0) - shape.z;
    float2 normal = corner > 0.0001 ? outer / corner : (q.x > q.y ? float2(1, 0) : float2(0, 1));
    normal *= float2(p.x < 0 ? -1 : 1, p.y < 0 ? -1 : 1);

    float rim = saturate(1 + distance / look.x);
    float2 bend = normal * (rim * rim * rim * look.y) / shape.xy;
    float3 color = float3(
        tex2D(behind, uv - bend * 1.12).r,
        tex2D(behind, uv - bend).g,
        tex2D(behind, uv - bend * 0.88).b);

    float gray = dot(color, float3(0.30, 0.59, 0.11));
    color = lerp(gray.xxx, color, 1.5);
    color = lerp(color, tint.rgb, tint.a - rim * rim * 0.24);

    float facing = dot(normal, float2(-0.55, -0.83));
    float edge = saturate(1.5 - abs(distance * shape.w + 1.1));
    float shine = edge * ((facing > 0 ? facing * 0.95 : -facing * 0.55) + 0.14) * look.z;
    float light = saturate(shine + pow(rim, 4) * max(look.w, 0));
    float shade = max(-look.w, 0);
    color *= 1 - shade * pow(rim, 3) * (0.35 + 0.65 * saturate(-facing));
    color = lerp(color, 1, light);
    color *= 1 - saturate(1 - abs(distance * shape.w)) * (0.12 + shade * 0.8);

    float cover = saturate(0.5 - distance * shape.w);
    return float4(saturate(color) * cover, cover);
}
