#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <wrl/client.h>
#include <cstdio>
using Microsoft::WRL::ComPtr;

int wmain(int argc,wchar_t** argv) {
    if (argc!=2 || wcscmp(argv[1],L"--generate")!=0 ||
        GetFileType(GetStdHandle(STD_INPUT_HANDLE))!=FILE_TYPE_PIPE) return 64;
    HWND window=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW|WS_EX_TRANSPARENT,L"STATIC",L"",
        WS_POPUP|WS_DISABLED,0,0,64,64,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    if (!window) return 20;
    DXGI_SWAP_CHAIN_DESC desc{};
    desc.BufferDesc.Width=desc.BufferDesc.Height=64;
    desc.BufferDesc.Format=DXGI_FORMAT_R8G8B8A8_UNORM;
    desc.SampleDesc.Count=1;
    desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
    desc.BufferCount=2;
    desc.OutputWindow=window;
    desc.Windowed=TRUE;
    desc.SwapEffect=DXGI_SWAP_EFFECT_FLIP_DISCARD;
    ComPtr<IDXGISwapChain> swap;
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> context;
#ifdef RP_CPU_ONLY
    constexpr auto driver=D3D_DRIVER_TYPE_WARP;
#else
    constexpr auto driver=D3D_DRIVER_TYPE_HARDWARE;
#endif
    HRESULT status=D3D11CreateDeviceAndSwapChain(nullptr,driver,nullptr,0,
        nullptr,0,D3D11_SDK_VERSION,&desc,&swap,&device,nullptr,&context);
    if (FAILED(status)) {printf("device=%08lx\n",status); return 21;}
#ifdef RP_CPU_ONLY
    // Even the pre-game ETW timing check must use the CPU rasterizer.
    ComPtr<IDXGIDevice> dx;
    ComPtr<IDXGIAdapter> base;
    ComPtr<IDXGIAdapter1> adapter;
    DXGI_ADAPTER_DESC1 actual{};
    if (FAILED(device.As(&dx)) || FAILED(dx->GetAdapter(&base)) || FAILED(base.As(&adapter)) ||
        FAILED(adapter->GetDesc1(&actual)) || !(actual.Flags & DXGI_ADAPTER_FLAG_SOFTWARE)) return 22;
#endif
    setvbuf(stdout,nullptr,_IONBF,0);
    ComPtr<ID3D11Texture2D> surface;
    ComPtr<ID3D11RenderTargetView> target;
    if (FAILED(swap->GetBuffer(0,IID_PPV_ARGS(&surface))) ||
        FAILED(device->CreateRenderTargetView(surface.Get(),nullptr,&target))) return 23;
    puts("READY");
    ULONGLONG until=GetTickCount64()+8000;
    DWORD pending=0;
    while (!pending && GetTickCount64()<until) {
        if (!PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE),nullptr,0,nullptr,&pending,nullptr)) return 24;
        if (!pending) Sleep(10);
    }
    char action[10]{};
    if (!pending || !fgets(action,sizeof(action),stdin) || strcmp(action,"step\n")!=0) return 25;
    LARGE_INTEGER before[120]{},after[120]{},frequency{};
    QueryPerformanceFrequency(&frequency);
    for (int j=0;j<120;++j) {
            MSG message{};
            while(PeekMessageW(&message,window,0,0,PM_REMOVE)) DispatchMessageW(&message);
            const float color[]={float(j%3)*0.01f,0.03f,0.04f,1.f};
            context->ClearRenderTargetView(target.Get(),color);
            QueryPerformanceCounter(&before[j]);
            status=swap->Present(0,0);
            QueryPerformanceCounter(&after[j]);
            if (status!=S_OK || IsWindowVisible(window)) return 26;
            Sleep(j==48 ? 65 : 12);
    }
    printf("COUNT 120 %lld\n",frequency.QuadPart);
    for (int j=0;j<120;++j)
        printf("%lld %lld\n",before[j].QuadPart,after[j].QuadPart);
    puts("DONE");
    // Keep the identified test process alive until collection has stopped.
    until=GetTickCount64()+5000;
    do {
        if (!PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE),nullptr,0,nullptr,&pending,nullptr)) break;
        if (pending) break;
        Sleep(20);
    } while(GetTickCount64()<until);
    target.Reset();
    surface.Reset();
    swap.Reset();
    DestroyWindow(window);
    return 0;
}
