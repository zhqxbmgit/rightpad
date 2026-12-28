using System.Text;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PersonalFit;

// Only process identities and acknowledgement flags make it to the host.
// No free-form exception messages, device paths, positions or outcomes.
internal sealed class ReleaseLog(TextWriter output) : TextWriter
{
    public override Encoding Encoding => Encoding.UTF8;
    internal bool Invalid { get; private set; }

    public override void WriteLine(string? value)
    {
        string line = value ?? "";
        var camera = Regex.Match(line, @"\AREADY source=TailUhd60 pid=([1-9][0-9]{0,9}) width=3840 height=2160 rate=\d+/\d+ codec=(NV12|YUY2|MJPG|RGB32) formats=\d+ flags=[0-7]\z");
        if (camera.Success) output.WriteLine("CAMERA pid="+camera.Groups[1].Value);
        else if (Regex.IsMatch(line, @"\AMODEL pid=[1-9][0-9]{0,9} cpu=1 locator=1\z") ||
            Regex.IsMatch(line, @"\ATRAINER pid=[1-9][0-9]{0,9}\z") ||
            Regex.IsMatch(line, @"\A(MODEL_|TRAINER_)?EXIT pid=[1-9][0-9]{0,9} ack=(True|False) forced=(True|False) code=-?\d{1,10}\z"))
            output.WriteLine(line);
        else Invalid = true;
        output.Flush();
    }

    internal static void Test()
    {
        var buffer = new StringWriter();
        var log = new ReleaseLog(buffer);
        log.WriteLine("MODEL pid=11 cpu=1 locator=1");
        log.WriteLine("READY source=TailUhd60 pid=12 width=3840 height=2160 rate=60000/1001 codec=NV12 formats=9 flags=0");
        log.WriteLine("EXIT pid=12 ack=True forced=False code=0");
        log.WriteLine("MODEL_EXIT pid=11 ack=True forced=False code=0");
        log.WriteLine("TRAINER pid=13");
        log.WriteLine("TRAINER_EXIT pid=13 ack=True forced=False code=0");
        LogicChecks.Require(!log.Invalid && buffer.ToString().Split(Environment.NewLine).Length == 7 &&
            buffer.ToString().Contains("CAMERA pid=12") && !buffer.ToString().Contains("rate="), "Technical release filter");
        string before = buffer.ToString();
        log.WriteLine("wrong information");
        log.WriteLine("RESULT SCREEN=Ready LIGHTS=Off");
        log.WriteLine("TRAINER pid=11 EXTRA");
        log.WriteLine("EXIT pid=12 ack=True forced=False code=0 EXTRA");
        log.WriteLine("MODEL pid=11 cpu=1 locator=1\nINJECTION");
        LogicChecks.Require(log.Invalid && buffer.ToString() == before, "Unexpected logging");
    }
}
