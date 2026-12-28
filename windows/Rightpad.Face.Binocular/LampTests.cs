namespace Rightpad.Face.Binocular;

internal static partial class Checks
{
    private static void LampTests()
    {
        var lamps = new Lamps(1);
        int i = 0;
        Light Next(Evidence input, Func<Ticket, Ticket>? alter = null, long age = 500)
        {
            var key = Example.Key(i++);
            return lamps.Receive(alter?.Invoke(key) ?? key, key.ArrivalUs + age, input);
        }

        void Ready()
        {
            Require(Next(Evidence.Rest).Side == Intent.None && Next(Evidence.Rest) == default, "Re-arm");
            Require(Next(Evidence.Right).Side == Intent.Right, "Activation after relaxation");
        }
        void NoBounce()
        {
            Require(Next(Evidence.Left).Side == Intent.None && Next(Evidence.Right).Side == Intent.None,
                "No transfer, no rebound");
            Require(Next(Evidence.Rest).Side == Intent.None && Next(Evidence.Right).Side == Intent.None,
                "Not re-armed on a single frame");
        }

        NoBounce();
        Ready();
        for (int n = 0; n < 90; n++) Require(Next(Evidence.Right).Side == Intent.Right, "Steady hold");
        Require(lamps.Starts == 1, "Hold must not repeat");
        Require(Next(Evidence.Rest) == default, "Immediate clear on opening");
        Require(Next(Evidence.Rest) == default && Next(Evidence.Left).Side == Intent.Left, "Cross after rest");
        Require(Next(Evidence.Right) == default, "Conflict during left");
        NoBounce();
        foreach (var item in new[] { Evidence.Left, Evidence.Reject, Evidence.Veto, Evidence.Missing })
        {
            Ready();
            Require(Next(item).Side == Intent.None, "Cancel on " + item);
            NoBounce();
        }
        foreach (var edit in new Func<Ticket, Ticket>[] {
            k => k with { Source = k.Source - 1 }, k => k with { Source = k.Source - 2 },
            k => k with { Source = -1 }, k => k with { Slot = 3 },
            k => k with { Capture = k.Capture - 1 }, k => k with { Capture = k.Capture - 2 },
            k => k with { ArrivalUs = k.ArrivalUs - Example.StepUs },
            k => k with { ArrivalUs = k.ArrivalUs + 1000 }
        })
        {
            Ready();
            Require(Next(Evidence.Right, edit) == new Light(Intent.None, true), "Duplicate, reversed, future or invalid");
            NoBounce();
        }
        Ready();
        Require(Next(Evidence.Right, age: 100_000) == new Light(Intent.None, true), "Age limit");
        i += 2;
        NoBounce();
        Ready();
        long acquired = Example.Key(i - 1).ArrivalUs;
        Require(lamps.At(acquired + 99_999).Side == Intent.Right, "Fresh until deadline");
        Require(lamps.At(acquired + 100_000) == new Light(Intent.None, true), "Expire without results");
        i += 2;
        NoBounce();
        Ready();
        Require(Next(Evidence.Rest, k => k with { Run = 2 }).Side == Intent.Right, "Ignore other generation");
        Require(Next(Evidence.Right, k => k with { Run = 2 }).Missing, "Old results cannot keep lamp alive");
        NoBounce();
        Ready();
        Require(lamps.Stop() == default && Next(Evidence.Right) == default &&
                Next(Evidence.Rest) == default && Next(Evidence.Rest) == default && Next(Evidence.Left) == default,
                "Stop and discard late results");
        lamps = new(1);
        Ready();
        Require(lamps.At(1) == default && Next(Evidence.Right) == default, "Clock reversal fails closed");
        var notice = new LossNotice();
        var lost = new Light(Intent.None, true);
        Require(!notice.Update(lost, 1) && !notice.Update(default, 490_000), "No brief notice");
        Require(!notice.Update(lost, 500_000) && !notice.Update(lost, 999_999) &&
                notice.Update(lost, 1_000_000), "500 ms loss");
        Require(notice.Update(default, 1_000_001) && notice.Update(default, 1_250_000) &&
                !notice.Update(default, 1_250_001), "250 ms recovery");
        Require(!notice.Update(lost, 2_000_000) && notice.Update(lost, 2_500_000) &&
                !notice.Update(new(Intent.Left), 2_500_001), "Action ends notice immediately");
        Console.WriteLine("PASS latch, conflict, drop, source freshness, deadline, stop, late results and text debounce");
    }
}
