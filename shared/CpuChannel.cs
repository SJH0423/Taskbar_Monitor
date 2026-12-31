// CPU 온도가 오가는 자리 — 관리자 권한 도우미(TaskbarMonitorCpu)가 적고, 일반 권한 화면(TaskbarMonitor)이 읽는다
//   0 표지 (int) · 8 적은 시각 (GetTickCount64, long) · 16 CPU 온도 °C (double) · 24 이 CPU 의 한계 온도 °C (double)
static class CpuChannel
{
    public const string MapName = @"Local\Taskbar_Monitor_Cpu";
    public const string StopName = @"Local\Taskbar_Monitor_Cpu_Stop";     // 이 신호를 켜면 도우미가 끝난다
    public const string ScreenName = @"Local\Taskbar_Monitor";            // 화면 프로그램이 떠 있는 동안 있는 이름
    public const int Magic = 0x32434D54;                                  // "TMC2"
    public const int TickAt = 8, TempAt = 16, LimitAt = 24, Size = 32;
}
