#pragma once
// Adapted from charlie-x/liquidImgui, Windows src/glass/shaders.h.
// MIT, Copyright (c) 2026 poncipp. See Upstream/liquidImgui/LICENSE.
static constexpr const char* LensShader=R"HLSL(
Texture2D Frame:register(t0);
Texture2D Frost:register(t1);
SamplerState LinearClamp:register(s0);
cbuffer Lens:register(b0) {
    float2 size; float radius; float intensity;
    float blurMix; float perDip; float count; float readingFloor;
    float4 panels[20];
};
float sd(float2 p,float2 h,float r){
    float2 q=abs(p)-h+r;
    return length(max(q,0))+min(max(q.x,q.y),0)-r;
}
float2 bend(float2 p,float2 h,float r,float amount) {
    float d=sd(p,h,r);
    if(d>0)return 0;
    float e=1.5;
    float dx=sd(p+float2(e,0),h,r)-sd(p-float2(e,0),h,r);
    float dy=sd(p+float2(0,e),h,r)-sd(p-float2(0,e),h,r);
    float2 nrm=normalize(float2(dx,dy)+1e-5);
    float band=min(min(h.x,h.y)*.94,40*perDip);
    float edge=1-smoothstep(0,band,-d);
    float roll=edge*edge*(3-2*edge);
    float2 lens=p*(.047*(1-edge*edge));
    // Enter the curved surface at its rim, dispersing briefly before flattening.
    float arc=sin(3.14159265*pow(saturate(-d/band),.57));
    return amount*(nrm*(.22*roll+.78*arc)*min(23*perDip,band*.83)+lens);
}
float4 Main(float4 pos:SV_Position,float2 uv:TEXCOORD0):SV_Target {
    float2 px=uv*size;
    float2 off=0;
    if(intensity>.0001){
        if(readingFloor==0){
            // Monotonic edge compression prevents a second inverted image of the desktop.
            float2 p=px-size*.5;
            float2 q=p-clamp(p,-size*.5+radius,size*.5-radius);
            float t=saturate(length(q)/max(1,radius));
            off=q*(.22*intensity*t*t);
        }else off=bend(px-size*.5,size*.5,radius,intensity);
        [loop] for(int i=0;i<(int)count;i++){
            float4 b=panels[i];
            float2 p=px-b.xy;
            if(all(abs(p)<b.zw))
                off+=bend(p,b.zw,min(17*perDip,min(b.z,b.w)),intensity*.60);
        }
    }
    float2 lensUV=uv-off/size;
    float2 chroma=off*.018/size;
    float3 c=Frame.Sample(LinearClamp,lensUV).rgb;
    float3 f=Frost.Sample(LinearClamp,lensUV).rgb;
    float3 result=lerp(c,f,blurMix);
    result.r=lerp(Frame.Sample(LinearClamp,lensUV-chroma).r,Frost.Sample(LinearClamp,lensUV-chroma).r,blurMix);
    result.b=lerp(Frame.Sample(LinearClamp,lensUV+chroma).b,Frost.Sample(LinearClamp,lensUV+chroma).b,blurMix);
    // Soft shadow lift for panels carrying dark text. No lift on the floating strip.
    if(readingFloor>0){
        float y=dot(result,float3(.2126,.7152,.0722));
        float target=readingFloor+(1-readingFloor)*y;
        result=lerp(result,float3(1,1,1),saturate((target-y)/max(.001,1-y)));
    }
    return float4(result,1);
}
)HLSL";
