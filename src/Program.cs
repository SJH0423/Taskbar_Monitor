// Taskbar_Monitor — 작업표시줄에 CPU · GPU 상태를 보여 준다 (시험판)
//   TaskbarMonitor.exe            띄운다. 끄기 = 숫자 위에서 오른쪽 클릭 → 종료
//   TaskbarMonitor.exe --probe    화면 없이 값만 한 번 찍고 끝난다
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Taskbar_Monitor")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]      // nvml.dll 등은 시스템 폴더에서만 읽는다

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // 죽더라도 오류 창에 매달려 있지 않고 바로 끝난다 — 매달린 창은 작업표시줄을 굳게 할 수 있다
        Native.SetErrorMode(Native.SEM_FAILCRITICALERRORS | Native.SEM_NOGPFAULTERRORBOX);
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Write("멈춤: " + e.ExceptionObject);
            Environment.Exit(1);
        };
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        if (args.Length > 0) return args[0] == "--probe" ? Probe() : 2;

        bool first;
        using (var single = new Mutex(true, CpuChannel.ScreenName, out first))
        {
            if (!first) return 3;       // 이미 떠 있음
            Application.EnableVisualStyles();
            Log.Write("시작");
            using (var controller = new Controller()) Application.Run();
            Log.Write("종료");
            GC.KeepAlive(single);
        }
        return 0;
    }

    static int Probe()
    {
        var sensors = new Sensors();
        sensors.Read();                 // 사용률은 두 번 재야 나온다
        Thread.Sleep(1000);
        Reading r = sensors.Read();
        using (var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)))
        {
            Print(output, "cpu.temp", r.CpuTemp); Print(output, "cpu.load", r.CpuLoad); Print(output, "cpu.clock", r.CpuClock);
            Print(output, "cpu.power", r.CpuPower); Print(output, "ram.used", r.RamUsed);
            Print(output, "gpu.temp", r.GpuTemp); Print(output, "gpu.load", r.GpuLoad); Print(output, "gpu.clock", r.GpuClock);
            Print(output, "gpu.power", r.GpuPower); Print(output, "gpu.fan", r.GpuFan); Print(output, "vram.used", r.VramUsed);
            Print(output, "cpu.temp.limit", r.CpuTempLimit); Print(output, "gpu.temp.limit", r.GpuTempLimit); Print(output, "gpu.power.limit", r.GpuPowerLimit);
        }
        return 0;
    }

    static void Print(TextWriter output, string name, double? value)
    {
        output.WriteLine(name + "=" + (value.HasValue ? value.Value.ToString("0.###", CultureInfo.InvariantCulture) : "-"));
    }
}

// 보이지 않는 창 하나가 전체를 돌린다: 1초마다 자리를 확인하고 다시 그린다
sealed class Controller : NativeWindow, IDisposable
{
    public const string Title = "Taskbar_Monitor_Control";      // 밖에서 이 이름으로 창을 찾아 WM_CLOSE 를 보내면 끝난다
    const float Gap = 8f;                                       // 날씨 단추와의 간격 (100% 기준 픽셀)

    readonly Sensors sensors = new Sensors();
    readonly WidgetsButton widgets = new WidgetsButton();
    readonly Painter painter = new Painter();
    readonly Bar bar = new Bar();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly int taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

    public Controller()
    {
        var p = new CreateParams();
        p.Caption = Title;
        p.Style = Native.WS_POPUP;
        p.ExStyle = Native.WS_EX_TOOLWINDOW;
        p.ClassStyle = Native.CS_NOCLOSE;       // 메뉴를 닫은 뒤 Alt+F4 를 눌러도 꺼지지 않게
        CreateHandle(p);

        menu.Items.Add("종료 (Exit)", null, delegate { Application.ExitThread(); });
        bar.RightClicked += delegate
        {
            Native.SetForegroundWindow(Handle);     // 다른 곳을 누르면 메뉴가 닫히게
            menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveRight);
        };

        sensors.Start();
        widgets.Start();
        timer.Interval = 1000;
        timer.Tick += delegate { Refresh(); };
        timer.Start();
    }

    void Refresh()
    {
        try { Place(); }
        catch (Exception e) { Log.Once("그리기", e); }      // 탐색기가 막 닫히는 순간 등 → 1초 뒤 다시 한다
    }

    void Place()
    {
        IntPtr taskbar = Native.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return;                 // 탐색기가 다시 뜨는 중
        bar.Attach(taskbar);

        Native.RECT area;
        int? widgetsRight;
        if (!Native.GetWindowRect(taskbar, out area) || !widgets.TryGetRight(taskbar, out widgetsRight)) { bar.Hide(); return; }

        float scale = Native.GetDpiForWindow(taskbar) / 96f;
        painter.SetScale(scale);
        int gap = (int)Math.Round(Gap * scale);
        int left = (widgetsRight ?? area.Left) + gap;

        // 시작 단추까지 자리가 모자라면 아이콘을 가리지 않고 숨는다
        Native.RECT start;
        IntPtr startButton = Native.FindWindowEx(taskbar, IntPtr.Zero, "Start", null);
        int limit = startButton != IntPtr.Zero && Native.GetWindowRect(startButton, out start) ? start.Left : area.Right;
        if (left + painter.Width + gap > limit) { bar.Hide(); return; }

        var corner = new Native.POINT();
        corner.X = left;
        corner.Y = area.Top;
        Native.ScreenToClient(taskbar, ref corner);
        bar.Show(taskbar, new Rectangle(corner.X, corner.Y, painter.Width, area.Bottom - area.Top), painter, sensors.Latest, IsLightTheme());
    }

    static bool IsLightTheme()
    {
        object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
        return value is int && (int)value == 1;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_CLOSE) { Application.ExitThread(); return; }
        if (m.Msg == Native.WM_ENDSESSION && m.WParam != IntPtr.Zero) CpuHelper.Stop();     // PC 를 끄거나 다시 켤 때 도우미가 CPU 와 말하던 중에 끊기지 않게
        if (m.Msg == taskbarCreated) Refresh();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        timer.Dispose();
        sensors.Stop();
        widgets.Stop();
        bar.Dispose();
        menu.Dispose();
        painter.Dispose();
        DestroyHandle();
    }
}
