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

    /// <summary>새 앱을 띄운다. 성공하면 true이고, 호출한 쪽은 바로 종료해야 한다.</summary>
    public static bool StartRestart()
    {
        string pid = Environment.ProcessId.ToString();
        try
        {
            if (OperatingSystem.IsMacOS() && RunningBundle() is { } bundle)
            {
                // -n: 같은 번들 ID의 앱(지금 앱)이 떠 있어도 새로 띄운다.
                var (code, error) = Run("/usr/bin/open", "-n", bundle, "--args", WaitPidArg, pid);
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
                start.ArgumentList.Add(WaitPidArg);
                start.ArgumentList.Add(pid);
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
}
