// 작업표시줄 왼쪽 날씨(위젯) 단추가 어디서 끝나는지 — 그 오른쪽에 붙이려고 3초마다 물어본다
// 탐색기에 물어보는 일이라 늦을 수 있어, 화면을 그리는 스레드가 아니라 따로 돈다
using System;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

sealed class WidgetsButton
{
    sealed class Answer
    {
        public IntPtr Taskbar;
        public int? Right;      // 화면 좌표. null = 날씨 단추가 없음
    }

    const int WeatherWaitMs = 60000;

    static readonly Condition IsWidgets = new PropertyCondition(AutomationElement.AutomationIdProperty, "WidgetsButton");

    readonly ManualResetEvent stop = new ManualResetEvent(false);
    volatile Answer answer;

    public void Start()
    {
        var thread = new Thread(Loop);
        thread.IsBackground = true;
        thread.Name = "widgets";
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    public void Stop() { stop.Set(); }

    // false = 이 작업표시줄에 대해 아직 모름 (띄우지 말고 기다린다)
    public bool TryGetRight(IntPtr taskbar, out int? right)
    {
        Answer a = answer;
        right = a == null ? null : a.Right;
        return a != null && a.Taskbar == taskbar;
    }

    void Loop()
    {
        AutomationElement root = null, button = null;
        IntPtr owner = IntPtr.Zero;
        int? before = null;             // 작업표시줄이 새로 뜨기 전에 날씨 단추가 끝나던 자리
        int since = 0;
        do
        {
            try
            {
                IntPtr taskbar = Native.FindWindow("Shell_TrayWnd", null);
                if (taskbar == IntPtr.Zero) continue;
                if (taskbar != owner)
                {
                    root = null;
                    button = null;
                    owner = taskbar;
                    if (answer != null) before = answer.Right;
                    since = Environment.TickCount;
                }
                if (root == null) root = AutomationElement.FromHandle(taskbar);     // 부를 때마다 메모리가 조금씩 새므로 작업표시줄마다 한 번만
                if (button == null) button = root.FindFirst(TreeScope.Descendants, IsWidgets);

                var next = new Answer();
                next.Taskbar = taskbar;
                if (button != null)
                {
                    Rect box = button.Current.BoundingRectangle;
                    if (box.IsEmpty) button = null;     // 꺼졌거나 새로 만들어짐 → 다음에 다시 찾는다
                    else next.Right = (int)Math.Ceiling(box.Right);
                }

                // 새로 뜬 작업표시줄에서 날씨는 늦게, 처음에는 좁게 나온다. 다 나올 때까지 전에 있던 자리를 비워 둔다
                if (next.Right >= before || unchecked(Environment.TickCount - since) > WeatherWaitMs) before = null;
                else next.Right = before ?? next.Right;
                answer = next;
            }
            catch (ElementNotAvailableException) { root = null; button = null; }     // 새로 만들어짐 → 다음에 다시 찾는다
            catch (Exception e) { root = null; button = null; Log.Once("날씨 단추 찾기", e); }
        }
        while (!stop.WaitOne(3000));
    }
}
