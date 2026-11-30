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
    const string AllOpenKey = "chapters_all_open";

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

    /// <summary>설정 창의 "챕터 모두 열기" 버튼 상태 (테스트용, C-70). 켠 상태는 저장되고, 깬 기록은 바꾸지 않아요.
    /// 개발자 모드가 켜져 있을 때만 버튼이 보이고 효과도 있어요 (C-71, AllOpenActive)</summary>
    public static bool AllOpen
    {
        get => PlayerPrefs.GetInt(AllOpenKey, 0) == 1;
        set { PlayerPrefs.SetInt(AllOpenKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>"챕터 모두 열기"가 지금 효과가 있는지 : 개발자 모드와 챕터 모두 열기가 둘 다 켜져 있어야 해요 (C-71)</summary>
    public static bool AllOpenActive => DevMode.On && AllOpen;

    /// <summary>로비에서 이 챕터를 시작할 수 있는지 : 진행대로 열렸거나, 개발자 모드에서 "챕터 모두 열기"가 켜져 있으면</summary>
    public static bool CanEnter(int chapter) => chapter >= 1 && chapter <= 5 && (AllOpenActive || IsOpen(chapter));

    /// <summary>저장한 진행을 모두 지워요 (테스트용). "챕터 모두 열기" 설정은 그대로 둬요</summary>
    public static void ResetAll()
    {
        for (int i = 1; i <= 5; i++) PlayerPrefs.DeleteKey(ClearedKey + i);
        PlayerPrefs.DeleteKey(BatFoundKey);
        PlayerPrefs.DeleteKey(BatKnownKey);
        PlayerPrefs.Save();
    }
}
