using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.Natural;

// RFE1 augments the existing joint receipt with eye centers in the verified
// full-size frame. One replaceable pair, no image queue or coordinate history.
internal sealed class TailEyeFeed
{
    internal const int Bytes=32,W=240,H=132,Length=W*H*4;
    internal readonly record struct Stats(bool Valid,double Score,double Width,double Luma,double Contrast,double Edge);
    private readonly object gate=new();
    private readonly byte[] left=new byte[Length],right=new byte[Length];
    private Stats ls,rs;
    private long stamp;
    private bool closed;

    internal void Publish(long sequence,Reading reading,Optics optics,byte[] pixels,byte[] ticket)
    {
        if(ticket.Length!=Bytes || BitConverter.ToInt64(ticket)!=sequence ||
            BitConverter.ToInt64(ticket,8)!=reading.At || pixels.Length!=1920*1080*4)
            throw new InvalidDataException("eye frame ticket");
        Stats Crop(int side,byte[] target)
        {
            int x=BitConverter.ToInt32(ticket,16+side*8),y=BitConverter.ToInt32(ticket,20+side*8);
            double Measure(int i)=>BitConverter.ToDouble(optics.Buffer,(7+7*side+i)*8);
            double width=Measure(0),luma=Measure(3);
            if(x==-1 && y==-1 && luma==-1) { Array.Clear(target); return default; }
            if(!reading.Found || x is <0 or >=1920 || y is <0 or >=1080 || !(luma>=0 && width>=4))
                throw new InvalidDataException("eye patch bounds");
            if(reading.Values[side]<0 || x<W/2 || y<H/2 || x>1920-W/2 || y>1080-H/2 || width>W)
            {
                Array.Clear(target);
                return default;
            }
            for(int row=0;row<H;row++)
                Buffer.BlockCopy(pixels,((y-H/2+row)*1920+x-W/2)*4,target,row*W*4,W*4);
            return new(true,reading.Values[side]/100,width,luma,Measure(4),Measure(6));
        }
        lock(gate)
        {
            if(closed) return;
            stamp=0;
            ls=Crop(0,left);
            rs=Crop(1,right);
            stamp=reading.At;
        }
    }

    internal long Take(long now,byte[] a,byte[] b,out Stats l,out Stats r)
    {
        lock(gate)
        {
            long at=stamp;
            l=r=default;
            if(at==0) return 0;
            if(at>now || Stopwatch.GetElapsedTime(at,now).TotalMilliseconds>150)
            {
                Clear();
                return -1;
            }
            left.CopyTo(a,0);
            right.CopyTo(b,0);
            l=ls; r=rs;
            Clear();
            return at;
        }
    }
    private void Clear()
    {
        stamp=0;
        ls=rs=default;
        Array.Clear(left);
        Array.Clear(right);
    }
    internal void Close() { lock(gate) { closed=true; Clear(); } }

    internal static void Check()
    {
        static void Require(bool ok) { if(!ok) throw new InvalidDataException("eye detail test"); }
        var sample=new TailEyeFeed();
        var input=new byte[1920*1080*4];
        var optics=new Optics(true,true);
        var ticket=new byte[Bytes];
        var a=new byte[Length]; var b=new byte[Length];
        long at=Stopwatch.GetTimestamp();
        var reading=new Reading(at,true,[81,12,0,0,0]);
        BitConverter.TryWriteBytes(ticket.AsSpan(),1L);
        BitConverter.TryWriteBytes(ticket.AsSpan(8),at);
        for(int i=0;i<2;i++)
        {
            int x=i==0 ? 1210 : 680;
            BitConverter.TryWriteBytes(ticket.AsSpan(16+8*i),x);
            BitConverter.TryWriteBytes(ticket.AsSpan(20+8*i),500);
            input[(500*1920+x)*4+i]=255;
            int j=7+i*7;
            BitConverter.TryWriteBytes(optics.Buffer.AsSpan(j*8),130d);
            BitConverter.TryWriteBytes(optics.Buffer.AsSpan((j+3)*8),113d-i*20);
            BitConverter.TryWriteBytes(optics.Buffer.AsSpan((j+6)*8),31d-i*10);
        }
        void Reject(long n)
        {
            try { sample.Publish(n,reading,optics,input,ticket); }
            catch(InvalidDataException) { return; }
            throw new InvalidDataException("eye invalid accepted");
        }
        Reject(2);
        ticket[8]^=1; Reject(1); ticket[8]^=1;
        sample.Publish(1,reading,optics,input,ticket);
        Require(sample.Take(at,a,b,out var l,out var r)==at && l.Valid && r.Valid &&
            l.Score==.81 && r.Score==.12 && l.Luma==113 && r.Edge==21);
        int mid=(W*H/2+W/2)*4;
        Require(a[mid]==255 && a[mid+1]==0 && b[mid]==0 && b[mid+1]==255);
        Require(sample.Take(at,a,b,out _,out _)==0 && !sample.left.Any(v=>v!=0));
        sample.Publish(1,reading,optics,input,ticket);
        Require(sample.Take(at+Stopwatch.Frequency,a,b,out _,out _)==-1);
        BitConverter.TryWriteBytes(ticket.AsSpan(16),1920);
        Reject(1);
        BitConverter.TryWriteBytes(ticket.AsSpan(16),100);
        sample.Publish(1,reading,optics,input,ticket);
        Require(sample.Take(at,a,b,out l,out r)==at && !l.Valid && r.Valid && !a.Any(v=>v!=0));
        sample.Close();
        sample.Publish(1,reading,optics,input,ticket);
        Require(sample.Take(at,a,b,out _,out _)==0);
        Console.WriteLine("PASS RFE1 same-frame eyes, side, raw scores, bounds, stale and cleanup");
    }
}

internal sealed class TailEyePanel
{
    private sealed class Card
    {
        internal readonly byte[] Bytes=new byte[TailEyeFeed.Length];
        private readonly WriteableBitmap bitmap=new(TailEyeFeed.W,TailEyeFeed.H,96,96,PixelFormats.Bgr32,null);
        private readonly Image eye=new() { Stretch=Stretch.Uniform,Margin=new Thickness(4,8,4,8) };
        private readonly TextBlock score=Text(29),quality=Text(18);
        private readonly Border level=new() { Height=8,CornerRadius=new CornerRadius(4),
            RenderTransform=new ScaleTransform(0,1) };
        internal readonly Border Root=new() { CornerRadius=new CornerRadius(14),Padding=new Thickness(12),
            Margin=new Thickness(6),Background=new SolidColorBrush(Color.FromRgb(23,40,60)) };
        private static TextBlock Text(double size)=>new() { FontSize=size,Foreground=Brushes.White,
            TextAlignment=TextAlignment.Center,Margin=new Thickness(0,4,0,4),TextWrapping=TextWrapping.Wrap };
        internal Card(string label,Brush accent)
        {
            var grid=new Grid();
            void Add(UIElement el,bool expand=false)
            {
                Grid.SetRow(el,grid.RowDefinitions.Count);
                grid.RowDefinitions.Add(new RowDefinition { Height=expand?new GridLength(1,GridUnitType.Star):GridLength.Auto });
                grid.Children.Add(el);
            }
            var header=Text(24);
            header.Text=label;
            header.Foreground=level.Background=accent;
            Add(header); Add(eye,true); Add(score);
            Add(new Border { Background=Brushes.DarkSlateGray,Child=level,Margin=new Thickness(6,6,6,9) });
            Add(quality);
            Root.Child=grid;
            Draw(default);
        }
        internal void Draw(TailEyeFeed.Stats s)
        {
            if(!s.Valid) Array.Clear(Bytes);
            bitmap.WritePixels(new Int32Rect(0,0,TailEyeFeed.W,TailEyeFeed.H),Bytes,TailEyeFeed.W*4,0);
            Array.Clear(Bytes);
            eye.Source=s.Valid?bitmap:null;
            score.Text=s.Valid?$"闭眼分数   {s.Score:F3}":"等待有效画面";
            ((ScaleTransform)level.RenderTransform).ScaleX=s.Valid ? s.Score : 0;
            quality.Text=s.Valid ? $"眼宽 {s.Width:F0} px     亮度 {s.Luma:F0}\n对比度 {s.Contrast:F1}     边缘强度 {s.Edge:F1}" :
                "眼宽 —     亮度 —\n对比度 —     边缘强度 —";
        }
    }
    private readonly Card left=new("左眼",Brushes.Aquamarine),right=new("右眼",Brushes.LightSkyBlue);
    internal readonly UniformGrid Root=new() { Columns=2,Rows=1,Visibility=Visibility.Collapsed };
    private long last;
    internal TailEyePanel() { Root.Children.Add(left.Root); Root.Children.Add(right.Root); }
    internal void Clear()
    {
        left.Draw(default);
        right.Draw(default);
        last=0;
    }
    internal void Draw(TailEyeFeed feed,long now)
    {
        long at=feed.Take(now,left.Bytes,right.Bytes,out var l,out var r);
        if(at>0) { left.Draw(l); right.Draw(r); last=at; }
        else if(at<0 || (last!=0 && Stopwatch.GetElapsedTime(last,now).TotalMilliseconds>150)) Clear();
    }
    internal void CheckLayout()
    {
        Root.Visibility=Visibility.Visible;
        left.Draw(new(true,.812,124,122,35.5,34.1));
        right.Draw(new(true,.084,137,92,30.4,22.1));
        var size=new Size(800,420);
        Root.Measure(size);
        Root.Arrange(new Rect(size));
        if(left.Root.ActualWidth<370 || right.Root.ActualHeight<380 ||
            left.Root.ActualHeight>size.Height || right.Root.ActualWidth>size.Width/2)
            throw new InvalidDataException("eyes layout");
        Clear();
        Root.Visibility=Visibility.Collapsed;
    }
}
