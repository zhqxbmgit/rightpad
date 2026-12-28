// Native WinRT values and views, never a video source. Use the SDK's actual
// keys (not copies from the managed reader) and a separate projection at each level.
#include <windows.h>
#include <mfapi.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Media.MediaProperties.h>

using namespace winrt;
using namespace Windows::Foundation;
using View = Collections::IMapView<guid, IInspectable>;

extern "C" __declspec(dllexport) HRESULT __stdcall MakeView(int sample, void** result) noexcept
{
    if (!result) return E_POINTER;
    *result = nullptr;
    try
    {
        auto outer = single_threaded_map<guid, IInspectable>();
        auto inner = single_threaded_map<guid, IInspectable>();
        // Also exercise the system media property bag independently of
        // the generic C++/WinRT map implementation. No frame is created.
        if (sample == 10) inner = Windows::Media::MediaProperties::MediaPropertySet();
        const guid capture{MFSampleExtension_CaptureMetadata};
        const guid time{MF_CAPTURE_METADATA_EXPOSURE_TIME};
        const guid iso{MF_CAPTURE_METADATA_ISO_SPEED};
        if (sample == 12) inner.Insert(time, PropertyValue::CreateUInt64(157500));
        else if (sample == 2) inner.Insert(time, PropertyValue::CreateUInt32(97500));
        else if (sample == 6) inner.Insert(time, PropertyValue::CreateInt64(97500));
        else if (sample != 4 && sample != 9)
            inner.Insert(time, PropertyValue::CreateUInt64(sample == 7 ? 0 : 97500));
        if (sample == 12) inner.Insert(iso, PropertyValue::CreateUInt32(6400));
        else if (sample == 6) inner.Insert(iso, PropertyValue::CreateUInt64(875));
        else if (sample != 4 && sample != 8)
            inner.Insert(iso, PropertyValue::CreateUInt32(sample == 7 ? UINT32_MAX : 875));
        if (sample == 5) outer.Insert(capture, PropertyValue::CreateUInt32(1));
        else if (sample != 3) outer.Insert(capture, inner.GetView());
        if (sample == 11) outer = inner;  // valid scalars in the wrong bag
        View view = outer.GetView();
        *result = detach_abi(view);
        return S_OK;
    }
    catch (...) { return to_hresult(); }
}
