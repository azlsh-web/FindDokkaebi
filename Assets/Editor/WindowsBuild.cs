using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// WindowsBuild : PC(Windows) 창 모드 실행 파일 만들기 (에디터 전용)
// ─────────────────────────────────────────────────────────────
// 메뉴 [Tools → 찾아라도깨비 → PC(Windows) 창 모드 빌드] (또는 Temp/windows.flag 파일)
//   → Builds/Windows/FindDokkaebi.exe (+ FindDokkaebi_Data 폴더 등). 폴더째 묶어서 "Game Build.zip" 으로 내요.
//   → 결과 한 줄은 Temp/windows_result.txt
//
// 수업 최종 제출 07 : "1920x1080 창 모드, 전체 화면이 아닌 창 모드 실행 파일"
//   - 게임은 세로 화면이라, 가로 1920x1080 창에서는 가운데 폭 1080 Frame 에 게임이 그대로 있고
//     양옆에는 배경이 더 보여요 (Canvas 가 Expand 라서, 씬 조립 도구 설명 참고).
//   - 창 크기는 바꾸지 못하게 해요 (세로로 길게 늘이면 화면이 어긋나지 않게).
//   - 빌드가 끝나면 원래 플랫폼으로 돌아가요 (웹 빌드가 다시 느려지지 않게).
//   - Builds 폴더는 결과물이라 Git 에 올리지 않아요 (.gitignore)
[InitializeOnLoad]
static class WindowsBuild
{
    const string Flag = "Temp/windows.flag";
    const string OutDir = "Builds/Windows";
    const string ExeName = "FindDokkaebi.exe";
    const string ResultFile = "Temp/windows_result.txt";
    static double nextCheck;

    static WindowsBuild()
    {
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        if (!File.Exists(Flag) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        File.Delete(Flag);
        Build();
    }

    [MenuItem("Tools/찾아라도깨비/PC(Windows) 창 모드 빌드")]
    public static void Build()
    {
        BuildTarget before = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup beforeGroup = BuildPipeline.GetBuildTargetGroup(before);

        // 창 모드 1920x1080, 크기 고정
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.runInBackground = true;
        JudgeServer.ExportPrompts();   // 판정 서버가 쓸 프롬프트도 같이 최신으로

        if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Lobby.unity", "Assets/Scenes/Game.unity" },   // 로비가 먼저 열려요
            locationPathName = Path.Combine(OutDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary sum = report.summary;
        string line = $"{sum.result} size={sum.totalSize / 1024 / 1024}MB time={sum.totalTime.TotalSeconds:0}s errors={sum.totalErrors}";
        File.WriteAllText(ResultFile, line);
        Debug.Log("[Windows 빌드] " + line + " → " + OutDir);

        // 원래 플랫폼으로 되돌리기
        if (before != BuildTarget.StandaloneWindows64) EditorUserBuildSettings.SwitchActiveBuildTarget(beforeGroup, before);
    }
}
