using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.Binocular;

// Render only the unshown synthetic visual, never screen or application content.
// Route button Click handlers directly. No pointer, keyboard or input injection.
internal sealed partial class DemoWindow
{
    internal static void VerifyOffscreen(string candidate, string evidence)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        long now = 1_000_000;
        var view = new DemoWindow(candidate, () => now);
        string folder = Path.Combine(evidence, "screens");
        Directory.CreateDirectory(folder);
        var shots = new List<string>();
        int count = 0;
        void Assert(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("Window: " + what);
            count++;
        }
        void Click(Button button)
        {
            Assert(button.Visibility == Visibility.Visible && button.IsEnabled, "Available button");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Picture(string name)
        {
            var board = view.Board;
            Assert(!view.IsVisible && !view.IsActive, "Must stay offscreen");
            var size = new Size(board.Width, board.Height);
            board.Measure(size);
            board.Arrange(new Rect(size));
            board.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
            target.Render(board);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(target));
            using var stream = new FileStream(Path.Combine(folder, name + ".png"), FileMode.CreateNew);
            encoder.Save(stream);
            shots.Add(name);
            Assert(!view.LeftTile.Lit || !view.RightTile.Lit, "Only one lamp");
        }
        void Clean(Page expected)
        {
            Assert(view.page == expected && view.segment == null && view.lights == null &&
                view.LeftTile.Clear && view.RightTile.Clear && !view.timer.IsEnabled, "Release " + expected);
        }
        void Step(int frames = 1)
        {
            for (int i = 0; i < frames; i++) { now += 50_000; view.Pulse(); }
        }
        void Home()
        {
            Click(view.MainButton);
            Clean(Page.Home);
        }
        void Preview()
        {
            Click(view.SecondButton);
            Assert(view.page == Page.Preview && view.segment?.Count == 0, "Preview");
            Step(10);
            Assert(view.segment?.Count == 0, "No preview samples");
        }
        void StartMarks()
        {
            Preview();
            Click(view.MainButton);
            Assert(view.page == Page.Marking && view.segment?.Count == 1, "Direction confirmed");
        }

        Clean(Page.Home);
        Picture("home");
        Click(view.MainButton);
        Assert(view.page == Page.Lights, "Lights started");
        var playback = view.lights!;
        for (int i = 1; i <= 220; i++)
        {
            Step();
            var state = i switch
            {
                >= 24 and < 58 or >= 172 and < 200 => Intent.Right,
                >= 102 and < 132 => Intent.Left,
                _ => Intent.None
            };
            Assert(view.LeftTile.Lit == (state == Intent.Left) && view.RightTile.Lit == (state == Intent.Right),
                $"Playback direction at {i}");
            if (i is 132 or 141) Assert(view.Note.Text == StopNote, "Text held, lamp already off");
            if (i is 142 or 157) Assert(view.Note.Text != StopNote, "Loss notice");
            if (i == 158) Assert(view.Note.Text == StopNote, "Notice recovered");
            if (i == 34) Picture("right");
            if (i == 80) Picture("blink");
            if (i == 107) Picture("left");
            if (i == 147) Picture("missing");
        }
        Assert(playback.Released, "Natural playback cleanup");
        Clean(Page.Finished);
        Picture("finished");
        Home();
        Preview();
        Picture("preview");
        var preview = view.segment!;
        Click(view.ExitButton);
        Clean(Page.Stopped);
        Assert(preview.Released, "Clear preview");
        Home();

        StartMarks();
        var marked = view.segment!;
        Step(36);
        Picture("natural");
        Step(66);
        Picture("mark-right");
        Step(66);
        Picture("mark-left");
        Step(30);
        Assert(view.page == Page.Review && marked.Pending.All(p => p == null), "One complete review");
        Picture("review");
        Click(view.MainButton);
        Assert(marked.Released && view.Hint.Text.Contains("纳入 3 段"), "Three eligible segments");
        Clean(Page.Marked);
        Picture("marked");
        Home();

        StartMarks();
        Step(30);
        Click(view.MainButton);
        Step(132);
        Assert(view.page == Page.Review && view.segment!.Pending[0] == Disposition.Skipped, "Skip recorded");
        Click(view.MainButton);
        Assert(view.Hint.Text.Contains("纳入 2 段"), "Do not include skips");
        Picture("skipped");
        Home();
        StartMarks();
        Step(198);
        Click(view.SecondButton);
        Clean(Page.Marked);
        Assert(view.Hint.Text.Contains("纳入 0 段"), "Decline excludes all");
        Picture("declined");
        Home();

        StartMarks();
        Step(20);
        var interrupted = view.segment!;
        view.LostFocusOrMinimized();
        Clean(Page.Stopped);
        Assert(interrupted.Released, "Lost focus in segment");
        Picture("stopped");
        Home();
        StartMarks();
        Step(198);
        view.LostFocusOrMinimized();
        Clean(Page.Stopped);
        Home();
        Preview();
        now += 120_000_000;
        view.Pulse();
        Clean(Page.Stopped);
        Home();

        Click(view.MainButton);
        Step(35);
        Assert(view.RightTile.Lit, "Lit during interruption");
        var interruptedLights = view.lights!;
        now += 100_000;
        interruptedLights.Watchdog();
        Assert(interruptedLights.State == new Light(Intent.None, true), "Timeout with stalled dispatcher");
        now += 400_000;
        interruptedLights.Watchdog();
        Assert(interruptedLights.Cancelled, "Stall stops session");
        view.Pulse();
        Clean(Page.Stopped);
        Assert(interruptedLights.Released, "Stall release");
        Home();
        Click(view.MainButton);
        Step(34);
        view.LostFocusOrMinimized();
        Step(2);
        Clean(Page.Stopped);
        Home();
        Click(view.MainButton);
        Step(34);
        Click(view.ExitButton);
        Step(2);
        Clean(Page.Stopped);
        Home();

        var broken = new DemoWindow(folder, () => now); // Intentionally no model.
        Console.WriteLine("Fault injection: the next FileNotFoundException is expected.");
        Click(broken.MainButton);
        Assert(broken.page == Page.Stopped && broken.lights == null && broken.LeftTile.Clear &&
               broken.RightTile.Clear, "No model stops without fallback");
        broken.Close();
        Click(view.MainButton);
        Step(35);
        var closing = view.lights!;
        view.Close();
        Assert(closing.Released && closing.Tick() == null && view.LeftTile.Clear && view.RightTile.Clear,
            "Close discards late results");
        app.Shutdown();
        Files.WriteJson(Path.Combine(evidence, "window.json"), new
        {
            Environment.ProcessId, Checks = count, Screens = shots, Offscreen = true, PlaybackFrames = 220,
            PreviewCount = preview.Count, Released = closing.Released && marked.Released
        });
        Console.WriteLine($"PASS {count} offscreen checks, {shots.Count} renders, stop/focus/timeout/close and release");
    }
}
