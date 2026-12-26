using System.Diagnostics;
using System.Runtime.Versioning;

namespace Woodada.Platform.Mac;

/// <summary>
/// 켜진 화면이 있는지 본다. 맥은 덮개를 닫고 자는 동안에도 잠깐씩 화면 없이 깨어나(DarkWake) 앱을 돌린다.
/// 이때 앱을 켜면 Avalonia가 화면 갱신 타이머(CVDisplayLink)를 못 만들고 예외로 죽는다.
/// 업데이트 직후 이렇게 죽어 고양이가 며칠째 안 보인 적이 있다(2026-12-23, v2.1.1).
/// </summary>
[SupportedOSPlatform("macos")]
internal static class MacDisplayGate
{
    /// <summary>화면을 쓸 수 있는지만 보고 종료 코드(0이면 된다)로 알려 주는 실행.</summary>
    private const string ProbeArg = "--probe-display";

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    /// <summary><see cref="ProbeArg"/>로 떴으면 확인 결과를 종료 코드에 넣고 true. 호출한 쪽은 바로 끝내야 한다.</summary>
    public static bool TryRunProbe(string[] args)
    {
        if (!args.Contains(ProbeArg)) return false;
        Environment.ExitCode = CanStartUi() ? 0 : 1;
        return true;
    }

    /// <summary>Avalonia가 켜질 때 하는 일(CVDisplayLink 만들기)을 똑같이 해 본다. 확인 자체를 못 하면 된다고 본다.</summary>
    public static bool CanStartUi()
    {
        try
        {
            int result = MacNative.CVDisplayLinkCreateWithActiveCGDisplays(out var link);
            if (link != IntPtr.Zero) MacNative.CVDisplayLinkRelease(link);
            return result == 0;
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>
    /// 화면을 쓸 수 있을 때까지 기다린다. 이 프로세스가 화면 없음을 한 번 봤으면 화면이 켜진 뒤에도 예전 상태를
    /// 볼 수 있어서, 그때마다 새 프로세스를 띄워 확인한다.
    /// </summary>
    public static void WaitUntilUiCanStart()
    {
        do Thread.Sleep(PollInterval);
        while (!ProbeInNewProcess());
    }

    private static bool ProbeInNewProcess()
    {
        try
        {
            using var probe = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ProbeArg) { UseShellExecute = false })!;
            if (probe.WaitForExit(TimeSpan.FromSeconds(30))) return probe.ExitCode == 0;
            probe.Kill();
            return false;
        }
        catch (Exception)
        {
            return true; // 확인할 길이 없으면 끝없이 기다리기보다 켜 본다
        }
    }

    /// <summary>
    /// 잠들지 않은 화면이 하나라도 있는지. 떠 있는 앱이 업데이트를 지금 설치해도 되는지 볼 때 쓴다.
    /// 못 읽으면 업데이트가 영영 밀리지 않게 있다고 본다.
    /// </summary>
    public static bool HasAwakeDisplay()
    {
        try
        {
            var displays = new uint[16];
            if (MacNative.CGGetActiveDisplayList((uint)displays.Length, displays, out uint count) != 0) return true;
            return displays.Take((int)count).Any(id => !MacNative.CGDisplayIsAsleep(id));
        }
        catch (Exception)
        {
            return true;
        }
    }
}
