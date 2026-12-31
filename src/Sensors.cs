// 센서 값 읽기 — 화면과 다른 스레드에서 1초마다. 이 프로그램은 일반 권한으로만 돈다
//   CPU 사용률 · 클럭 · 전력 = Windows 성능 카운터 (Pdh)   메모리 = Windows
//   GPU 전부 = 그래픽 드라이버의 NVML (Nvml)              CPU 온도 = 관리자 권한 도우미 (CpuHelper)
//   CPU 팬 = 받을 곳이 없다 (메인보드 칩이 재는 값이라 Ryzen Master 에 없다)
using System;
using System.Threading;

// 한 번 읽은 값. null = 읽지 못함 → 화면에 "–"
sealed class Reading
{
    public double? CpuTemp, CpuLoad, CpuClock, CpuPower, RamUsed;               // °C · % · GHz · W · GB
    public double? GpuTemp, GpuLoad, GpuClock, GpuPower, GpuFan, VramUsed;      // °C · % · GHz · W · % · GB
    public double? CpuTempLimit, GpuTempLimit, GpuPowerLimit;                   // Ryzen Master 와 드라이버가 알려 주는 한계
    public readonly int Tick = Environment.TickCount;

    public bool IsOld { get { return unchecked(Environment.TickCount - Tick) > 5000; } }
}

sealed class Sensors
{
    const double GB = 1024.0 * 1024 * 1024;

    readonly ManualResetEvent stop = new ManualResetEvent(false);
    readonly Pdh pdh = new Pdh();
    readonly Nvml nvml = new Nvml();
    readonly CpuHelper cpuHelper = new CpuHelper();
    volatile Reading latest;

    // 마지막 값. 읽는 스레드가 멈춰 있으면 옛 값을 보여 주지 않고 빈 값을 준다
    public Reading Latest
    {
        get
        {
            Reading r = latest;
            return r == null || r.IsOld ? new Reading() : r;
        }
    }

    public void Start()
    {
        var thread = new Thread(Loop);
        thread.IsBackground = true;
        thread.Name = "sensors";
        thread.Start();
    }

    public void Stop() { stop.Set(); }

    void Loop()
    {
        do { latest = Read(); } while (!stop.WaitOne(1000));
    }

    public Reading Read()
    {
        var r = new Reading();
        Try("Windows 카운터", delegate { pdh.Read(r); });
        Try("메모리", delegate { ReadMemory(r); });
        Try("NVML", delegate { nvml.Read(r); });
        Try("CPU 온도 도우미", delegate { cpuHelper.Read(r); });
        return r;
    }

    // 한 군데가 실패해도 나머지는 계속 보여 준다
    static void Try(string name, Action read)
    {
        try { read(); }
        catch (Exception e) { Log.Once(name, e); }
    }

    static void ReadMemory(Reading r)
    {
        var m = new Native.MEMORYSTATUSEX();
        m.Length = 64;
        if (Native.GlobalMemoryStatusEx(ref m)) r.RamUsed = (m.TotalPhys - m.AvailPhys) / GB;
    }
}
