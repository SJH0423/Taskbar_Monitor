// TaskbarMonitorCpu — CPU 온도만 읽어 화면 프로그램에 넘기는 도우미
//   AMD 드라이버는 관리자에게만 열린다. 그래서 이 읽는 부분만 떼어 관리자 권한으로 돌리고, 화면 프로그램은 일반 권한 그대로 둔다
//   끝나는 때: 멈춤 신호를 받거나, 화면 프로그램이 1분 동안 보이지 않거나, 값을 이어서 읽지 못할 때 (까닭은 옆의 .log 에 적는다)
using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

[assembly: AssemblyTitle("Taskbar_Monitor CPU 온도")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Program
{
    const int IntervalMs = 1000;
    const int WithoutScreen = 60;               // 화면 프로그램 없이 버티는 횟수(초)
    const int FrozenAfter = 10;                 // 같은 값이 이만큼 이어지면 멎은 것으로 보고 내보내지 않는다
    const int GiveUpAfter = 5;                  // 이만큼 이어서 못 읽으면 CPU 에 더 말을 걸지 않는다
    const int DetailedLines = 5;                // 처음 몇 번은 읽은 값을 기록에 남긴다

    [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

    [MTAThread]
    static int Main()
    {
        SetErrorMode(0x0001 | 0x0002);          // 죽더라도 오류 창에 매달리지 않는다
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Write("멈춤: " + e.ExceptionObject);
            Environment.Exit(1);
        };

        // 로그인한 사용자는 온도를 읽고 멈춤 신호를 보낼 수만 있다
        var user = new SecurityIdentifier(WellKnownSidType.InteractiveSid, null);
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var stopAccess = new EventWaitHandleSecurity();
        stopAccess.AddAccessRule(new EventWaitHandleAccessRule(admins, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        stopAccess.AddAccessRule(new EventWaitHandleAccessRule(user, EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize, AccessControlType.Allow));
        var mapAccess = new MemoryMappedFileSecurity();
        mapAccess.AddAccessRule(new AccessRule<MemoryMappedFileRights>(admins, MemoryMappedFileRights.FullControl, AccessControlType.Allow));
        mapAccess.AddAccessRule(new AccessRule<MemoryMappedFileRights>(user, MemoryMappedFileRights.Read, AccessControlType.Allow));

        bool first;
        using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, CpuChannel.StopName, out first, stopAccess))
        {
            if (!first) return 3;               // 이미 떠 있음
            Log.Write("시작");
            try
            {
                using (MemoryMappedFile map = MemoryMappedFile.CreateNew(CpuChannel.MapName, CpuChannel.Size, MemoryMappedFileAccess.ReadWrite, MemoryMappedFileOptions.None, mapAccess, HandleInheritability.None))
                using (MemoryMappedViewAccessor view = map.CreateViewAccessor(0, CpuChannel.Size, MemoryMappedFileAccess.ReadWrite))
                using (var cpu = new RyzenMaster())
                    Loop(cpu, view, stop);
            }
            catch (Exception e) { Log.Write("그만둠: " + e.Message); return 1; }
            Log.Write("종료");
        }
        return 0;
    }

    static void Loop(RyzenMaster cpu, MemoryMappedViewAccessor view, WaitHandle stop)
    {
        int alone = 0, same = 0, failed = 0, lines = 0;
        var before = ReadResult.Good;
        double last = double.NaN;
        view.Write(0, CpuChannel.Magic);
        do
        {
            CpuValues now;
            ReadResult result = cpu.Read(out now);
            if (lines < DetailedLines || result != before)
            {
                lines++;
                Log.Write(result == ReadResult.Busy ? "건너뜀: 다른 프로그램이 CPU 와 말하는 중" : (result == ReadResult.Good ? "읽음: " : "못 읽음: ") + now);
            }
            before = result;

            if (result == ReadResult.Good)
            {
                failed = 0;
                same = now.Temperature == last ? same + 1 : 0;
                last = now.Temperature;
                if (same < FrozenAfter)
                {
                    view.Write(CpuChannel.TempAt, now.Temperature);
                    view.Write(CpuChannel.LimitAt, now.TemperatureLimit);
                    Thread.MemoryBarrier();
                    view.Write(CpuChannel.TickAt, (long)GetTickCount64());      // 시각을 나중에 적는다 → 새 시각이면 값도 새것
                }
            }
            else if (result == ReadResult.Bad && ++failed >= GiveUpAfter) throw new InvalidOperationException("값을 " + GiveUpAfter + "번 이어서 읽지 못했습니다");

            alone = ScreenIsRunning() ? 0 : alone + 1;
        } while (alone < WithoutScreen && !stop.WaitOne(IntervalMs));
    }

    static bool ScreenIsRunning()
    {
        Mutex screen;
        if (!Mutex.TryOpenExisting(CpuChannel.ScreenName, MutexRights.Synchronize, out screen)) return false;
        screen.Dispose();
        return true;
    }
}
