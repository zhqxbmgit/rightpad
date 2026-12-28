namespace Rightpad.Face.LightStudy;

// Pure renderer extracted from Natural/TailPixelTests.cs for the held-out comparison.
internal static class LegacyPattern
{
    // Synthetic contours in the unrotated source. No camera, model, or saved images.
    internal static void Paint(byte[] raw,int cx,int cy,double width,double tilt,double gap,int skin,
        double gaze=0,bool glint=false)
    {
        var (sin,cos)=Math.SinCos(tilt*Math.PI/180);
        for(int y=-165;y<=165;y++)
        for(int x=-165;x<=165;x++)
        {
            double u=(x*cos+y*sin)/width,v=(y*cos-x*sin)/width;
            double curve=Math.Max(0,1-4*u*u);
            double top=.025-.62*gap*curve,bottom=.025+.38*gap*curve;
            double value=skin;
            if(Math.Abs(u)<.5)
            {
                if(v>top && v<bottom)
                    value=(u-gaze)*(u-gaze)+v*v<.027 ? skin*.33 : skin*1.35;
                if(Math.Abs(v-top)<.014) value=skin*.18;
                if(glint && Math.Abs(u-gaze)<.018 && Math.Abs(v)<.02) value=252;
            }
            int p=4*((cy+y)*3840+cx+x);
            int noise=((x*79+y*37)&7)-3;
            byte luma=(byte)Math.Clamp((int)value+noise,0,255);
            raw[p]=raw[p+1]=raw[p+2]=luma;
            raw[p+3]=255;
        }
    }
}
