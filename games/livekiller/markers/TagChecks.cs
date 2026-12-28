using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

public static class TagChecks
{
    const int W = 480, H = 270;
    static int checks;
    static readonly SquareTags Engine = new SquareTags();
    static readonly Random Seed = new Random(21);

    static byte[] Draw(bool[,] ink, int cx, double tilt, int cell, int black, int white, bool occluded)
    {
        byte[] buf = new byte[W*H];
        double s = Math.Sin(tilt), c = Math.Cos(tilt);
        for (int i=0;i<buf.Length;i++)
        {
            int x = i%W-cx, y = i/W-H/2;
            int a = (int)Math.Floor((x*c + y*s)/cell + 3.5);
            int b = (int)Math.Floor((y*c - x*s)/cell + 3.5);
            bool dark = a>=0 && b>=0 && a<7 && b<7 && ink[a,b] && (!occluded || y>0);
            buf[i] = (byte)((dark ? black : white) + Seed.Next(-5,6));
        }
        return buf;
    }

    static void Check(byte[] buf, int id, bool visible, bool centered, string name)
    {
        var r = Engine.Read(buf,W,H,id,46);
        if (r.Visible != visible || r.Centered != centered) throw new Exception("Failed: " + name + " marker " + id);
        checks++;
    }

    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }

    static void TestTracking()
    {
        var track = new TagTrack();
        var tag = new TagReading { Visible=true, Centered=true, X=10, Y=10, Radius=5 };
        track.Push(tag,0,0);
        Assert(track.Visible(0) && !track.Locked(0) && !track.Calibrated,"single frame");
        track.Push(tag,0,.05f);
        Assert(!track.Locked(.05f),"replay");
        track.Push(tag,.1f,.15f);
        Assert(track.Locked(.15f) && track.Calibrated,"stable");
        track.Push(default(TagReading),.2f,.21f);
        Assert(!track.Locked(.21f) && !track.Visible(.21f),"lost tag");
        track.Push(tag,.3f,.31f);
        Assert(!track.Locked(.31f),"reacquisition");
        tag.X += 12;
        track.Push(tag,.4f,.41f);
        Assert(!track.Locked(.41f),"jump");
        track.Push(tag,.5f,.51f);
        Assert(track.Locked(.51f) && !track.Locked(.71f),"timeout");
        track.Reset();
        Assert(!track.Calibrated && !track.Locked(.51f),"reset");
        track.Push(tag,.6f,.9f);
        Assert(!track.Visible(.9f),"stale frame");
    }

    public static void Run(string root, int iterations)
    {
        checks = 0;
        TestTracking();
        for (int id = 1; id <= 2; id++)
        {
            bool[,] ink = new bool[7,7];
            string svg = File.ReadAllText(Path.Combine(root,id + ".svg"));
            foreach (Match m in Regex.Matches(svg,@"M([0-6]) ([0-6]) h1v1h-1z"))
                ink[int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value)] = true;
            foreach (double tilt in new double[] { 0,.27,-.49,Math.PI/2,Math.PI/4,-Math.PI/4 })
            foreach (int cell in new int[] {5,9,16})
            {
                byte[] tag = Draw(ink,W/2,tilt,cell,16,239,false);
                Check(tag,id,true,true,"normal");
                Check(tag,3-id,false,false,"other");
                Check(tag,0,false,false,"disabled");
                Check(Draw(ink,100,tilt,cell,12,81,false),id,true,false,"dark, off-center");
                Check(Draw(ink,W/2,tilt,cell,150,235,false),id,true,true,"bright");
                Check(Draw(ink,W/2,tilt,cell,89,103,false),id,false,false,"low contrast");
                Check(Draw(ink,W/2,tilt,cell,10,230,true),id,false,false,"occluded");
                Check(Draw(ink,5,tilt,cell,10,231,false),id,false,false,"clipped");
            }
        }
        var noise = new byte[W*H];
        Check(noise,1,false,false,"blank");
        var sw = Stopwatch.StartNew();
        for (int i=0;i<iterations;i++)
        {
            Seed.NextBytes(noise);
            Check(noise,i%2+1,false,false,"noise");
        }
        sw.Stop();
        Console.WriteLine("{0} checks passed. {1} x {2} random frames: {3:F2} ms/sample including generation ({4} runs, host CPU).",
            checks,W,H,sw.Elapsed.TotalMilliseconds/iterations,iterations);
    }
}
