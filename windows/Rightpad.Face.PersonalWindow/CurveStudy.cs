using System.Globalization;
using System.IO;
using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

internal sealed record CurvePage(DateTime Created,DateTime Expires,CurveRun Run,Func<bool> Retained)
{
    internal bool Available=>Expires>DateTime.UtcNow && Retained();
}
internal static class CurveStudy
{
    internal static CurvePage[] Load(EyeVault vault,DateTime[] bounds)
    {
        if(bounds.Length!=4 || bounds[1]>=bounds[2]) throw new InvalidDataException("Separate periods required");
        List<CurvePage> pages=[];
        for(int k=0;k<4;k+=2)
        {
            var f=vault.InPeriod(bounds[k],bounds[k+1]);
            if(f==null) continue;
            pages.Add(new(f.Header.Created,f.Header.Expires,CurveRun.Read(f.Trial),vault.Retained(f.Header.Id)));
        }
        return pages.OrderByDescending(p=>p.Created).ToArray();
    }

    internal static int Start(string[] args)
    {
        bool view=args[0]=="--eye-curves";
        try
        {
            var bounds=args.Skip(1).Select(x=>new DateTime(long.Parse(x,CultureInfo.InvariantCulture),DateTimeKind.Utc)).ToArray();
            // Do not prevent the user from deleting a sample while a graph is displayed.
            CurvePage[] pages;
            using(var vault=EyeVault.ForCurves()) pages=Load(vault,bounds);
            if(pages.Length==0 || !view && pages.Length!=2) throw new InvalidDataException("Missing observation");
            if(pages.Any(p=>!p.Available)) throw new InvalidDataException("Expired");
            if(view)
            {
                new CurveWindow(pages).ShowDialog();
                return 0;
            }
            foreach(var page in pages)
            {
                Console.WriteLine($"LOCAL saved={page.Created.ToLocalTime():MM-dd HH:mm} expires={page.Expires.ToLocalTime():MM-dd HH:mm}");
                var report=args[0]=="--segment-summary"?SegmentReview.Summary(page.Run):
                    CurveReport.Summaries(page.Run,page.Run.Answer==Review.Followed);
                foreach(var line in report)
                    Console.WriteLine("LOCAL "+line);
            }
            return 0;
        }
        catch(Exception e)
        {
            if(view) System.Windows.MessageBox.Show("暂时无法读取这两场资料。请确认资料未过期，并关闭其他眼部资料窗口后重试。",
                "rightpad · 眼部曲线");
            else Console.Error.WriteLine("STOP no export "+e.GetType().Name);
            return 2;
        }
    }
}
