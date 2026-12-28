// Standalone, video-only WinRT bridge. No capture file, encoder, audio stream or model.
#if NIGHT_WATCH && !JOINT_WATCH
#error NIGHT_WATCH requires the checked joint frame transport
#endif
using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Windows.Foundation;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Media.Devices;
using System.Text;
using System.Globalization;
#if JOINT_WATCH
using Rightpad.Face.ExposureStudy;
#endif

internal static class TinyVideo
{
    const string Name = "OBSBOT Tiny 3 StreamCamera";
    const string Usb = @"\\?\usb#vid_3564&pid_ff02&mi_00#";
    const string TailName = "OBSBOT Tail 2S Camera";
    const string TailUsb = @"\\?\usb#vid_3564&pid_fefd&mi_00#";
    const int Hello = 0x31435052;
    static int W = 1280, H = 720;
    static int stage;
    // Anonymous page-file mapping supplied only by the verified parent. The
    // parent chooses the writable slot. A full frame never enters the pipe here.
    const int UhdBytes=3840*2160*4, SlotBytes=64+UhdBytes;
    static IntPtr mapping,pending;
    static int writeSlot=-1;
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern IntPtr MapViewOfFile(SafeFileHandle file,uint access,uint high,uint low,UIntPtr size);
    [DllImport("kernel32.dll")]
    static extern bool UnmapViewOfFile(IntPtr address);

#if JOINT_WATCH
    static int failureStage,failureCode;
    static StreamMode ConvertedFormat(MediaFrameFormat format)
    {
        if(format==null) throw new InvalidDataException();
        var video=format.VideoFormat;
        if(video==null) throw new InvalidDataException();
        uint n=0,d=0;
        try
        {
            var rate=format.FrameRate;
            if(rate!=null)
            {
                uint numerator=rate.Numerator,denominator=rate.Denominator;
                n=numerator;d=denominator;
            }
        }
        catch(Exception e) when(JointWire.Unavailable(e)) { }
        return new StreamMode(checked((int)video.Width),checked((int)video.Height),n,d,format.Subtype);
    }

    static int RequestFrame(NamedPipeClientStream pipe,JointWire wire=null)
#else
    static int RequestFrame(NamedPipeClientStream pipe)
#endif
    {
        int command=pipe.ReadByte();
        if(pending!=IntPtr.Zero && command>=16 && command<=18)
        {
            mapping=pending;
            pending=IntPtr.Zero;
        }
#if JOINT_WATCH
        if(command==0) return 0;
        if(mapping==IntPtr.Zero || writeSlot!=-1 || wire==null) throw new InvalidDataException();
        writeSlot=wire.RequestSlot(command);
#else
        if(mapping==IntPtr.Zero || command==0) return command;
        if(command<16 || command>18 || writeSlot!=-1) throw new InvalidDataException();
        writeSlot=command-16;
#endif
        return 1;
    }

    // Compile against the inbox split metadata. The SDK's combined Windows.winmd
    // isn't installed. Finish each operation once, outside the callback stack.
    static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> operation)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op,status) => {
            try { done.SetResult(op.GetResults()); }
            catch (Exception ex) { done.SetException(ex); }
        };
        return done.Task.GetAwaiter();
    }
    static TaskAwaiter<bool> GetAwaiter(this IAsyncAction operation)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op,status) => {
            try { op.GetResults(); done.SetResult(true); }
            catch (Exception ex) { done.SetException(ex); }
        };
        return done.Task.GetAwaiter();
    }
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle h, out uint pid);

    static bool Target(string name, string id) =>
        string.Equals(name,Name,StringComparison.OrdinalIgnoreCase) &&
        id != null && id.StartsWith(Usb,StringComparison.OrdinalIgnoreCase);

    static int Pick(string[] names, string[] ids)
    {
        int selected = -1;
        for (int i=0; i<names.Length; i++)
            if (Target(names[i],ids[i]))
            {
                if (selected >= 0) return -1;
                selected = i;
            }
        return selected;
    }

    static bool Size(MediaFrameFormat f, int w, int h) =>
        f.VideoFormat != null && f.VideoFormat.Width == w && f.VideoFormat.Height == h;

    // The host pins the connected USB instance before displaying the idle window.
    // WinRT can enumerate a different interface GUID for the same USB instance.
    static int PickTail(string[] names,string[] ids,string instance)
    {
        if (string.IsNullOrEmpty(instance) || instance.IndexOfAny(new[]{'#','\\','/'})>=0) return -1;
        int selected=-1;
        for(int i=0;i<names.Length;i++)
        {
            var id=ids[i];
            if(id==null || !id.StartsWith(TailUsb,StringComparison.OrdinalIgnoreCase)) continue;
            if(selected>=0 || !string.Equals(names[i],TailName,StringComparison.OrdinalIgnoreCase) ||
               !id.StartsWith(TailUsb+instance+"#{",StringComparison.OrdinalIgnoreCase)) return -1;
            selected=i;
        }
        return selected;
    }
    static bool Rate(MediaFrameFormat f, int fps) =>
#if NIGHT_WATCH
        JointWire.MatchesRate(f.FrameRate.Numerator,f.FrameRate.Denominator,fps);
#else
#if JOINT_WATCH
        fps==60 ? JointWire.MatchesRate(f.FrameRate.Numerator,f.FrameRate.Denominator) :
#endif
        f.FrameRate.Denominator > 0 && Math.Abs((double)f.FrameRate.Numerator / f.FrameRate.Denominator - fps) < .1;
#endif
    static int Encoding(string type)
    {
        switch (type.ToUpperInvariant())
        {
            case "NV12": return 1;
            case "YUY2": return 2;
            case "MJPG": case "MJPEG": return 3;
            case "RGB32": case "BGRA8": return 4;
            default: return 0;
        }
    }

    static void Ready(BinaryWriter writer, int subtype, int flags, int count, int num, int den)
    {
        writer.Write(1);
        writer.Write(W); writer.Write(H);
        writer.Write(num); writer.Write(den);
        writer.Write(subtype); writer.Write(flags); writer.Write(count);
        writer.Write(Stopwatch.Frequency);
        writer.Flush();
    }

    [ComImport,Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMemoryBufferByteAccess
    {
        void GetBuffer(out IntPtr address,out uint capacity);
    }
    [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory",ExactSpelling=true)]
    static extern void MoveBytes(IntPtr destination,IntPtr source,UIntPtr count);
    const int RowBytes=3840*4;
    static IntPtr SlotAddress()
    {
        if(mapping==IntPtr.Zero || writeSlot<0 || writeSlot>=3) throw new InvalidDataException();
        return IntPtr.Add(mapping,writeSlot*SlotBytes);
    }
    // The pointer is valid only inside the lock, with the reference still alive.
    // Never copy row padding or accept a plane that runs outside the buffer.
    static void WithPlane(SoftwareBitmap bmp,BitmapBufferAccessMode access,Action<IntPtr,int> consume)
    {
        if(bmp.PixelWidth!=3840 || bmp.PixelHeight!=2160 || bmp.BitmapPixelFormat!=BitmapPixelFormat.Bgra8)
            throw new InvalidDataException();
        using(var buffer=bmp.LockBuffer(access))
        using(var reference=buffer.CreateReference())
        {
            if(buffer.GetPlaneCount()!=1) throw new InvalidDataException();
            var plane=buffer.GetPlaneDescription(0);
            ((IMemoryBufferByteAccess)reference).GetBuffer(out IntPtr address,out uint capacity);
            long end=plane.StartIndex+2159L*plane.Stride+RowBytes;
            if(address==IntPtr.Zero || plane.Width!=3840 || plane.Height!=2160 || plane.StartIndex<0 ||
               plane.Stride<RowBytes || end>capacity || end>int.MaxValue) throw new InvalidDataException();
            consume(IntPtr.Add(address,plane.StartIndex),plane.Stride);
        }
    }
    static void StageBitmap(SoftwareBitmap bmp,Windows.Storage.Streams.Buffer buffer,byte[] bytes)
    {
        if(mapping==IntPtr.Zero)
        {
            bmp.CopyToBuffer(buffer);
            if(buffer.Length!=bytes.Length) throw new InvalidDataException();
            using(var input=Windows.Storage.Streams.DataReader.FromBuffer(buffer)) input.ReadBytes(bytes);
            return;
        }
        var target=SlotAddress();
        Marshal.WriteInt64(target,0,0L);
        var pixels=IntPtr.Add(target,64);
        WithPlane(bmp,BitmapBufferAccessMode.Read,(start,stride)=>{
            if(stride==RowBytes) MoveBytes(pixels,start,(UIntPtr)UhdBytes);
            else for(int y=0;y<2160;y++)
                MoveBytes(IntPtr.Add(pixels,y*RowBytes),IntPtr.Add(start,y*stride),(UIntPtr)RowBytes);
        });
    }
#if JOINT_WATCH
    static void Emit(BinaryWriter writer,long sequence,long taken,long source,byte[] bytes,
                     JointWire wire=null,FrameInfo frame=default,PollResult? poll=null)
#else
    static void Emit(BinaryWriter writer, long sequence, long taken, long source, byte[] bytes)
#endif
    {
#if JOINT_WATCH
        if(wire==null || mapping==IntPtr.Zero) throw new InvalidDataException();
#endif
        if(mapping!=IntPtr.Zero)
        {
            if(bytes.Length!=0) throw new InvalidDataException();
            var target=SlotAddress();
            Marshal.WriteInt64(target,8,taken);
            Thread.MemoryBarrier();
            Marshal.WriteInt64(target,0,sequence);
            writeSlot=-1;
        }
#if JOINT_WATCH
        wire.Write(writer,sequence,taken,source,frame,poll);
#else
        writer.Write(2); writer.Write(sequence); writer.Write(taken); writer.Write(source);
        writer.Write(mapping==IntPtr.Zero ? bytes.Length : UhdBytes);
        if(mapping==IntPtr.Zero) writer.Write(bytes);
#endif
        writer.Flush();
    }

    // A missing/failed getter is unknown, not zero. Do not invoke focus, set
    // a control value, send vendor commands or change the selected format.
    static void Snapshot(BinaryWriter writer, MediaCapture capture, bool has4k)
    {
        writer.Write(4);
        void Get(Func<double> read)
        {
            double value;
            try { value = read(); }
            catch (Exception) { value = double.NaN; }
            writer.Write(value);
        }
        Windows.Media.Devices.VideoDeviceController Device() => capture.VideoDeviceController;
        double Raw(Windows.Media.Devices.MediaDeviceControl control) =>
            control.TryGetValue(out double v) ? v : double.NaN;
        double Auto(Windows.Media.Devices.MediaDeviceControl control) =>
            control.TryGetAuto(out bool enabled) ? (enabled ? 1 : 0) : double.NaN;
        Get(() => Device().ZoomControl.Supported ? Device().ZoomControl.Value : double.NaN);
        Get(() => Device().ZoomControl.Supported ? Device().ZoomControl.Min : double.NaN);
        Get(() => Device().ZoomControl.Supported ? Device().ZoomControl.Max : double.NaN);
        Get(() => Raw(Device().Zoom));
        Get(() => Device().Zoom.Capabilities.Supported ? Device().Zoom.Capabilities.Min : double.NaN);
        Get(() => Device().Zoom.Capabilities.Supported ? Device().Zoom.Capabilities.Max : double.NaN);
        Get(() => Auto(Device().Focus));
        Get(() => Raw(Device().Focus));
        Get(() => Device().FocusControl.Supported ? (int)Device().FocusControl.Mode : double.NaN);
        Get(() => Device().FocusControl.Supported ? (int)Device().FocusControl.FocusState : double.NaN);
        Get(() => Auto(Device().Exposure));
        Get(() => Raw(Device().Exposure));
        Get(() => Device().ExposureControl.Supported ? (Device().ExposureControl.Auto ? 1 : 0) : double.NaN);
        Get(() => Device().ExposureControl.Supported ? Device().ExposureControl.Value.TotalMilliseconds : double.NaN);
        writer.Write(has4k ? 1d : 0d);
        writer.Flush();
    }

    // Narrow one-session trial. No arbitrary control values accepted on the pipe.
    // Only the previously observed [0,100] range and initial zero are eligible.
    sealed class ZoomLease : IDisposable
    {
        readonly Func<double> read;
        readonly Func<double,bool> write;
        readonly Action<string> save;
        readonly double step;
        bool armed;

        internal ZoomLease(Func<double> read,Func<double,bool> write,Action<string> save,double step)
        {
            this.read=read; this.write=write; this.save=save; this.step=step;
        }
        internal void Begin()
        {
            if (read()!=0 || !(step>0 && step<=15)) throw new InvalidOperationException();
            double raw=Math.Floor(15/step)*step;
            if (!(raw>0 && raw<=15)) throw new InvalidOperationException();
            save("original=0 step="+step+" target="+raw);
            armed=true;
            if (!write(raw)) throw new InvalidOperationException();
            double prior=-1;
            int repeats=0;
            var clock=Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<3000)
            {
                Thread.Sleep(150);
                double actual=read();
                if (!(actual>=0 && actual<=raw)) throw new InvalidOperationException();
                if (actual!=prior)
                {
                    save("transitionMs="+clock.ElapsedMilliseconds+" raw="+actual);
                    repeats=0;
                    prior=actual;
                }
                if (actual>0 && ++repeats>=4 && (actual==raw || clock.ElapsedMilliseconds>=2400))
                {
                    save("stable="+actual+" ms="+clock.ElapsedMilliseconds);
                    return;
                }
            }
            throw new InvalidOperationException("zoom did not settle");
        }
        internal void Restore()
        {
            for(int i=0;i<2;i++)
            {
                try
                {
                    if ((armed || read()!=0) && !write(0) && read()!=0) continue;
                    int atZero=0;
                    for (int j=0;j<12;j++)
                    {
                        Thread.Sleep(140);
                        atZero=read()==0 ? atZero+1 : 0;
                        if (atZero<4) continue;
                        save("restored=0");
                        armed=false;
                        return;
                    }
                }
                catch (Exception) { Thread.Sleep(80); }
            }
            throw new InvalidOperationException("zoom recovery");
        }
        public void Dispose() { if (armed) Restore(); }
    }

    static void TestZoom()
    {
        double raw=0;
        string state="";
        int ramp=0;
        using(var trial=new ZoomLease(()=>raw==15 && ramp++<2 ? 6 : raw,v=>{raw=v;return true;},s=>state=s,1))
        {
            trial.Begin();
            if(raw!=15 || ramp<6) throw new InvalidDataException();
        }
        if(raw!=0 || state!="restored=0") throw new InvalidDataException();
        bool refused=false;
        try
        {
            using(var trial=new ZoomLease(()=>raw,v=>{raw=v;return v==0;},s=>state=s,1)) trial.Begin();
        }
        catch(InvalidOperationException) { refused=true; }
        if(!refused || raw!=0 || state!="restored=0") throw new InvalidDataException();
        raw=20;
        try
        {
            using(var trial=new ZoomLease(()=>raw,v=>{raw=v;return true;},s=>state=s,1)) trial.Begin();
            throw new InvalidDataException();
        }
        catch(InvalidOperationException) { if(raw!=20) throw new InvalidDataException(); }
    }

    static ZoomLease Guard(MediaCapture capture,string id,bool recover)
    {
        var z=capture.VideoDeviceController.Zoom;
        var spec=z.Capabilities;
        if(!spec.Supported || spec.Min!=0 || spec.Max!=100) throw new NotSupportedException();
        string key;
        using(var hash=System.Security.Cryptography.SHA256.Create())
            key=BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(id)));
        const string path="zoom-state.log";
        if(recover)
        {
            var lines=File.ReadAllLines(path);
            if(lines.Length<2 || lines[0]!=key || !lines[1].StartsWith("original=0 ")) throw new InvalidOperationException();
        }
        else
        {
            using(var output=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write))) output.WriteLine(key);
        }
        return new ZoomLease(()=>z.TryGetValue(out double v) ? v : double.NaN,
            v=>z.TrySetValue(v),s=>File.AppendAllText(path,s+Environment.NewLine),spec.Step);
    }

    // Read only, no capture graph. The middle slot of IAMVideoProcAmp is intentionally unused.
    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices
    {
        [PreserveSig] int CreateClassEnumerator(ref Guid category, out System.Runtime.InteropServices.ComTypes.IEnumMoniker results,int flags);
    }
    [ComImport, Guid("C6E13360-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ReadAmp
    {
        [PreserveSig] int GetRange(int id,out int min,out int max,out int step,out int standard,out int caps);
        void UnusedSlot();
        [PreserveSig] int Get(int id,out int value,out int flags);
    }
    static string ProcAmp(string id)
    {
        var text=new StringBuilder();
        object factory=null,device=null;
        System.Runtime.InteropServices.ComTypes.IEnumMoniker entries=null;
        try
        {
            factory=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86")));
            var category=new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
            if(((Devices)factory).CreateClassEnumerator(ref category,out entries,0)!=0) return "AMP unavailable";
            var matches=new System.Runtime.InteropServices.ComTypes.IMoniker[1];
            while(entries.Next(1,matches,IntPtr.Zero)==0)
            {
                var m=matches[0];
                try
                {
                    m.GetDisplayName(null,null,out string name);
                    // DirectShow and WinRT can append different interface class GUIDs.
                    int end=id.LastIndexOf("#{",StringComparison.Ordinal);
                    if(end<=Usb.Length || !name.StartsWith("@device:pnp:"+id.Substring(0,end+2),
                        StringComparison.OrdinalIgnoreCase)) continue;
                    var iid=new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"); // IBaseFilter
                    m.BindToObject(null,null,ref iid,out device);
                    var amp=(ReadAmp)device;
                    string[] names={"Brightness","Contrast","Hue","Saturation","Sharpness","Gamma","ColorEnable",
                        "WhiteBalance","Backlight","Gain","DigitalMultiplier","DigitalMultiplierLimit","WhiteBalanceComponent","Powerline"};
                    foreach(int prop in new[]{0,1,2,3,4,5,6,7,8,9,10,11,13})
                    {
                        int a=amp.GetRange(prop,out int min,out int max,out int step,out int standard,out int caps);
                        int b=amp.Get(prop,out int value,out int flags);
                        string range=a==0 ? $"min={min} max={max} step={step} default={standard} caps={caps}" : $"rangeHr={a:X8}";
                        string current=b==0 ? $"raw={value} flags={flags}" : $"readHr={b:X8}";
                        text.AppendLine($"AMP {names[prop]} {current} {range}");
                    }
                    return text.ToString();
                }
                finally { Marshal.ReleaseComObject(m); }
            }
            return "AMP no exact device match";
        }
        catch(Exception ex) { return text.ToString()+"AMP unavailable hr="+ex.HResult.ToString("X8"); }
        finally
        {
            if(device!=null) Marshal.ReleaseComObject(device);
            if(entries!=null) Marshal.ReleaseComObject(entries);
            if(factory!=null) Marshal.ReleaseComObject(factory);
        }
    }

    static void Report(BinaryWriter writer,string report)
    {
        byte[] bytes=System.Text.Encoding.ASCII.GetBytes(report);
        if(bytes.Length<1 || bytes.Length>32768) throw new InvalidDataException();
        writer.Write(7); writer.Write(bytes.Length); writer.Write(bytes); writer.Flush();
    }

    static string Inventory(MediaCapture capture)
    {
        var result=new StringBuilder();
        foreach(var src in capture.FrameSources.Values.Where(s=>s.Info.SourceKind==MediaFrameSourceKind.Color))
        foreach(var group in src.SupportedFormats.Where(f=>f.VideoFormat!=null)
            .GroupBy(f=>f.VideoFormat.Width+"x"+f.VideoFormat.Height+" "+f.Subtype))
            result.AppendLine("FORMAT "+src.Info.MediaStreamType+" "+group.Key+" fps="+
                string.Join(",",group.Select(f=>f.FrameRate.Numerator+"/"+f.FrameRate.Denominator)));
        var controller=capture.VideoDeviceController;
        string Try(Func<object> read)
        {
            try { return Convert.ToString(read(),CultureInfo.InvariantCulture) ?? "?"; }
            catch(Exception) { return "?"; }
        }
        foreach(var prop in typeof(VideoDeviceController).GetProperties().OrderBy(p=>p.Name))
        {
            if(prop.Name=="Id" || !prop.CanRead) continue;
            object item;
            try { item=prop.GetValue(controller); }
            catch(Exception) { item=null; }
            var c=item as MediaDeviceControl;
            if(c!=null)
            {
                result.AppendLine("CONTROL "+prop.Name+" supported="+Try(()=>c.Capabilities.Supported)+
                    " raw="+Try(()=>c.TryGetValue(out double v)?(object)v:"?")+
                    " min="+Try(()=>c.Capabilities.Min)+" max="+Try(()=>c.Capabilities.Max)+
                    " step="+Try(()=>c.Capabilities.Step)+" default="+Try(()=>c.Capabilities.Default)+
                    " autoSupported="+Try(()=>c.Capabilities.AutoModeSupported)+
                    " auto="+Try(()=>c.TryGetAuto(out bool v)?(object)v:"?"));
                continue;
            }
            var line="DEVICE "+prop.Name;
            if(item==null) line+=" ?";
            else if(prop.PropertyType.IsEnum) line+=" "+item;
            else
            {
                var fields=prop.PropertyType.GetProperties().Where(p=>p.CanRead &&
                    (p.PropertyType.IsEnum || p.PropertyType.IsPrimitive || p.PropertyType==typeof(TimeSpan) ||
                     p.Name.StartsWith("Supported"))).OrderByDescending(p=>p.Name=="Supported" || p.Name=="IsSupported");
                foreach(var field in fields)
                {
                    string value=Try(()=>{
                        var raw=field.GetValue(item);
                        var list=raw as System.Collections.IEnumerable;
                        return list==null ? raw : string.Join(",",list.Cast<object>().Take(32));
                    });
                    line+=" "+field.Name+"="+value;
                    if((field.Name=="Supported" || field.Name=="IsSupported") && value=="False") break;
                }
            }
            result.AppendLine(line);
        }
        result.AppendLine("DEVICE Powerline "+Try(()=>controller.TryGetPowerlineFrequency(out PowerlineFrequency v)?(object)v:"?"));
        return result.ToString();
    }

    static async Task Open(NamedPipeClientStream pipe, BinaryWriter writer, bool diagnostics,string mode,int fps)
    {
        stage = 1;
#if NIGHT_WATCH
        bool tail=JointWire.NightFps(mode)==fps && fps>0;
        if(!tail || diagnostics || W!=3840 || H!=2160) throw new InvalidDataException();
#else
        bool tail=mode=="Tail60" || mode=="TailUhd60";
#endif
        var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        var names=devices.Select(d=>d.Name).ToArray();
        var ids=devices.Select(d=>d.Id).ToArray();
        int index=tail ? PickTail(names,ids,Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) : Pick(names,ids);
        if (index < 0) throw new InvalidOperationException();
        string id = devices[index].Id;
        stage = 2;
        using (var capture = new MediaCapture())
        {
            await capture.InitializeAsync(new MediaCaptureInitializationSettings {
                VideoDeviceId = id, StreamingCaptureMode = StreamingCaptureMode.Video,
                SharingMode = MediaCaptureSharingMode.ExclusiveControl, MemoryPreference = MediaCaptureMemoryPreference.Cpu
            });
            stage = 3;
            if (!string.Equals(id,capture.MediaCaptureSettings.VideoDeviceId,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();
            if (mode=="RateProbe")
            {
                Report(writer,Inventory(capture)+ProcAmp(id));
                return;
            }
            var sources = capture.FrameSources.Values.Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color &&
                (s.Info.MediaStreamType == MediaStreamType.VideoRecord || s.Info.MediaStreamType == MediaStreamType.VideoPreview))
                .OrderByDescending(s => s.Info.MediaStreamType == MediaStreamType.VideoRecord);
            var source = sources.FirstOrDefault(s => s.SupportedFormats.Any(f =>
                Size(f,W,H) && Rate(f,fps) && Encoding(f.Subtype) != 0));
            if (source == null) throw new NotSupportedException();
            var formats = source.SupportedFormats;
            int flags = (formats.Any(f => Size(f,W,H) && Rate(f,60)) ? 1 : 0)
                      | (formats.Any(f => Size(f,1920,1080) && Rate(f,30)) ? 2 : 0)
                      | (formats.Any(f => Size(f,1920,1080) && Rate(f,60)) ? 4 : 0);
            var options = formats.Where(f => Size(f,W,H) && Rate(f,fps) && Encoding(f.Subtype) > 0)
                                 .OrderBy(f => Encoding(f.Subtype));
            stage = 4;
            await source.SetFormatAsync(options.First());
            using (var next = new AutoResetEvent(false))
            using (var reader = await capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Bgra8))
            {
                reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
                void Arrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
                {
                    try { next.Set(); } catch (ObjectDisposedException) { }
                }
                reader.FrameArrived += Arrived;
                stage = 5;
                if (await reader.StartAsync() != MediaFrameReaderStartStatus.Success)
                    throw new InvalidOperationException();
                var data = mapping==IntPtr.Zero ? new byte[W*H*4] : Array.Empty<byte>();
                ZoomLease zoom=null;
                try
                {
                    var f = source.CurrentFormat;
                    if (!Size(f,W,H) || !Rate(f,fps) || Encoding(f.Subtype) == 0) throw new InvalidDataException();
#if JOINT_WATCH
                    var wire=new JointWire(BorrowedFrame.Describe(f),fps);
                    var exposure=new ExposureReader();
                    VideoDeviceController controller=null;
                    bool controllerChecked=false;
#endif
                    if (mode=="ZoomTrial" || mode=="ZoomReturn")
                    {
                        stage=8;
                        zoom=Guard(capture,id,mode=="ZoomReturn");
                        if(mode=="ZoomTrial") zoom.Begin(); else zoom.Restore();
                    }
                    if(mode=="Rate60Lights")
                    {
                        // Free play starts with the first frame. Skip the timed reader benchmark.
                        Report(writer,"READER benchmark=skipped");
                    }
                    else if(mode.StartsWith("Rate",StringComparison.Ordinal))
                    {
                        // Independent reader-only interval before the BGRA pipe and model run.
                        var timer=Stopwatch.StartNew();
                        long initial=-1,last=-1;
                        int total=0,repeat=0,missing=0;
                        while(timer.ElapsedMilliseconds<2200)
                        {
                            if(!next.WaitOne(50)) continue;
                            using(var sample=reader.TryAcquireLatestFrame())
                            {
                                if(sample==null) continue;
                                long t=sample.SystemRelativeTime?.Ticks ?? -1;
                                if(t<0) { missing++; continue; }
                                if(t==last) { repeat++; continue; }
                                if(t<last) throw new InvalidDataException();
                                if(initial<0) initial=t;
                                last=t;
                                total++;
                            }
                        }
                        Report(writer,string.Format(CultureInfo.InvariantCulture,
                            "READER samples={0} repeatTime={1} missingTime={2} rateHz={3:F2}",
                            total,repeat,missing,last>initial ? (total-1)*1e7/(last-initial) : 0));
                    }
                    Ready(writer,Encoding(f.Subtype),flags,formats.Count,(int)f.FrameRate.Numerator,(int)f.FrameRate.Denominator);
                    stage = 6;
                    var buffer = mapping==IntPtr.Zero ? new Windows.Storage.Streams.Buffer((uint)data.Length) : null;
                    long seq = 0, prior = -1;
                    var live = Stopwatch.StartNew();
                    while (live.Elapsed.TotalSeconds < (tail ? 380 : mode=="Rate60Lights" ? 210 : 60))
                    {
#if JOINT_WATCH
                        stage=28;
                        int request=RequestFrame(pipe,wire);
#else
                        int request = RequestFrame(pipe);
#endif
                        if (request == 0) break;
                        if(mapping!=IntPtr.Zero && data.Length!=0)
                        {
                            Array.Clear(data,0,data.Length);
                            data=Array.Empty<byte>();
                            buffer=null;
                        }
                        if (request == 3 && diagnostics)
                        {
                            Snapshot(writer,capture,formats.Any(item => Size(item,3840,2160) && Rate(item,30)));
                            continue;
                        }
                        if (request != 1) throw new EndOfStreamException();
                        var wait = Stopwatch.StartNew();
                        while (true)
                        {
#if JOINT_WATCH
                            stage=20;
                            if(!next.WaitOne(wire.WaitMs(wait.ElapsedMilliseconds))) continue;
                            wire.WaitMs(wait.ElapsedMilliseconds);
                            stage=21;
#else
                            if (wait.ElapsedMilliseconds > 2500) throw new TimeoutException();
                            if (!next.WaitOne(100)) continue;
#endif
                            using (var frame = reader.TryAcquireLatestFrame())
                            {
                                if (frame != null)
                                {
                                    long taken = Stopwatch.GetTimestamp();
#if JOINT_WATCH
                                    stage=22;
                                    var current=BorrowedFrame.Describe(source.CurrentFormat);
                                    wire.CheckFormat(current,ConvertedFormat(frame.Format));
                                    stage=23;
                                    long? stamp=frame.SystemRelativeTime?.Ticks;
                                    if(stamp<0 || stamp<prior) throw new InvalidDataException();
                                    long time=stamp??-1;
                                    var info=new FrameInfo(current,stamp,
                                        wire.Measuring ? ExposureReader.ReadFrame(frame) : default);
                                    stage=24;
#else
                                    long time = frame.SystemRelativeTime?.Ticks ?? -1;
                                    if (time >= 0 && time == prior) continue;
#endif
                                    if (time >= 0 && time < prior) throw new InvalidDataException();
                                    using (var bmp = frame.VideoMediaFrame?.SoftwareBitmap)
                                    {
                                        if (bmp == null || bmp.PixelWidth != W || bmp.PixelHeight != H ||
                                            bmp.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                                            !Size(frame.Format,W,H)) throw new InvalidDataException();
                                        StageBitmap(bmp,buffer,data);
                                    }
#if JOINT_WATCH
                                    if(time>=0) prior=time;
                                    PollResult? poll=null;
                                    if(wire.Measuring)
                                    {
                                        stage=25;
                                        if(!controllerChecked)
                                        {
                                            try { controller=capture.VideoDeviceController; }
                                            catch(Exception e) when(JointWire.Unavailable(e)) { }
                                            controllerChecked=true;
                                        }
                                        long started=JointWire.ClockUs(Stopwatch.GetTimestamp());
                                        if(controller!=null && exposure.TryReadControls(controller,started,out var snapshot))
                                            poll=new PollResult(fps,started,JointWire.ClockUs(Stopwatch.GetTimestamp()),snapshot);
                                    }
                                    stage=26;
                                    Emit(writer,++seq,taken,time,data,wire,info,poll);
#else
                                    prior = time;
                                    Emit(writer,++seq,taken,time,data);
#endif
                                    break;
                                }
                            }
                        }
                    }
                }
#if JOINT_WATCH
                catch(Exception error)
                {
                    // StopAsync may also fail. Report the original operation.
                    failureStage=stage;
                    failureCode=error.HResult;
                    throw;
                }
#endif
                finally
                {
#if JOINT_WATCH
                    stage=27;
#endif
                    Array.Clear(data,0,data.Length);
                    reader.FrameArrived -= Arrived;
                    try { zoom?.Dispose(); }
                    finally { await reader.StopAsync(); }
                }
            }
        }
        stage = 7;
    }

    // Synthetic checks exercise the same pipe without calling any WinRT capture API.
    // Only the synthetic guide feed uses a local high-resolution timer. No
    // machine timer-resolution changes. Do not accumulate request time per tick.
    [DllImport("kernel32.dll", EntryPoint="CreateWaitableTimerExW", ExactSpelling=true)]
    static extern SafeWaitHandle GuideTimer(IntPtr attributes, IntPtr name, uint flags, uint access);
    [DllImport("kernel32.dll")]
    static extern bool SetWaitableTimer(SafeWaitHandle handle, ref long due, int period,
        IntPtr callback, IntPtr context, bool resume);
    [DllImport("kernel32.dll")]
    static extern uint WaitForSingleObject(SafeWaitHandle handle, uint ms);
    static void Pattern(string mode, NamedPipeClientStream pipe, BinaryWriter writer,int fps)
    {
        string device=TailUsb+@"one#{e5323777-f976-4f5b-9b55-b94699c46e44}\global";
        if(PickTail(new[]{Name,TailName},new[]{Usb+"one",device},"ONE")!=1 ||
           PickTail(new[]{TailName},new[]{Usb+"one"},"one")!=-1 ||
           PickTail(new[]{Name},new[]{device},"one")!=-1 ||
           PickTail(new[]{TailName},new[]{device},"other")!=-1 ||
           PickTail(new[]{TailName,TailName},new[]{device,device},"one")!=-1 ||
           Pick(new[]{TailName},new[]{device})!=-1) throw new InvalidOperationException();
        if (Pick(new[]{Name},new[]{Usb+"one"}) != 0 ||
            Pick(new[]{Name,Name},new[]{Usb+"one",Usb+"two"}) != -1 ||
            Pick(new[]{Name},new[]{"other"}) != -1 ||
            Pick(new[]{"other"},new[]{Usb+"one"}) != -1 ||
            Pick(new[]{"other",Name},new[]{Usb+"one",Usb+"two"}) != 1) throw new InvalidOperationException();
        if(mode=="PatternProbe") { Report(writer,"FORMAT simulated"); return; }
        Ready(writer,1,7,5,fps,1);
        var data = new byte[W*H*4];
        for (int i=0; i<data.Length; i+=4)
        {
            data[i+((i/4%W)<W/2 ? 0 : 2)] = 255;
            if (i/4/W < H/2) data[i+1] = 128;
            data[i+3] = 255;
        }
        long n = 0;
        using (var bitmap=mode=="PatternBenchRate60" || pending!=IntPtr.Zero ? new SoftwareBitmap(BitmapPixelFormat.Bgra8,W,H,BitmapAlphaMode.Ignore) : null)
        using (var timer = mode=="PatternGuideRate60" || mode=="PatternUhdRate60" || mode=="PatternBenchRate60" ? GuideTimer(IntPtr.Zero,IntPtr.Zero,2,0x100002) : null)
        {
        var staging=bitmap!=null && mapping==IntPtr.Zero ? new Windows.Storage.Streams.Buffer(UhdBytes) : null;
        if(bitmap!=null)
        {
            WithPlane(bitmap,BitmapBufferAccessMode.Write,(start,stride)=>{
                for(int y=0;y<H;y++) Marshal.Copy(data,y*RowBytes,IntPtr.Add(start,y*stride),RowBytes);
            });
            if(mapping!=IntPtr.Zero) data=Array.Empty<byte>();
        }
        long origin=Stopwatch.GetTimestamp(), slot=0;
        while (true)
        {
            int request = RequestFrame(pipe);
            if (request == 3 && mode == "PatternOptics")
            {
                writer.Write(4);
                for (int i=0;i<14;i++) writer.Write(double.NaN);
                writer.Write(0d); writer.Flush();
                continue;
            }
            if (request != 1) break;
            if (mode == "Hang") Thread.Sleep(10000);
            if (mode == "BadSize")
            {
                writer.Write(2); writer.Write(1L); writer.Write(Stopwatch.GetTimestamp());
                writer.Write(-1L); writer.Write(int.MaxValue); writer.Flush();
                return;
            }
            if(timer==null) Thread.Sleep(fps==30 ? 30 : 1000/fps);
            else
            {
                long now=Stopwatch.GetTimestamp()-origin;
                slot=Math.Max(slot+1,now*fps/Stopwatch.Frequency+1);
                long due=-Math.Max(1,(slot*Stopwatch.Frequency/fps-now)*10000000/Stopwatch.Frequency);
                if(timer.IsInvalid || !SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false) ||
                    WaitForSingleObject(timer,1000)!=0) throw new InvalidOperationException();
            }
            ++n;
            long taken=Stopwatch.GetTimestamp();
            if(bitmap!=null && mode=="PatternBenchRate60")
            {
                WithPlane(bitmap,BitmapBufferAccessMode.ReadWrite,(start,stride)=>{
                    Marshal.WriteInt64(start,0,taken);
                    Marshal.WriteInt64(start,2159*stride+RowBytes-8,taken);
                    Marshal.WriteInt64(start,1080*stride+1600*4,taken);
                    Marshal.WriteInt64(start,1080*stride+2240*4,taken);
                    Marshal.WriteByte(start,8,(byte)n);
                    for(int y=960;y<1200;y++)
                        Marshal.WriteByte(start,stride*y+4*(1500+y%128)+1,(byte)(n+y));
                });
            }
            if(bitmap!=null)
            {
                if(mapping!=IntPtr.Zero && data.Length!=0) { data=Array.Empty<byte>(); staging=null; }
                StageBitmap(bitmap,staging,data);
            }
            Emit(writer,n,taken,n*10000000/fps,data);
        }
        }
    }

    [MTAThread]
    static int Main(string[] args)
    {
        if (args.Length != 3 || !args[0].StartsWith("rptiny-") ||
            !Guid.TryParseExact(args[0].Substring(7),"N",out _) || !uint.TryParse(args[1],out var parent)) return 65;
        try
        {
            using (var pipe = new NamedPipeClientStream(".",args[0],PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification))
            {
                pipe.Connect(4000);
                if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out uint actual) || actual != parent) return 66;
                using (var writer = new BinaryWriter(pipe))
                {
                    writer.Write(Hello); writer.Write(Stopwatch.Frequency); writer.Flush();
                    string mode = args[2];
#if NIGHT_WATCH
                    int fps=JointWire.NightFps(mode);
                    if(fps==0) return 67;
                    W=3840; H=2160;
#else
                    bool rates=mode=="Rate30" || mode=="Rate60" || mode=="Rate60Lights" || mode=="Rate120";
                    bool simulated=mode=="PatternRate30" || mode=="PatternRate60" || mode=="PatternRate120" || mode=="PatternGuideRate60" || mode=="PatternUhdRate60" || mode=="PatternBenchRate60";
                    int fps=mode=="Rate60Lights" ? 60 : (rates || simulated) ? int.Parse(mode.Substring(mode.IndexOf("Rate")+4)) : 30;
                    bool tail=mode=="Tail60" || mode=="TailUhd60";
                    if(tail) fps=60;
                    if (rates || simulated || tail) { W=1920; H=1080; }
                    if (mode=="Optics1080" || mode=="Pattern1080" || mode=="ZoomTrial" || mode=="ZoomReturn")
                    { W=1920; H=1080; }
                    if (mode=="Optics2160" || mode=="Pattern2160" || mode=="TailUhd60" || mode=="PatternUhdRate60" || mode=="PatternBenchRate60") { W=3840; H=2160; }
                    bool diagnostics = mode=="OpticsVideo" || mode=="Optics1080" || mode=="Optics2160" ||
                        mode=="ZoomTrial" || mode=="ZoomReturn";
#endif
                    int command=pipe.ReadByte();
#if JOINT_WATCH
                    if (JointWire.Accepts(mode,command))
#else
                    if ((command==11 && mode=="PatternBenchRate60") || (command==12 && mode=="TailUhd60") ||
                        (command==13 && mode=="PatternUhdRate60") || (command==14 && mode=="TailUhd60"))
#endif
                    {
                        using(var reader=new BinaryReader(pipe,System.Text.Encoding.UTF8,true))
                        using(var file=new SafeFileHandle(new IntPtr(reader.ReadInt64()),true))
                            mapping=MapViewOfFile(file,2,0,0,(UIntPtr)(3*SlotBytes));
                        if(mapping==IntPtr.Zero) return 68;
#if !JOINT_WATCH
                        if(command==13 || command==14) { pending=mapping; mapping=IntPtr.Zero; }
#endif
                    }
#if JOINT_WATCH
                    else return 67;
#else
                    else if (command != (mode=="TailUhd60" ? 10 : tail ? 9 : mode=="RateProbe" ? 7 : rates ? 8 : mode=="ZoomTrial" ? 5 : mode=="ZoomReturn" ? 6 : diagnostics ? 3 : mode == "TinyVideo" ? 2 : 1)) return 67;
#endif
                    try
                    {
#if NIGHT_WATCH
                        Open(pipe,writer,false,mode,fps).GetAwaiter().GetResult();
#else
                        if (mode=="Pattern1080") TestZoom();
                        if (tail || mode=="TinyVideo" || diagnostics || rates || mode=="RateProbe")
                            Open(pipe,writer,diagnostics || rates,mode,fps).GetAwaiter().GetResult();
                        else if (mode == "Pattern" || mode == "PatternOptics" || mode=="Pattern1080" || mode=="Pattern2160" ||
                            simulated || mode=="PatternProbe" || mode == "Hang" || mode == "BadSize")
                            Pattern(args[2],pipe,writer,fps);
                        else return 68;
#endif
                    }
                    catch (Exception error)
                    {
#if JOINT_WATCH
                        writer.Write(-1);
                        writer.Write(failureStage==0 ? stage : failureStage);
                        writer.Write(failureStage==0 ? error.HResult : failureCode);
                        writer.Flush();
#else
                        writer.Write(-1); writer.Write(stage); writer.Write(error.HResult); writer.Flush();
#endif
                        return 70;
                    }
                    finally
                    {
                        var view=mapping!=IntPtr.Zero ? mapping : pending;
                        if(view!=IntPtr.Zero && !UnmapViewOfFile(view)) throw new InvalidOperationException();
                    }
                    writer.Write(3); writer.Flush();
                }
            }
            return 0;
        }
        catch { return 71; }
    }
}
