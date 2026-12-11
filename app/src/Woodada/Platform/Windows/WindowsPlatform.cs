using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Microsoft.Win32;

namespace Woodada.Platform.Windows;

/// <summary>Windows: 작업표시줄 위를 달린다.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsPlatform : IPlatform
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string DataRoot => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public string BarName => Loc.T("작업표시줄", "taskbar");
    public string StartupMenuLabel => Loc.T("Windows 시작 시 실행", "Start with Windows");
    public bool CanDetectFullScreen => true;

    // ───────── 어디서 달릴지 ─────────

    /// <summary>
    /// 자동 숨김 중에는 작업표시줄 창이 화면 밖으로 밀려나 있으므로, 실제 창 위치를 쓰면
    /// 작업표시줄이 내려갈 때 러너도 같이 내려간다.
    /// </summary>
    public ScreenBar FindBar(Screen screen)
    {
        var monitor = MonitorHandle(screen);
        foreach (var hwnd in EnumerateTaskbars())
        {
            if (Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST) != monitor) continue;
            if (!Win32.GetWindowRect(hwnd, out var r)) continue;
            var rect = new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            return new ScreenBar(rect, EdgeOf(rect, screen.Bounds), screen.Bounds, true);
        }
        // "모든 디스플레이에 작업 표시줄 표시"가 꺼져 있으면 보조 모니터엔 작업표시줄이 없다.
        return ScreenBar.None(screen.Bounds);
    }

    /// <summary>주 모니터는 Shell_TrayWnd, 나머지 모니터는 Shell_SecondaryTrayWnd 창이 작업표시줄이다.</summary>
    private static IEnumerable<IntPtr> EnumerateTaskbars()
    {
        var primary = Win32.FindWindow("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero) yield return primary;

        IntPtr prev = IntPtr.Zero;
        while (true)
        {
            prev = Win32.FindWindowEx(IntPtr.Zero, prev, "Shell_SecondaryTrayWnd", null);
            if (prev == IntPtr.Zero) yield break;
            yield return prev;
        }
    }

    private static BarEdge EdgeOf(PixelRect bar, PixelRect screen)
    {
        var c = bar.Center;
        var sc = screen.Center;
        if (bar.Width >= bar.Height) return c.Y >= sc.Y ? BarEdge.Bottom : BarEdge.Top;
        return c.X >= sc.X ? BarEdge.Right : BarEdge.Left;
    }

    private static IntPtr MonitorHandle(Screen screen) => screen.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

    /// <summary>\\.\DISPLAY1 같은 장치 이름. 예전 버전 설정 파일에 이 값이 들어 있다.</summary>
    public string ScreenKey(Screen screen) => DeviceName(screen) ?? $"{screen.Bounds.X},{screen.Bounds.Y}";

    private static string? DeviceName(Screen screen)
    {
        var info = new Win32.MONITORINFOEX { cbSize = Marshal.SizeOf<Win32.MONITORINFOEX>() };
        return Win32.GetMonitorInfo(MonitorHandle(screen), ref info) ? info.szDevice : null;
    }

    /// <summary>
    /// 알림 상태는 시스템 전체 값 하나라서 어느 모니터가 전체 화면인지는 알려 주지 않는다.
    /// 게임·전체 화면 창이면 맨 앞 창이 고양이가 달리는 모니터에 있을 때만 숨긴다.
    /// 발표 모드는 발표자 보기를 다른 모니터에 띄우는 경우가 많아 모든 모니터에서 숨긴다.
    /// </summary>
    public bool IsFullScreenAppActive(Screen screen)
    {
        if (Win32.SHQueryUserNotificationState(out int state) != 0) return false;
        return state switch
        {
            Win32.QUNS_PRESENTATION_MODE => true,
            Win32.QUNS_RUNNING_D3D_FULL_SCREEN => IsForegroundOn(screen),
            // 바탕화면 창도 화면 전체를 덮어서, 바탕화면 보기(Win+D)나 바탕화면 빈 곳 클릭으로
            // 바탕화면이 맨 앞에 오면 BUSY가 온다. 그때 숨기면 다른 앱을 띄울 때까지 고양이가 사라진다.
            Win32.QUNS_BUSY => !IsDesktopForeground() && IsForegroundOn(screen),
            _ => false,
        };
    }

    public IDisposable WatchForeground(Action onChange) => new ForegroundWatcher(onChange);

    /// <summary>
    /// EVENT_SYSTEM_FOREGROUND를 받는다. OUTOFCONTEXT라 훅을 건 스레드(UI 스레드)의 메시지 루프로 온다.
    /// 콜백 대리자를 필드에 잡아 둬야 GC가 치우지 않는다.
    /// </summary>
    private sealed class ForegroundWatcher : IDisposable
    {
        private readonly Win32.WinEventProc _proc;
        private IntPtr _hook;

        public ForegroundWatcher(Action onChange)
        {
            _proc = (_, _, _, _, _, _, _) => onChange();
            _hook = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0,
                Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);
        }

        public void Dispose()
        {
            if (_hook == IntPtr.Zero) return;
            Win32.UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }

    /// <summary>맨 앞 창이 이 모니터에 있는지. 창이 두 모니터에 걸쳐 있으면 더 많이 겹친 쪽으로 친다.</summary>
    private static bool IsForegroundOn(Screen screen)
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return true; // 모르면 예전처럼 숨긴다
        var monitor = MonitorHandle(screen);
        return monitor == IntPtr.Zero || Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST) == monitor;
    }

    /// <summary>맨 앞 창이 바탕화면(Progman, 바탕화면 보기·배경 슬라이드쇼 중엔 WorkerW)인지.</summary>
    private static bool IsDesktopForeground()
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;
        var buf = new char[32];
        int n = Win32.GetClassName(hwnd, buf, buf.Length);
        return new string(buf, 0, n) is "Progman" or "WorkerW";
    }

    // ───────── 오버레이 창 ─────────

    /// <summary>클릭을 통과시키고(TRANSPARENT), 포커스를 뺏지 않고(NOACTIVATE), Alt+Tab에 안 뜨게(TOOLWINDOW) 한다.</summary>
    public void PrepareOverlay(Window window)
    {
        if (window.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == IntPtr.Zero) return;
        long ex = Win32.GetWindowLongPtr(hwnd, Win32.GWL_EXSTYLE).ToInt64();
        ex |= Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOOLWINDOW;
        Win32.SetWindowLongPtr(hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex));
    }

    /// <summary>작업표시줄도 topmost라 클릭하면 우리 창 위로 올라온다.</summary>
    public void KeepOverlayOnTop(Window window)
    {
        if (window.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == IntPtr.Zero) return;
        Win32.SetWindowPos(hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_NOOWNERZORDER);
    }

    /// <summary>
    /// WDA_EXCLUDEFROMCAPTURE는 Windows 10 2004(빌드 19041)부터 있다. 그 전 버전에서는 같은 값이 WDA_MONITOR로 읽혀
    /// 캡처에 검은 사각형이 남으니 옵션을 숨긴다.
    /// </summary>
    public bool CanHideFromCapture => Environment.OSVersion.Version.Build >= 19041;

    public void SetOverlayCaptureVisible(Window window, bool visible)
    {
        if (!CanHideFromCapture) return;
        if (window.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == IntPtr.Zero) return;
        // 실패해도(원격 데스크톱 등) 고양이는 달린다. 캡처에 찍힐 뿐이다.
        Win32.SetWindowDisplayAffinity(hwnd, visible ? Win32.WDA_NONE : Win32.WDA_EXCLUDEFROMCAPTURE);
    }

    /// <summary>
    /// Avalonia는 투명 창을 DWM "뒤 흐림" 꼼수로 그린다. 여기에 클릭 통과용 WS_EX_LAYERED를 더한 창을 캡처에서 빼면
    /// 캡처 도구(Win+Shift+S 등)에 창 자리가 검은 띠로 남는다. 그래서 캡처에서 뺄 때는 그림을
    /// UpdateLayeredWindow로 직접 넘기는 진짜 반투명 창으로 그린다. 이러면 DWM이 투명한 곳을 알아 깨끗하게 빠진다.
    /// </summary>
    public bool CaptureHidingNeedsLayeredSurface => true;

    public ILayeredSurface CreateLayeredSurface() => new LayeredSurface();

    // ───────── 지표 ─────────

    private readonly ProcessorUtility _processorUtility = new();

    /// <summary>작업 관리자와 같은 값(ProcessorUtility). 카운터를 못 열면 null이라 GetSystemTimes 값을 쓴다.</summary>
    public double? ReadCpuPercent() => _processorUtility.Read();

    /// <summary>
    /// 작업 관리자 값을 못 읽을 때 쓰는 예비 값. 작업 관리자보다 낮게 나온다.
    /// kernel 시간에 idle이 포함돼 있으므로 전체 = kernel + user.
    /// </summary>
    public bool TryReadCpuTimes(out ulong idle, out ulong total)
    {
        idle = total = 0;
        if (!Win32.GetSystemTimes(out long i, out long kernel, out long user)) return false;
        idle = (ulong)i;
        total = (ulong)(kernel + user);
        return true;
    }

    public double? ReadMemoryPercent()
    {
        var mem = new Win32.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Win32.MEMORYSTATUSEX>() };
        if (!Win32.GlobalMemoryStatusEx(ref mem)) return null;
        // dwMemoryLoad는 정수 %라서 총량/가용량으로 소수점까지 계산한다(속도가 계단식으로 바뀌지 않게).
        return mem.ullTotalPhys > 0
            ? 100.0 * (mem.ullTotalPhys - mem.ullAvailPhys) / mem.ullTotalPhys
            : mem.dwMemoryLoad;
    }

    /// <summary>
    /// 작업표시줄은 앱 모드가 아니라 "기본 Windows 모드"를 따른다. 그래서 Avalonia가 읽는 앱 테마와 다를 수 있다.
    /// 값이 없으면 Windows 11 기본값인 어두운 작업표시줄로 본다.
    /// </summary>
    public bool IsBarLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int v && v != 0;
    }

    // ───────── 자동 실행 ─────────

    public bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(AppInfo.StartupName) is string;
    }

    public bool CanRegisterStartupHere => true;

    public void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled) key.SetValue(AppInfo.StartupName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(AppInfo.StartupName, throwOnMissingValue: false);
    }

    /// <summary>
    /// 옛 이름으로 "시작 시 실행"이 등록돼 있으면 새 이름·현재 exe 경로로 옮긴다.
    /// 그대로 두면 로그인할 때 없는 exe를 실행하려다 실패한다.
    /// </summary>
    public void MigrateLegacyStartup()
    {
        if (AppInfo.IsDev) return; // 진짜 앱의 시작 프로그램 등록은 진짜 앱만 정리한다
        string[] legacyNames = { "Udada", "TaskbarRunner" };
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        if (key is null) return;
        bool hadLegacy = false;
        foreach (var name in legacyNames)
        {
            if (key.GetValue(name) is null) continue;
            key.DeleteValue(name, throwOnMissingValue: false);
            hadLegacy = true;
        }
        if (hadLegacy && key.GetValue(AppInfo.StartupName) is null)
            key.SetValue(AppInfo.StartupName, $"\"{Environment.ProcessPath}\"");
    }

    // ───────── 모니터 실제 크기 (EDID) ─────────

    public MonitorSize? MeasureMonitor(Screen screen)
    {
        try
        {
            if (DeviceName(screen) is not { } device) return null;
            if (ReadEdid(device) is not { } edid || ParseSize(edid) is not { } size) return null;
            return new MonitorSize(size.WidthMm, size.HeightMm, ParseName(edid));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// 노트북 내장 화면은 패널 회사(LGD, AUO, BOE 등) 코드가 오는데, 브랜드 표에 없어 붙지 않는다.
    /// </summary>
    public ushort? MonitorVendorId(Screen screen)
    {
        try
        {
            if (DeviceName(screen) is not { } device || ReadEdid(device) is not { } e) return null;
            if (e.Length < 10 || !e.AsSpan(0, 8).SequenceEqual(EdidHeader)) return null;
            return (ushort)(e[8] << 8 | e[9]);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// \\.\DISPLAY1 → 모니터 장치 경로(\\?\DISPLAY#VSCE635#5&amp;6d461c1&amp;0&amp;UID4353#{…}) →
    /// HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\VSCE635\5&amp;6d461c1&amp;0&amp;UID4353\Device Parameters\EDID
    /// </summary>
    private static byte[]? ReadEdid(string deviceName)
    {
        var dd = new Win32.DISPLAY_DEVICE { cb = Marshal.SizeOf<Win32.DISPLAY_DEVICE>() };
        if (!Win32.EnumDisplayDevices(deviceName, 0, ref dd, Win32.EDD_GET_DEVICE_INTERFACE_NAME)) return null;

        var parts = dd.DeviceID?.Split('#');
        if (parts is not { Length: >= 3 }) return null;
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{parts[1]}\{parts[2]}\Device Parameters");
        return key?.GetValue("EDID") as byte[];
    }

    private static readonly byte[] EdidHeader = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 };

    /// <summary>
    /// 첫 번째 상세 타이밍 블록(54~71)에 mm 단위 크기가 있다. 없으면 기본 블록(21·22)의 cm 단위 크기를 쓴다.
    /// 값이 없거나 말이 안 되면(TV가 0이나 엉터리를 보내는 경우) null.
    /// </summary>
    private static (int WidthMm, int HeightMm)? ParseSize(byte[] e)
    {
        if (e.Length < 128 || !e.AsSpan(0, 8).SequenceEqual(EdidHeader)) return null;

        int w = 0, h = 0;
        bool isTiming = e[54] != 0 || e[55] != 0; // 픽셀 클럭이 0이면 타이밍이 아닌 설명 블록
        if (isTiming)
        {
            w = e[66] | (e[68] >> 4) << 8;
            h = e[67] | (e[68] & 0x0F) << 8;
        }
        if (!MonitorPitch.Plausible(w, h))
        {
            w = e[21] * 10;
            h = e[22] * 10;
        }
        return MonitorPitch.Plausible(w, h) ? (w, h) : null;
    }

    /// <summary>설명 블록 중 태그 0xFC가 모델명이다.</summary>
    private static string? ParseName(byte[] e)
    {
        for (int d = 54; d + 18 <= Math.Min(e.Length, 126); d += 18)
        {
            if (e[d] != 0 || e[d + 1] != 0 || e[d + 3] != 0xFC) continue;
            string name = Encoding.ASCII.GetString(e, d + 5, 13).Split('\n')[0].Trim();
            return name.Length > 0 ? name : null;
        }
        return null;
    }
}
