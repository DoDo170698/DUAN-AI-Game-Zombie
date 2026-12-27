// The fan the bass wave will sweep, as light on the ground: thin rings run out with the beat over a faint glow, and grit
// jumps on it. The glow fills from his feet outwards; the wave leaves when it reaches the rim. Its white sides and rim say
// the same without colour. It takes a little of the ground away so that it also reads inside a lit circle.
Shader "GameZombie/Boss Fan"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+2" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BossFan"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -5, -5
            Blend One OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Progress 0 to 1, 1 once the wave is under way, brightness.
            float4 _State;
            // Reach in metres, half the angle in radians.
            float4 _Shape;

            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                // The quad is as wide as it is long; its height is not used.
                output.local = positionOS.xz * length(float3(GetObjectToWorldMatrix()._m00, 0, GetObjectToWorldMatrix()._m20));
                return output;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            // One line around zero, never thinner than a pixel.
            half Stripe(float d, float width, float pixel) { return exp(-d * d / (width * width + pixel * pixel)) * saturate(width / pixel); }

            // Grit that jumps with the beat: a few grains of three centimetres in every square metre.
            half Grit(float2 at, float beat, float pixel)
            {
                float2 cell = floor(at * 14), middle = float2(Hash(cell + 3.1), Hash(cell + 7.7)) * 0.6 + 0.2;
                float one = Hash(cell + floor(beat + Hash(cell) * 0.4) * 0.37);
                float hop = 1 - frac(beat);
                return step(0.9, one) * hop * smoothstep(0.34, 0.1, length(frac(at * 14) - middle)) * saturate(0.03 / pixel);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float reach = _Shape.x, far = length(input.local), angle = abs(atan2(input.local.x, input.local.y));
                // Metres inside the edges of the fan.
                float side = sin(clamp(_Shape.y - angle, -1.5, 1.5)) * far, rim = reach - far;
                float inside = min(side, rim), pixel = fwidth(far) + 0.004;
                clip(inside + 0.25);
                // The edge of the glow is soft, the line on it is not.
                half within = smoothstep(-0.02, 0.55, inside), line_ = Stripe(inside, 0.045, pixel) + 0.3 * exp(-abs(inside) * 9);
                float beat = _Time.y * 2.4, rough = Noise(input.local * 5) * 0.6 + Noise(input.local * 17) * 0.4;
                const half3 pink = half3(1.0, 0.12, 0.62), violet = half3(0.52, 0.2, 1.0), white = half3(1, 0.93, 0.98);
                half3 neon = lerp(pink, violet, saturate(far / reach + (rough - 0.5) * 0.7)), light;
                half taken;
                if (_State.y < 0.5)
                {
                    float front = _State.x * reach;
                    half filled = smoothstep(front + 0.12, front - 0.12, far);
                    // A ring every 1.3 m; each bends a little, as if the ground shook.
                    float ring = (frac(far / 1.3 - beat + (rough - 0.5) * 0.12) - 0.5) * 1.3;
                    half rings = Stripe(ring, 0.035, pixel) + 0.22 * exp(-abs(ring) * 7);
                    half lead = (Stripe(far - front, 0.05, pixel) + 0.35 * exp(-abs(far - front) * 5)) * step(0.02, _State.x);
                    light = neon * within * (0.05 + filled * (0.1 + 0.12 * rough) + rings * (0.25 + 0.75 * filled)) + lerp(neon, white, 0.7) * lead * within * 1.5;
                    light += white * (Grit(input.local, beat * 2, pixel) * filled * within * 0.9 + line_ * 1.35);
                    taken = within * (0.08 + 0.1 * filled);
                }
                else
                {
                    float front = (1 - (1 - _State.x) * (1 - _State.x)) * reach, behind = front - far;
                    half fade = (1 - _State.x * _State.x) * _State.z;
                    half shock = Stripe(behind, 0.09, pixel) + 0.5 * exp(-abs(behind) * 4);
                    half tail = step(0, behind) * exp(-1.3 * max(0, behind)) * (0.35 + 0.65 * rough);
                    light = (lerp(neon, white, 0.75) * shock * 2.2 + neon * tail * 0.7 + white * (Grit(input.local, beat * 3, pixel) * tail * 2 + line_ * 0.5)) * smoothstep(-0.02, 0.2, inside) * fade;
                    taken = 0;
                }
                return half4(light, taken);
            }
            ENDHLSL
        }
    }
}
