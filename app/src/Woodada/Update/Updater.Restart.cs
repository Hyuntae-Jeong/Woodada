using System.Diagnostics;

namespace Woodada.Update;

/// <summary>
/// 트레이 메뉴의 "재시작". 지금 실행 파일을 그대로 새로 띄우고, 새 앱은 지금 앱이 끝나길 기다렸다가 실행 잠금을 잡는다.
/// 개발용 빌드에서 누르면 개발용이, 설치한 앱에서 누르면 설치한 앱이 다시 뜬다(같은 실행 파일이라 저절로 그렇다).
/// macOS .app은 업데이트 재실행과 같은 이유로 open -n으로 띄운다(로그인 항목으로 뜬 앱의 자식은 launchd가 함께 정리한다).
/// 개발용 빌드(dev.sh)는 .app 밖의 실행 파일이라 그대로 띄우고, dev.sh가 넣어 둔 DOTNET_ROOT는 환경 변수로 이어받는다.
/// </summary>
internal static partial class Updater
{
    /// <summary>재시작으로 뜬 앱이면 이전 앱이 끝나길 기다린다. 아니면 바로 돌아온다.</summary>
    public static void WaitForRestartedApp(string[] args)
    {
        if (args.Contains(WaitPidArg) && !WaitForPreviousApp(args))
            Log("재시작: 이전 앱이 30초 안에 끝나지 않았습니다");
    }

    /// <summary>
    /// 새 앱을 띄운다. 성공하면 true이고, 호출한 쪽은 바로 종료해야 한다.
    /// keepArgs는 새 앱에 그대로 넘길 지금 앱의 인자(업데이트 알림 표시 등). 기다릴 PID는 지금 앱 것으로 바꾼다.
    /// </summary>
    public static bool StartRestart(string[]? keepArgs = null)
    {
        var args = new List<string>(keepArgs ?? []);
        int old = args.IndexOf(WaitPidArg);
        if (old >= 0) args.RemoveRange(old, Math.Min(2, args.Count - old));
        args.Add(WaitPidArg);
        args.Add(Environment.ProcessId.ToString());
        try
        {
            if (OperatingSystem.IsMacOS() && RunningBundle() is { } bundle)
            {
                // -n: 같은 번들 ID의 앱(지금 앱)이 떠 있어도 새로 띄운다.
                var (code, error) = Run("/usr/bin/open", ["-n", bundle, "--args", .. args]);
                if (code != 0) throw new IOException(error);
            }
            else
            {
                string exe = Environment.ProcessPath ?? throw new InvalidOperationException("실행 파일 경로를 모릅니다");
                var start = new ProcessStartInfo(exe)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(exe)!,
                };
                foreach (string a in args) start.ArgumentList.Add(a);
                Process.Start(start);
            }
        }
        catch (Exception ex)
        {
            Log($"재시작: 새 앱을 띄우지 못했습니다: {ex.Message}");
            return false;
        }
        return true;
    }

    /// <summary>
    /// 개발용 앱의 "재시작": 고친 코드가 들어갔는지 보려고 누르는 것이라, 실행 파일을 그대로 띄우지 않고
    /// dev.cmd(macOS는 dev.sh)를 창에 띄워 다시 빌드한 뒤 띄운다. 빌드 출력과 오류가 그 창에 보인다.
    /// 스크립트는 이 앱이 끝나길 기다렸다가 빌드한다(실행 파일이 잠겨 있으면 덮어쓰지 못한다).
    /// 실행 파일 위쪽 폴더에서 스크립트를 못 찾으면 false이고, 그때는 그냥 재시작한다.
    /// 성공하면 true이고, 호출한 쪽은 바로 종료해야 한다.
    /// </summary>
    public static bool StartDevRebuild()
    {
        string script = OperatingSystem.IsWindows() ? "dev.cmd" : "dev.sh";
        if (FindDevScript(script) is not { } path) return false;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // 셸 실행이라 새 콘솔 창이 뜬다. 빌드가 실패하면 그 창이 오류를 보여 주고 멈춰 있다.
                var start = new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! };
                start.ArgumentList.Add("restart");
                Process.Start(start);
            }
            else
            {
                // 터미널 창에서 돌려야 빌드 출력이 보인다. open은 인자를 넘길 수 없어 스크립트를 그대로 연다.
                var (code, error) = Run("/usr/bin/open", "-a", "Terminal", path);
                if (code != 0) throw new IOException(error);
            }
        }
        catch (Exception ex)
        {
            Log($"재시작: 다시 빌드하지 못했습니다: {ex.Message}");
            return false;
        }
        return true;
    }

    /// <summary>실행 파일(app/src/Woodada/bin/Debug/net9.0/)에서 위로 올라가며 app/dev.cmd를 찾는다.</summary>
    private static string? FindDevScript(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, name);
            if (File.Exists(path) && Directory.Exists(Path.Combine(dir.FullName, "src", "Woodada"))) return path;
        }
        return null;
    }
}
