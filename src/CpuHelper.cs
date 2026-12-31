// CPU 온도 — 관리자 권한 도우미(TaskbarMonitorCpu)가 1초마다 적어 두는 값. 도우미가 없으면 조용히 건너뛴다
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Security.AccessControl;
using System.Threading;

sealed class CpuHelper
{
    const long MaxAgeMs = 5000;

    public void Read(Reading r)
    {
        try
        {
            using (MemoryMappedFile map = MemoryMappedFile.OpenExisting(CpuChannel.MapName, MemoryMappedFileRights.Read))
            using (MemoryMappedViewAccessor view = map.CreateViewAccessor(0, CpuChannel.Size, MemoryMappedFileAccess.Read))
            {
                if (view.ReadInt32(0) != CpuChannel.Magic) return;
                long age = (long)Native.GetTickCount64() - view.ReadInt64(CpuChannel.TickAt);
                if (age < 0 || age > MaxAgeMs) return;
                r.CpuTemp = view.ReadDouble(CpuChannel.TempAt);
                r.CpuTempLimit = view.ReadDouble(CpuChannel.LimitAt);
            }
        }
        catch (FileNotFoundException) { }       // 도우미가 떠 있지 않음
    }

    public static void Stop()
    {
        EventWaitHandle stop;
        if (!EventWaitHandle.TryOpenExisting(CpuChannel.StopName, EventWaitHandleRights.Modify, out stop)) return;
        stop.Set();
        stop.Dispose();
    }
}
