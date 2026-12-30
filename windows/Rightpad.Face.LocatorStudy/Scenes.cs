using System.Runtime.InteropServices;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.Demonstration
{
    internal static class FrameBridge { internal const int Reduced=1920*1080*4; }
}

namespace Rightpad.Face.EyeActions
{
    // Only the four procedural drawings. No path or pixel input from outside.
    internal readonly record struct Scene(string Group,int Pose,double Scale=1,int X=0,int Y=0,
        double Width=1,int Cover=0,bool Shade=false);
    internal sealed class Scenes : IDisposable
    {
        internal const int FixedLength=54;
        private readonly byte[][] pictures=new byte[4][];
        private readonly byte[] buffer=new byte[FrameBridge.Reduced];
        internal Scenes(string folder)
        {
            var reduced=new byte[FrameBridge.Reduced];
            for(int i=0;i<pictures.Length;i++)
            {
                var raw=DrawnFace.Create(folder,i);
                try { PixelKernel.Reduce(raw,reduced); pictures[i]=new PixelKernel().Rotate(reduced); }
                finally { Array.Clear(raw); Array.Clear(reduced); }
            }
        }

        internal static IEnumerable<Scene> Sequence()
        {
            int[] poses=[0,0,0,0,0,3,3,3,3,0,0,0,0,1,1,1,0,0,0,0,2,2,2,0,0,0];
            foreach(var view in new[]{new Scene("normal",0),new("side",0,.8,120,90,Shade:true),
                new("close",0,1.25,-60,-30),new("clipped",0,1.75,0,-220),
                new("narrow",0,.9,0,0,.59),new("small",0,.28),new("occluded",0,1,0,0,1,560,true)})
            {
                yield return new("reset",-1);
                yield return new("reset",-1);
                foreach(var pose in poses) yield return view with {Pose=pose};
            }
            // Keep the starting position, change only one geometric factor per sweep.
            foreach(bool open in new[]{false,true})
            foreach(string kind in new[]{"shift","occlusion","toward","away","edge","turn"})
            {
                yield return new("reset",-1);
                yield return new("reset",-1);
                string group=open?kind+"-open":kind;
                for(int i=0;i<=40;i++)
                {
                    double t=(20-Math.Abs(20-i))/20d;
                    int pose=!open && i%10 is 6 or 7 or 8 ? 3:0;
                    yield return kind switch {
                        "shift"=>new(group,pose,X:i%8<4?0:40+2*i),
                        "occlusion"=>new(group,pose,Cover:840-(int)(460*t)),
                        "toward"=>new(group,pose,1+t,Y:-(int)(280*t)),
                        "away"=>new(group,pose,1-.94*t),
                        "edge"=>new(group,pose,X:(int)(1090*t)),
                        _=>new(group,pose,Width:1-.72*t)
                    };
                }
            }
            // Use the near-field scale from step 10.6, including
            // the two abrupt changes of framing, then change the eyes alone.
            foreach(bool open in new[]{false,true})
            {
                yield return new("reset",-1);
                yield return new("reset",-1);
                foreach(int dx in new[]{0,-165,215})
                foreach(int pose in new[]{0,0,0,3,3,3,0,0,0,1,0,2,0,0})
                    yield return new(open?"near-open":"near",open?0:pose,1.75,dx,-220);
            }
            // Blank separators remove the track from the preceding scene.
            // Hold the width at the two frames around the first missed mesh
            // in the moving-width sweep. Both sets start with open eyes.
            foreach(int index in new[]{0,15,16})
            foreach(bool open in new[]{false,true})
            {
                yield return new("reset",-1);
                yield return new("reset",-1);
                string group="fixed"+index+(open?"-open":"");
                for(int i=0;i<index;i++)yield return new(group,0,Width:1-.72*(i/20d));
                for(int j=0;j<FixedLength;j++)
                {
                    int pose=!open && j%12 is >=6 and <=9?3:0;
                    yield return new(group,pose,Width:1-.72*(index/20d));
                }
            }
            yield return new("reset",-1);
            yield return new("reset",-1);
            for(int i=0;i<4;i++)
            {
                for(int j=0;j<8;j++)yield return new("return",0,X:i*18);
                for(int j=0;j<2;j++)yield return new("gap",-1);
            }
            for(int j=0;j<12;j++)yield return new("pair",-2);
            for(int j=0;j<4;j++)yield return new("reset",-1);
        }

        internal byte[] Render(Scene s)
        {
            if(s.Pose==-1) MemoryMarshal.Cast<byte,uint>(buffer.AsSpan()).Fill(0xff000000);
            else if(s.Pose==-2)
            {
                for(int y=0;y<1080;y++)
                {
                    var row=pictures[0].AsSpan((y*1920+480)*4,960*4);
                    row.CopyTo(buffer.AsSpan(y*1920*4));
                    row.CopyTo(buffer.AsSpan((y*1920+960)*4));
                }
            }
            else
            {
                var a=MemoryMarshal.Cast<byte,uint>(pictures[s.Pose].AsSpan());
                var b=MemoryMarshal.Cast<byte,uint>(buffer.AsSpan());
                b.Fill(0xff494949);
                Span<int> xs=stackalloc int[1920];
                for(int x=0;x<1920;x++)xs[x]=(int)Math.Round((x-960-s.X)/(s.Scale*s.Width))+960;
                for(int y=0;y<1080;y++)
                {
                    int oy=(int)Math.Round((y-500-s.Y)/s.Scale)+500;
                    if((uint)oy>=1080)continue;
                    for(int x=0;x<1920;x++)
                    {
                        int ox=xs[x];
                        if((uint)ox>=1920)continue;
                        uint color=a[oy*1920+ox];
                        if(s.Shade && ox<960) color=0xff000000|((color&0xfefefe)>>1);
                        if(s.Cover>0 && oy>=s.Cover && Math.Abs(ox-960)<340)color=0xffb3b3b3;
                        b[y*1920+x]=color;
                    }
                }
            }
            return buffer;
        }

        public void Dispose()
        {
            foreach(var p in pictures)Array.Clear(p);
            Array.Clear(buffer);
        }
    }
}
