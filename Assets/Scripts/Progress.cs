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
    public static int OpenChapterCount
    {
        get
        {
            for (int chapter = 5; chapter >= 2; chapter--)
                if (IsOpen(chapter)) return chapter;
            return 1;
        }
    }

    /// <summary>로비에서 정한 챕터까지 열리도록 실제 진행 기록을 저장해요.</summary>
    public static void SetOpenChapterCount(int count)
    {
        count = Mathf.Clamp(count, 1, 5);
        for (int chapter = 1; chapter <= 4; chapter++)
        {
            if (chapter < count) PlayerPrefs.SetInt(ClearedKey + chapter, 1);
            else PlayerPrefs.DeleteKey(ClearedKey + chapter);
        }
        if (count < 5) PlayerPrefs.DeleteKey(ClearedKey + 5);
        PlayerPrefs.Save();
    }

    /// <summary>저장한 진행을 모두 지워요 (테스트용)</summary>
    public static void ResetAll()
    {
        for (int i = 1; i <= 5; i++) PlayerPrefs.DeleteKey(ClearedKey + i);
        PlayerPrefs.DeleteKey(BatFoundKey);
        PlayerPrefs.DeleteKey(BatKnownKey);
        PlayerPrefs.Save();
    }
}
