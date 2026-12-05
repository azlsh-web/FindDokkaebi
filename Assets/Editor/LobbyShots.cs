using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────
// LobbyShots : 로비 챕터 선택 화면 사진 찍기 (에디터 전용, C-70)
// ─────────────────────────────────────────────────────────────
// 메뉴 [Tools → 찾아라도깨비 → 로비 사진 찍기] 또는 Temp/mvp_lobbyshots.flag
//   → 로비 씬을 Play 해서 1챕터만 깬 상태, 개발자 모드 꺼짐으로 아래 6장을 Temp/LobbyShots/ 에 찍어요.
//     0_시작 ("게임 시작하기" 버튼, C-72) → 1_잠김 (1 · 2 열림, 3 ~ 5 회색 + 잠금 표시) → 2_설정_개발자꺼짐 (챕터 모두 열기 줄 없음)
//     → 3_설정_개발자켜짐 (개발자 모드 · 챕터 모두 열기를 켠 뒤) → 4_모두열기 → 5_팝업 (5챕터 큰 사진)
//   → 끝나면 진행 저장 값과 "챕터 모두 열기" · 개발자 모드 설정을 원래대로 돌려놓고, 열려 있던 씬을 다시 열어요.
// 게임 씬의 자동 테스트(MvpSelfTest)는 로비를 Play 하지 않아서, 로비 화면은 이 도구로 눈으로 확인해요.
[InitializeOnLoad]
static class LobbyShots
{
    const string LobbyPath = "Assets/Scenes/Lobby.unity";
    const string Flag = "Temp/mvp_lobbyshots.flag";
    public const string OutDir = "Temp/LobbyShots";
    const string RunningKey = "LobbyShots.Running";
    const string SavedKey = "LobbyShots.Saved";
    const string SceneKey = "LobbyShots.Scene";
    static double nextCheck;
    static bool refreshed;

    static LobbyShots()
    {
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        if (!File.Exists(Flag) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!refreshed) { refreshed = true; AssetDatabase.Refresh(); return; }      // 바뀐 코드를 먼저 읽고 다음 확인 때 시작
        refreshed = false;
        File.Delete(Flag);
        Run();
    }

    [MenuItem("Tools/찾아라도깨비/로비 사진 찍기")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
        Directory.CreateDirectory(OutDir);

        // 사람이 쌓아 둔 진행 · 설정을 적어 두고, 1챕터만 깬 상태로 찍어요
        string s = "";
        for (int c = 1; c <= 5; c++) s += Progress.IsCleared(c) ? "1" : "0";
        s += Progress.BatKnown ? (Progress.BatFound ? "F" : "L") : "-";
        s += Progress.DevOpenCountSaved ? Progress.DevOpenCount.ToString() : "-";
        s += DevMode.On ? "1" : "0";
        SessionState.SetString(SavedKey, s);
        SessionState.SetString(SceneKey, EditorSceneManager.GetActiveScene().path);
        Progress.ResetAll();
        Progress.MarkCleared(1);
        Progress.ClearDevOpenCount();
        DevMode.On = false;

        EditorSceneManager.OpenScene(LobbyPath);
        PlayerSettings.runInBackground = true;
        SessionState.SetBool(RunningKey, true);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunningKey, false))
        {
            SessionState.SetBool(RunningKey, false);
            new GameObject("LobbyShotDirector").AddComponent<Director>();
        }
        if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetString(SavedKey, "") != "")
        {
            string s = SessionState.GetString(SavedKey, "");
            SessionState.EraseString(SavedKey);
            Progress.ResetAll();
            for (int c = 1; c <= 5; c++) if (s[c - 1] == '1') Progress.MarkCleared(c);
            if (s[5] != '-') Progress.BatFound = s[5] == 'F';
            if (s[6] == '-') Progress.ClearDevOpenCount(); else Progress.DevOpenCount = s[6] - '0';
            if (s.Length > 7) DevMode.On = s[7] == '1';
            string scene = SessionState.GetString(SceneKey, "");
            if (scene != "" && scene != LobbyPath && File.Exists(scene)) EditorSceneManager.OpenScene(scene);
            Debug.Log("[로비 사진] " + (File.Exists(Path.Combine(OutDir, "done.txt")) ? "다 찍었어요 : " : "중간에 멈췄어요 : ") + OutDir);
        }
    }

    class Director : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1.0f);
            var mgr = FindFirstObjectByType<LobbyManager>();
            yield return Capture("0_시작");          // 시작 화면 : "게임 시작하기" 버튼 (C-72)
            mgr.StartTap();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Capture("1_잠김");
            mgr.ToggleSettings();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("2_설정_개발자꺼짐");     // 열린 챕터 줄이 없어요 (C-71)
            Press("DevModeButton");
            yield return new WaitForSecondsRealtime(0.4f);
            SetSlider("DevChaptersSlider", 3);              // 열린 챕터 3 (C-76)
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("3_설정_개발자켜짐_3챕터");
            SetSlider("DevChaptersSlider", 5);
            yield return new WaitForSecondsRealtime(0.4f);
            mgr.CloseSettings();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("4_모두열기");
            mgr.ChapterTap(4);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("5_팝업");
            File.WriteAllText(Path.Combine(OutDir, "done.txt"), "ok");
            EditorApplication.ExitPlaymode();
        }

        // 켜져 있는 슬라이더 중 이름이 같은 것을 그 값으로 옮겨요 (손으로 끈 것처럼 onValueChanged 도 불려요)
        static void SetSlider(string name, float value)
        {
            foreach (var sl in FindObjectsByType<Slider>(FindObjectsSortMode.None))
                if (sl.name == name) { sl.value = value; return; }
            Debug.LogError($"[로비 사진] {name} 을 못 찾았어요");
        }

        // 켜져 있는 버튼 중 이름이 같은 것을 눌러요 (숨은 버튼은 못 찾아요)
        static void Press(string name)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.name == name) { b.onClick.Invoke(); return; }
            Debug.LogError($"[로비 사진] {name} 을 못 찾았어요");
        }

        static IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null) yield break;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
