using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────
// PcPhoneFrame : PC(Windows) 실행 파일에서 폰 세로 화면을 창 가운데에 그대로 보여 줘요 (C-84)
// ─────────────────────────────────────────────────────────────
// 게임은 폰 세로 화면(S22, 1080x2340) 기준이에요. 수업 제출용 PC 실행 파일은 1920x1080 가로 창이라
// 그대로 두면 배경이 가로로 늘어나 흐리고 잘려요 (C-83).
// 그래서 씬이 열릴 때마다 Canvas 아래 모든 것을 가운데 "PhoneArea"(1080x2340) 안으로 옮기고,
// 화면 높이에 맞춰 줄여요. 양옆은 검은색이에요. PhoneArea 밖은 그리지도 않고 눌러도 아무 일 없어요 (RectMask2D).
// 폰 · 웹에서는 아무것도 안 해요. 에디터에서 확인할 때만 Temp/pcframe.flag 파일이 있으면 켜져요.
static class PcPhoneFrame
{
    const float PhoneWidth = 1080f;
    const float PhoneHeight = 2340f;
    const string AreaName = "PhoneArea";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Enabled()) SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static bool Enabled()
    {
#if UNITY_EDITOR
        return System.IO.File.Exists("Temp/pcframe.flag");
#else
        return Application.platform == RuntimePlatform.WindowsPlayer;
#endif
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.backgroundColor = Color.black;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay) Wrap(canvas);
        }
    }

    static void Wrap(Canvas canvas)
    {
        Transform t = canvas.transform;
        if (t.Find(AreaName) != null) return;

        // 화면 높이가 폰 높이 2340 이 되게 (폭은 PhoneArea 밖이라 상관없어요)
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(PhoneWidth, PhoneHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
        }

        var area = new GameObject(AreaName, typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        area.SetParent(t, false);
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0.5f, 0.5f);
        area.sizeDelta = new Vector2(PhoneWidth, PhoneHeight);
        area.anchoredPosition = Vector2.zero;

        // 원래 순서 그대로 옮겨요 (순서가 같아야 겹치는 모습도 같아요)
        var children = new List<Transform>();
        foreach (Transform c in t) if (c != area) children.Add(c);
        foreach (var c in children) c.SetParent(area, false);
    }
}
