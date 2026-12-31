// 작업표시줄 안에 붙는 창 — 탐색기 안으로 코드를 넣지 않고, 작업표시줄의 자식 창으로 만든다
// 🔴 자식 창은 작업표시줄과 입력 처리를 같이 쓴다. 이 창의 스레드가 멈추면 작업표시줄도 굳을 수 있으므로
//    여기서는 기다리는 일(센서 읽기 · 탐색기에 물어보기)을 하지 않는다
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class Bar : NativeWindow, IDisposable
{
    public const string Title = "Taskbar_Monitor";

    public event EventHandler RightClicked;

    IntPtr dc, dib, oldBitmap;
    Bitmap surface;
    Rectangle shown;        // 지금 자리 (작업표시줄 안 좌표). 비어 있으면 숨은 상태

    // 탐색기가 다시 뜨면 작업표시줄도 이 창도 새로 만들어야 한다
    public void Attach(IntPtr taskbar)
    {
        if (Handle != IntPtr.Zero && Native.IsWindow(Handle) && Native.GetAncestor(Handle, Native.GA_PARENT) == taskbar) return;
        DestroyHandle();
        shown = Rectangle.Empty;

        var p = new CreateParams();
        p.Caption = Title;
        p.Parent = taskbar;
        p.Style = Native.WS_CHILD | Native.WS_CLIPSIBLINGS;
        p.ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOPARENTNOTIFY;
        CreateHandle(p);
        Log.Write("작업표시줄에 붙임");
    }

    public void Show(IntPtr taskbar, Rectangle place, Painter painter, Reading reading, bool lightTheme)
    {
        PrepareSurface(place.Size);
        using (Graphics g = Graphics.FromImage(surface)) painter.Paint(g, place.Size, reading, lightTheme);
        Native.GdiFlush();

        var size = new Native.SIZE();
        size.Width = place.Width;
        size.Height = place.Height;
        var origin = new Native.POINT();
        var blend = new Native.BLENDFUNCTION();
        blend.SourceConstantAlpha = 255;
        blend.AlphaFormat = Native.AC_SRC_ALPHA;
        if (!Native.UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref origin, 0, ref blend, Native.ULW_ALPHA))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "UpdateLayeredWindow");

        // 자리가 바뀌었거나 작업표시줄의 다른 창이 위로 올라왔을 때만 다시 올린다
        if (place != shown || Native.GetWindow(taskbar, Native.GW_CHILD) != Handle)
        {
            if (!Native.SetWindowPos(Handle, Native.HWND_TOP, place.X, place.Y, place.Width, place.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "SetWindowPos");
            shown = place;
        }
    }

    public void Hide()
    {
        if (shown.IsEmpty) return;
        Native.ShowWindow(Handle, Native.SW_HIDE);
        shown = Rectangle.Empty;
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case Native.WM_MOUSEACTIVATE:
                m.Result = (IntPtr)Native.MA_NOACTIVATE;
                return;
            case Native.WM_SETCURSOR:               // 맡기지 않으면 앞 창에서 쓰던 모양(글자 입력 · 크기 조절)이 남는다
                Cursor.Current = Cursors.Arrow;
                m.Result = (IntPtr)1;
                return;
            case Native.WM_RBUTTONUP:
                if (RightClicked != null) RightClicked(this, EventArgs.Empty);
                return;
        }
        base.WndProc(ref m);
    }

    // 투명도까지 담는 그림판. 크기가 바뀔 때만 새로 만든다
    void PrepareSurface(Size size)
    {
        if (surface != null && surface.Size == size) return;
        FreeSurface();

        var info = new Native.BITMAPINFOHEADER();
        info.Size = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
        info.Width = size.Width;
        info.Height = -size.Height;     // 음수 = 위에서 아래로
        info.Planes = 1;
        info.BitCount = 32;

        IntPtr bits;
        dc = Native.CreateCompatibleDC(IntPtr.Zero);
        dib = Native.CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateDIBSection");
        oldBitmap = Native.SelectObject(dc, dib);
        surface = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits);
    }

    void FreeSurface()
    {
        if (surface != null) { surface.Dispose(); surface = null; }
        if (oldBitmap != IntPtr.Zero) { Native.SelectObject(dc, oldBitmap); oldBitmap = IntPtr.Zero; }
        if (dib != IntPtr.Zero) { Native.DeleteObject(dib); dib = IntPtr.Zero; }
        if (dc != IntPtr.Zero) { Native.DeleteDC(dc); dc = IntPtr.Zero; }
    }

    public void Dispose()
    {
        DestroyHandle();
        FreeSurface();
    }
}
