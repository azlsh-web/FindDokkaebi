using UnityEngine;

// ─────────────────────────────────────────────────────────────
// Progress : 어디까지 했는지 저장 (PlayerPrefs)
// ─────────────────────────────────────────────────────────────
// 챕터 번호는 1부터예요 (1 ~ 5).
// 로비(챕터 선택)와 게임 씬이 같이 써요.
public static class Progress
{
    const string ClearedKey = "chapter_cleared_";
    const string BatFoundKey = "bat_found";
    const string BatKnownKey = "bat_known";
    const string DevOpenKey = "dev_open_chapters";

    /// <summary>이 챕터를 끝까지 깼는지</summary>
    public static bool IsCleared(int chapter) => PlayerPrefs.GetInt(ClearedKey + chapter, 0) == 1;

    /// <summary>이 챕터를 깼다고 저장</summary>
    public static void MarkCleared(int chapter)
    {
        PlayerPrefs.SetInt(ClearedKey + chapter, 1);
        PlayerPrefs.Save();
    }

    /// <summary>1챕터에서 방망이를 찾았는지. 값을 정하면 BatKnown 도 같이 true 가 돼요.</summary>
    public static bool BatFound
    {
        get => PlayerPrefs.GetInt(BatFoundKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(BatFoundKey, value ? 1 : 0);
            PlayerPrefs.SetInt(BatKnownKey, 1);
            PlayerPrefs.Save();
        }
    }

    /// <summary>1챕터를 끝까지 해서 방망이를 찾았는지 못 찾았는지 이미 정해졌는지 (BatFound 를 한 번이라도 정했으면 true)</summary>
    public static bool BatKnown => PlayerPrefs.GetInt(BatKnownKey, 0) == 1;

    /// <summary>들어갈 수 있는 챕터인지. 1챕터는 늘 열려 있고, 다른 챕터는 바로 앞 챕터를 깨야 열려요 (5챕터도).</summary>
    public static bool IsOpen(int chapter) => chapter == 1 || (chapter >= 2 && chapter <= 5 && IsCleared(chapter - 1));

    /// <summary>진행 기록대로라면 열린 챕터 수 (1 ~ 5)</summary>
    public static int RealOpenCount
    {
        get
        {
            int n = 1;
            while (n < 5 && IsOpen(n + 1)) n++;
            return n;
        }
    }

    /// <summary>개발자 모드 설정 창의 "열린 챕터" 슬라이드바 값 (1 ~ 5, C-76). 1 = 1챕터만, 5 = 모두 열림.
    /// 처음엔 진행 기록대로의 값이고, 움직이면 저장돼요. 깬 기록은 바꾸지 않아요</summary>
    public static int DevOpenCount
    {
        get => Mathf.Clamp(PlayerPrefs.HasKey(DevOpenKey) ? PlayerPrefs.GetInt(DevOpenKey) : RealOpenCount, 1, 5);
        set { PlayerPrefs.SetInt(DevOpenKey, Mathf.Clamp(value, 1, 5)); PlayerPrefs.Save(); }
    }

    /// <summary>슬라이드바를 한 번이라도 움직였는지 (테스트 · 사진 찍기가 원래대로 돌려놓을 때 써요)</summary>
    public static bool DevOpenCountSaved => PlayerPrefs.HasKey(DevOpenKey);

    /// <summary>슬라이드바 값을 지워서 다시 진행 기록대로의 값에서 시작하게 해요 (테스트 · 사진 찍기용)</summary>
    public static void ClearDevOpenCount()
    {
        PlayerPrefs.DeleteKey(DevOpenKey);
        PlayerPrefs.Save();
    }

    /// <summary>로비에서 이 챕터를 시작할 수 있는지 : 개발자 모드가 켜져 있으면 슬라이드바 값까지 열린 것처럼,
    /// 꺼져 있으면 진행 기록대로 (C-76)</summary>
    public static bool CanEnter(int chapter) => chapter >= 1 && chapter <= 5 && (DevMode.On ? chapter <= DevOpenCount : IsOpen(chapter));

    /// <summary>저장한 진행을 모두 지워요 (테스트용). 개발자 모드 슬라이드바 값은 그대로 둬요</summary>
    public static void ResetAll()
    {
        for (int i = 1; i <= 5; i++) PlayerPrefs.DeleteKey(ClearedKey + i);
        PlayerPrefs.DeleteKey(BatFoundKey);
        PlayerPrefs.DeleteKey(BatKnownKey);
        PlayerPrefs.Save();
    }
}
