using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>로비 설정 창의 "챕터 모두 열기" 줄 : 누를 때마다 켜짐 ↔ 꺼짐 (테스트용, C-70). 개발자 모드 버튼(DevModeToggle)과 같은 모양이에요</summary>
public class AllChaptersToggle : MonoBehaviour
{
    [SerializeField] TMP_Text stateText;
    [SerializeField] Image back;
    [SerializeField] Sprite onSprite;
    [SerializeField] Sprite offSprite;

    void OnEnable() => Refresh();

    /// <summary>[버튼] 챕터 모두 열기 켜기 ↔ 끄기 (같은 버튼에 LobbyManager.RefreshChapters 도 이어 둬요)</summary>
    public void Toggle()
    {
        Progress.AllOpen = !Progress.AllOpen;
        Sfx.Play(Sfx.Tap);
        Refresh();
    }

    void Refresh()
    {
        if (stateText != null) stateText.text = Progress.AllOpen ? "켜짐" : "꺼짐";
        if (back != null) back.sprite = Progress.AllOpen ? onSprite : offSprite;
    }
}
