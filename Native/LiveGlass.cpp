#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <vector>
#include "Kawase.h"
#include "Lens.h"

template<class T> struct Com {
    T* p=nullptr;
    T* operator->()const{return p;}
    ~Com(){if(p)p->Release();}
    Com()=default;Com(const Com&)=delete;
};
struct Target {
    Com<ID3D11Texture2D> tex;
    Com<ID3D11ShaderResourceView> srv;
    Com<ID3D11RenderTargetView> rtv;
    int w=0,h=0;
    bool make(ID3D11Device* dev,int x,int y,bool read=false){
        w=x;h=y;
        D3D11_TEXTURE2D_DESC d={};
        d.Width=x;d.Height=y;d.MipLevels=d.ArraySize=1;
        d.Format=DXGI_FORMAT_B8G8R8A8_UNORM;d.SampleDesc.Count=1;
        d.Usage=read?D3D11_USAGE_STAGING:D3D11_USAGE_DEFAULT;
        d.CPUAccessFlags=read?D3D11_CPU_ACCESS_READ:0;
        d.BindFlags=read?0:D3D11_BIND_SHADER_RESOURCE|D3D11_BIND_RENDER_TARGET;
        if(FAILED(dev->CreateTexture2D(&d,nullptr,&tex.p)))return false;
        return read||(SUCCEEDED(dev->CreateShaderResourceView(tex.p,nullptr,&srv.p))&&SUCCEEDED(dev->CreateRenderTargetView(tex.p,nullptr,&rtv.p)));
    }
};
struct Parameters {float w,h,radius,power,mix,scale,count,pad,panels[80];};
struct Engine {
    Com<ID3D11Device> device;
    Com<ID3D11DeviceContext> context;
    Com<ID3D11VertexShader> vs;
    Com<ID3D11PixelShader> down,up,lens;
    Com<ID3D11SamplerState> sampler;
    Com<ID3D11Buffer> cb;
    bool compile(const char* src,const char* name,bool vertex,ID3D11PixelShader** destination){
        Com<ID3DBlob> data,err;
        if(FAILED(D3DCompile(src,strlen(src),nullptr,nullptr,nullptr,name,vertex?"vs_5_0":"ps_5_0",D3DCOMPILE_OPTIMIZATION_LEVEL3,0,&data.p,&err.p)))return false;
        auto bytes=data->GetBufferPointer();auto length=data->GetBufferSize();
        if(vertex)return SUCCEEDED(device->CreateVertexShader(bytes,length,nullptr,&vs.p));
        return SUCCEEDED(device->CreatePixelShader(bytes,length,nullptr,destination));
    }
    bool init(){
        D3D_FEATURE_LEVEL level;
        if(FAILED(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
          nullptr,0,D3D11_SDK_VERSION,&device.p,&level,&context.p))||level<D3D_FEATURE_LEVEL_11_0)return false;
        if(!compile(Glass::kBlurHLSL,"VSFull",true,nullptr)||!compile(Glass::kBlurHLSL,"PSDown",false,&down.p)
         ||!compile(Glass::kBlurHLSL,"PSUp",false,&up.p)||!compile(LensShader,"Main",false,&lens.p))return false;
        D3D11_SAMPLER_DESC s={};s.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;
        s.AddressU=s.AddressV=s.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;s.MaxLOD=D3D11_FLOAT32_MAX;
        D3D11_BUFFER_DESC b={};b.ByteWidth=sizeof(Parameters);b.BindFlags=D3D11_BIND_CONSTANT_BUFFER;
        return SUCCEEDED(device->CreateSamplerState(&s,&sampler.p))&&SUCCEEDED(device->CreateBuffer(&b,nullptr,&cb.p));
    }
    void pass(Target& output,Target& source,Target& secondary,ID3D11PixelShader* shader,const Parameters& p){
        auto ctx=context.p;
        D3D11_VIEWPORT viewport={0,0,(float)output.w,(float)output.h,0,1};
        ctx->RSSetViewports(1,&viewport);
        ctx->OMSetRenderTargets(1,&output.rtv.p,nullptr);
        ctx->UpdateSubresource(cb.p,0,nullptr,&p,0,0);
        ctx->PSSetConstantBuffers(0,1,&cb.p);
        ID3D11ShaderResourceView* src[2]={source.srv.p,secondary.srv.p};
        ctx->PSSetShaderResources(0,2,src);
        ctx->PSSetShader(shader,nullptr,0);
        ctx->Draw(3,0);
        ID3D11ShaderResourceView* none[2]={};
        ctx->PSSetShaderResources(0,2,none);
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
    }
};
struct Region {
    int w,h;
    Target full,levels[6],out,read;
    HDC buffer=nullptr;
    HBITMAP dib=nullptr;
    HGDIOBJ old=nullptr;
    unsigned char* bytes=nullptr;
    std::vector<unsigned char> last;
    Parameters previous={};
    bool ready=false;
    explicit Region(int width,int height):w(width),h(height),last(size_t(w)*h*4){}
    ~Region(){
        if(buffer&&old)SelectObject(buffer,old);
        if(dib)DeleteObject(dib);
        if(buffer)DeleteDC(buffer);
    }
    bool init(Engine* engine){
        BITMAPINFO info={};
        auto& b=info.bmiHeader;b.biSize=sizeof(b);b.biWidth=w;b.biHeight=-h;b.biPlanes=1;b.biBitCount=32;b.biCompression=BI_RGB;
        buffer=CreateCompatibleDC(nullptr);
        dib=CreateDIBSection(buffer,&info,DIB_RGB_COLORS,(void**)&bytes,nullptr,0);
        if(!buffer||!dib||!bytes)return false;
        old=SelectObject(buffer,dib);
        auto dev=engine->device.p;
        if(!full.make(dev,w,h)||!out.make(dev,w,h)||!read.make(dev,w,h,true))return false;
        for(int i=0;i<6;i++)if(!levels[i].make(dev,std::max(1,w>>(i+1)),std::max(1,h>>(i+1))))return false;
        return true;
    }
    int render(Engine* engine,Parameters p,unsigned char* result){
        if(ready&&!memcmp(&previous,&p,sizeof(p))&&!memcmp(last.data(),bytes,last.size()))return 0;
        auto ctx=engine->context.p;
        ctx->IASetInputLayout(nullptr);
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(engine->vs.p,nullptr,0);
        ctx->PSSetSamplers(0,1,&engine->sampler.p);
        ctx->UpdateSubresource(full.tex.p,0,nullptr,bytes,w*4,0);
        auto prev=p;
        float radius=p.mix*p.mix*23.f*p.scale;
        Target* src=&full;
        if(radius>.001f){
            int n=std::clamp((int)floorf(log2f(std::max(radius,1.f)))+1,1,6);
            float spread=std::clamp(radius/float(1<<(n-1))*.77f,.45f,1.85f);
            auto blur=[&](Target& dest,bool reduce){
                Parameters b={};b.w=1.f/src->w;b.h=1.f/src->h;b.radius=spread;
                engine->pass(dest,*src,*src,reduce?engine->down.p:engine->up.p,b);
                src=&dest;
            };
            for(int i=0;i<n;i++)blur(levels[i],true);
            for(int i=n-2;i>=0;i--)blur(levels[i],false);
            p.mix=std::min(.94f,radius/.99f);
        }else p.mix=0;
        engine->pass(out,full,*src,engine->lens.p,p);
        ctx->CopyResource(read.tex.p,out.tex.p);
        D3D11_MAPPED_SUBRESOURCE m={};
        if(FAILED(ctx->Map(read.tex.p,0,D3D11_MAP_READ,0,&m)))return -2;
        for(int row=0;row<h;row++)memcpy(result+row*w*4,(unsigned char*)m.pData+row*m.RowPitch,w*4);
        ctx->Unmap(read.tex.p,0);
        previous=prev;memcpy(last.data(),bytes,last.size());ready=true;
        return 1;
    }
};
#define API extern "C" __declspec(dllexport)
API Engine* CreateEngine(){
    try {auto e=new Engine;if(e->init())return e;delete e;}catch(...){}
    return nullptr;
}
API void FreeEngine(Engine* e){delete e;}
API Region* CreateRegion(Engine* e,int w,int h){
    if(!e||w<2||h<2||w>8192||h>8192||size_t(w)*h>12582912)return nullptr;
    try{auto r=new Region(w,h);if(r->init(e))return r;delete r;}catch(...){}
    return nullptr;
}
API void FreeRegion(Region* r){delete r;}
API int DrawRegion(Engine* e,Region* r,HWND hwnd,int x,int y,const Parameters* params,unsigned char* result,int length){
    if(!e||!r||!params||!result||r->w*r->h*4!=length)return -1;
    DWORD flag=0,pid=0;RECT bounds;
    GetWindowThreadProcessId(hwnd,&pid);
    if(pid!=GetCurrentProcessId()||!IsWindowVisible(hwnd)||IsIconic(hwnd)||!GetWindowRect(hwnd,&bounds)
        || x<bounds.left-1||y<bounds.top-1||x+r->w>bounds.right+1||y+r->h>bounds.bottom+1
        || !GetWindowDisplayAffinity(hwnd,&flag)||flag!=0x11)return -3;
    auto dc=GetDC(nullptr);if(!dc)return -1;
    auto success=BitBlt(r->buffer,0,0,r->w,r->h,dc,x,y,SRCCOPY|CAPTUREBLT);
    ReleaseDC(nullptr,dc);GdiFlush();
    if(!success)return -1;
    return r->render(e,*params,result);
}
