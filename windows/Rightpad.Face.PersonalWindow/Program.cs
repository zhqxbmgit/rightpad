using System.IO;
using System.Windows;

namespace Rightpad.Face.PersonalWindow;

internal static class Program
{
    [STAThread]
    internal static int Main(string[] args)
    {
        if(args is ["--whole-once"]) return EyeVault.CompareOnce(PersonalReviewKind.Whole);
        if(args is ["--whole-scope"]) return EyeVault.CheckScope(PersonalReviewKind.Whole);
        if(args is ["--candidates-once"]) return EyeVault.CompareOnce(PersonalReviewKind.Candidates);
        if(args is ["--candidates-scope"]) return EyeVault.CheckScope(PersonalReviewKind.Candidates);
        if(args is ["--sides-once"]) return EyeVault.CompareOnce(PersonalReviewKind.Sides);
        if(args is ["--sides-scope"]) return EyeVault.CheckScope(PersonalReviewKind.Sides);
        if(args is ["--check-whole" or "--check-candidates" or "--check-sides",var profile] && Path.IsPathFullyQualified(profile) &&
            profile.EndsWith(Path.Combine("evidence","sample-pattern","profile"),StringComparison.Ordinal) &&
            Directory.Exists(profile) && !profile.StartsWith(@"\\",StringComparison.Ordinal))
        {
            try
            {
                WholeChecks.Run(profile,args[0] switch
                {
                    "--check-whole"=>PersonalReviewKind.Whole,
                    "--check-candidates"=>PersonalReviewKind.Candidates,
                    "--check-sides"=>PersonalReviewKind.Sides,
                    _=>throw new InvalidDataException("Unknown comparison")
                });
                return 0;
            }
            catch(Exception ex) { Console.WriteLine("FAIL constructed whole "+ex);return 1; }
        }
        if(args.Length==5 && args[0] is "--curve-summary" or "--segment-summary" or "--eye-curves") return CurveStudy.Start(args);
        if(args is ["--check-curves",var directory] && Path.IsPathFullyQualified(directory) &&
            directory.EndsWith(Path.Combine("evidence","sample-pattern"),StringComparison.Ordinal) &&
            Directory.Exists(directory) && !directory.StartsWith(@"\\",StringComparison.Ordinal))
        {
            try { CurveChecks.Run(directory);return 0; }
            catch(Exception ex) { Console.WriteLine("FAIL synthetic curves "+ex);return 1; }
        }
        if(args is ["--eye-library"])
        {
            try
            {
                using var vault=EyeVault.Personal();
                return new Application().Run(new ObservationWindow(null,library:vault));
            }
            catch(Exception)
            {
                MessageBox.Show("无法打开眼部资料。请关闭其他资料窗口，核对当前账户的目录权限和到期清理情况。","rightpad · 我的眼部资料");
                return 2;
            }
        }
        if (args is ["--demo"])
        {
            try
            {
                using var area=PrivateArea.Demo();
                return new Application().Run(new ObservationWindow(area));
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show("无法独占打开模拟资料目录或核对权限。请先关闭其他演示窗口。","rightpad · 演示未启动");
                return 2;
            }
        }
        if (args is not ["--seed" or "--check",var path] ||
            !Path.IsPathFullyQualified(path) || !path.EndsWith(Path.Combine("evidence","window"),StringComparison.Ordinal)
            || !Directory.Exists(path) || path.StartsWith(@"\\",StringComparison.Ordinal)) return 64;
        try
        {
            WindowChecks.Run(path,args[0]=="--seed");
            return 0;
        }
        catch(Exception error) { Console.WriteLine("FAIL "+error);return 1; }
    }
}
