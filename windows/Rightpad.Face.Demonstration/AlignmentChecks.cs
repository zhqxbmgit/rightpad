using Rightpad.Face.Binocular;
using static Rightpad.Face.Demonstration.Checks;

namespace Rightpad.Face.Demonstration;

// A failure injected after the actual locator response never changes pixels.
internal static class AlignmentChecks
{
    internal static Mesh Distort(Mesh m, Intent side)
    {
        static Corners Tilt(Corners eye)
        {
            double dy = .21 * (eye.B.X-eye.A.X);
            return new(eye.A with { Y=eye.A.Y-dy },eye.B with { Y=eye.B.Y+dy });
        }
        var e = m.Eyes;
        return m with { Eyes=e with { Left=side == Intent.Right ? e.Left : Tilt(e.Left),
            Right=side == Intent.Left ? e.Right : Tilt(e.Right) } };
    }

    internal static void Run(byte[][] drawings)
    {
        if (Entry.Claimed) throw new InvalidOperationException();
        long n = 0, now = 10_000_000;
        var track = new EyeAlignment();
        float[] actual = new float[EyeCrop.Pair], ideal = new float[EyeCrop.Pair], open = new float[EyeCrop.Pair];
        Mesh Next(int dx = 0)
        {
            now += 25_000;
            var key = new Ticket(1,++n,now-1,n,(int)(n%3));
            return new(new(key, -22, false, true, true,
                new(new(1011+dx,490),new(1162+dx,490)), new(new(758+dx,490),new(909+dx,490))),
                new(new(675+dx,464),new(1245+dx,464),new(960+dx,476),new(960+dx,154)));
        }
        void Seed()
        {
            track.Reset();
            for (int i=0; i<3; i++)
            {
                var m = Next();
                Require(track.Crop(new(m.Eyes.Key,drawings[0],false),m,now,open,out var site,out bool aided)
                    && site == m.Eyes && !aided, "Direct reference");
            }
        }

        int current = 0;
        foreach (var role in new[] {Intent.Right, Intent.Left, Intent.None})
        {
            Seed();
            var raw = drawings[role == Intent.None ? 3 : (int)role];
            for (int i = 0; i < 15; i++)
            {
                var truth = Next(i%4);
                var weak = Distort(truth,role);
                var frame = new HeldFrame(truth.Eyes.Key,raw,false);
                Require(!EyeCrop.TryPair(frame,weak.Eyes,now,ideal), "Old crop should reject distortion");
                Require(EyeCrop.TryPair(frame,truth.Eyes,now,ideal), "Missing comparison");
                Require(track.Crop(frame,weak,now,actual,out var site,out bool aided) && aided &&
                    site == truth.Eyes && actual.SequenceEqual(ideal) && !actual.SequenceEqual(open),
                    "Must use this exposure at measured position");
                current++;
            }
        }
        var blank = new byte[EyeCrop.Bytes];
        for (int test=0; test<13; test++)
        {
            Seed();
            if (test == 0) track.Reset();
            if (test == 1) now += 100_000;
            var mesh = Distort(Next(),Intent.Right);
            var eye = mesh.Eyes;
            var face = mesh.Support!.Value;
            var key = eye.Key;
            mesh = test switch
            {
                2 => mesh with {Support=null},
                3 => mesh with {Support=face with {Bridge=new(1020,476)}},
                4 => mesh with {Support=face with {Top=new(1060,154)}},
                5 => mesh with {Eyes=eye with {SingleFace=false}},
                6 => mesh with {Eyes=eye with {Left=eye.Right,Right=eye.Left}},
                7 => mesh with {Eyes=eye with {Key=key with {Source=key.Source-1}}},
                8 => mesh with {Eyes=eye with {MirroredPreview=true}},
                9 => mesh with {Eyes=eye with {BothReliable=false}},
                10 => mesh with {Support=face with {Right=new(500,464)}},
                11 => mesh with {Eyes=eye with {Right=new(new(745,340),new(906,365))}},
                _ => mesh
            };
            Require(!track.Crop(new(key,test == 12 ? blank : drawings[2],false),mesh,now,actual,
                out _,out bool aided) && !aided && track.Empty && actual.AsSpan().IndexOfAnyExcept(0f)<0,
                $"Untrusted geometry {test}");
        }
        Seed();
        for (int i=1; i<=24; i++)
        {
            var weak = Distort(Next(),Intent.Left);
            bool valid = track.Crop(new(weak.Eyes.Key,drawings[1],false),weak,now,actual,out _,out bool aided);
            Require(valid == (i < 24) && aided == valid, "Bounded shape lifetime");
        }
        Require(track.Empty, "Recursive recovery");
        Array.Clear(actual);
        Array.Clear(ideal);
        Array.Clear(open);
        Console.WriteLine($"PASS same-frame alignment recovered={current} rejected=13 bounded=True pixels=exact");
    }
}
