using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────
// LobbyManager : 로비 씬 (시작 화면 + 챕터 선택)
// ─────────────────────────────────────────────────────────────
// 시작 화면 : "게임 시작하기" 버튼(UI_Start_Button)을 눌러야만 챕터 선택으로. 다른 곳을 누르면 아무 일도 없어요. (C-72)
// 챕터 선택 : 물 위 나무 다리 그림(BG_Level_Select)에 숫자 버튼 1(아래) ~ 5(위, 등불 쪽). (C-70)
//             앞 챕터를 깨야 다음 챕터가 열려요 (Progress.IsOpen). 설정 창에서 개발자 모드를 켜면 그 밑에 "열린 챕터" 슬라이드바(1 ~ 5)가
//             나와요. 값을 바꾸면 실제 진행 기록과 챕터 잠금이 바로 바뀌어요.
//             열린 챕터를 누르면 큰 사진 창이 뜨고, 창을 누르면 게임 시작.
//             아직 못 연 챕터는 버튼이 회색 + 잠금 표시이고, 누르면 흔들리기만 해요. 오른쪽 위 톱니는 소리 설정.
//             왼쪽 위 ← 버튼(UI_Back_Button)을 누르면 시작 화면으로 돌아가요. 시작 화면에서는 숨어요. (C-78)
// 칸은 LobbySceneBuilder 가 씬을 조립할 때 채워요.
public class LobbyManager : MonoBehaviour
{
    [Header("화면")]
    [SerializeField] GameObject startPanel;
    [SerializeField] GameObject chapterPanel;
    [SerializeField] GameObject popup;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] RectTransform startButton;     // 살살 커졌다 작아지는 "게임 시작하기" 버튼 (글자는 버튼 안 가운데)
    [SerializeField] GameObject backButton;         // 챕터 선택 왼쪽 위 ← : 시작 화면으로 (C-78)

    [Header("챕터 버튼")]
    [SerializeField] SimpleAnim[] cardAnims;        // 숫자 버튼 5개 (잠긴 것은 누르면 흔들려요)
    [SerializeField] Sprite[] chapterPhotos;        // 큰 사진 창에 띄울 챕터 사진 5장
    [SerializeField] Image[] chapterButtons;        // 다리 위 숫자 버튼 5개 (못 연 챕터는 회색)
    [SerializeField] GameObject[] lockBadges;       // 버튼 위 작은 잠금 표시 5개 (못 연 챕터만 보여요)
    [SerializeField] Material grayMaterial;         // 회색으로 그리는 재질 (FindDokkaebi/UI Grayscale)
    [SerializeField] Color chapter5Tint = Color.white;  // 5챕터 그림이 아직 없으면 어둡게
    [SerializeField] Image popupPhoto;
    [SerializeField] TMP_Text popupName;

    [Header("소리 설정")]
    [SerializeField] Slider bgmSlider;
    [SerializeField] Slider sfxSlider;
    [SerializeField] RectTransform settingsCard;    // 설정 창 카드 : 개발자 모드가 꺼지면 한 줄만큼 짧아져요
    [SerializeField] GameObject[] devOnlyRows;      // 개발자 모드가 켜졌을 때만 보이는 줄 ("열린 챕터" 이름 · 슬라이드바)
    [SerializeField] Slider devChapterSlider;       // 열린 챕터 수 1 ~ 5 (C-76)
    [SerializeField] TMP_Text devChapterNumber;     // 슬라이드바 손잡이 안의 숫자
    [SerializeField] float devOnlyRowHeight = 140f; // 그 줄의 높이 (카드를 줄이는 만큼)

    static readonly string[] Names = { "소풍 준비", "비 오는 날 방 정리", "동생 생일 파티 준비", "도깨비 간식 바구니", "도깨비의 저주" };

    int popupChapter;
    float lastSfxSample;
    float cardFullHeight = -1f;

    void Start()
    {
        Time.timeScale = 1f;
        Sfx.Bgm(Sfx.BgmRoom);
        Sfx.Ambient(null);          // 2챕터 빗소리를 끄고 와요
        popup.SetActive(false);
        settingsPanel.SetActive(false);
        if (ChapterSelect.OpenChaptersOnLobby)
        {
            ChapterSelect.OpenChaptersOnLobby = false;
            ShowChapters();
        }
        else ShowStart();
    }

    void Update()
    {
        if (startButton != null && startPanel.activeSelf)
            startButton.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 3f));
    }

    void ShowStart()
    {
        startPanel.SetActive(true);
        chapterPanel.SetActive(false);
        if (backButton != null) backButton.SetActive(false);
    }

    void ShowChapters()
    {
        startPanel.SetActive(false);
        chapterPanel.SetActive(true);       // 챕터 선택 화면은 자기 배경(다리 그림)을 들고 시작 화면 위를 덮어요
        if (backButton != null) backButton.SetActive(true);
        RefreshChapters();
    }

    /// <summary>열린 챕터는 컬러 버튼, 아직 못 연 챕터는 회색 버튼 + 잠금 표시. 개발자 모드 버튼 · "열린 챕터" 슬라이드바를 움직일 때도 불러요</summary>
    public void RefreshChapters()
    {
        for (int i = 0; i < 5; i++)
        {
            bool open = Progress.IsOpen(i + 1);
            if (chapterButtons != null && i < chapterButtons.Length && chapterButtons[i] != null) chapterButtons[i].material = open ? null : grayMaterial;
            if (lockBadges != null && i < lockBadges.Length && lockBadges[i] != null) lockBadges[i].SetActive(!open);
        }
    }

    /// <summary>[버튼] 시작 화면의 "게임 시작하기" 버튼</summary>
    public void StartTap()
    {
        Sfx.Play(Sfx.Tap);
        ShowChapters();
    }

    /// <summary>[버튼] 챕터 선택 왼쪽 위 ← : 시작 화면으로 돌아가요 (C-78)</summary>
    public void BackToStart()
    {
        Sfx.Play(Sfx.Tap);
        popup.SetActive(false);
        ShowStart();
    }

    /// <summary>[버튼] 챕터 숫자 버튼 누르기 (index = 0 ~ 4)</summary>
    public void ChapterTap(int index)
    {
        int chapter = index + 1;
        if (!Progress.IsOpen(chapter))
        {
            if (cardAnims != null && index < cardAnims.Length && cardAnims[index] != null)
                cardAnims[index].Play(SimpleAnim.Kind.Shake);
            return;
        }
        Sfx.Play(Sfx.Tap);
        popupChapter = chapter;
        if (chapterPhotos != null && index < chapterPhotos.Length) popupPhoto.sprite = chapterPhotos[index];
        popupPhoto.color = chapter == 5 ? chapter5Tint : Color.white;
        popupName.text = Names[index];
        popup.SetActive(true);
    }

    /// <summary>[버튼] 큰 사진 창 누르기 : 게임 시작</summary>
    public void PopupPlay()
    {
        Sfx.Play(Sfx.Tap);
        ChapterSelect.PlayChapter(popupChapter);
    }

    /// <summary>[버튼] 창 바깥 누르기 : 닫기</summary>
    public void ClosePopup()
    {
        if (!popup.activeSelf) return;
        Sfx.Play(Sfx.Tap);
        popup.SetActive(false);
    }

    /// <summary>[버튼] 오른쪽 위 톱니</summary>
    public void ToggleSettings()
    {
        Sfx.Play(Sfx.Tap);
        bool open = !settingsPanel.activeSelf;
        if (open)
        {
            bgmSlider.SetValueWithoutNotify(Sfx.BgmVolume);
            sfxSlider.SetValueWithoutNotify(Sfx.SfxVolume);
            RefreshSettings();
        }
        settingsPanel.SetActive(open);
        Time.timeScale = 1f;        // 로비에서는 멈출 게 없어요
    }

    /// <summary>개발자 모드가 켜졌을 때만 "열린 챕터" 줄을 보여 주고, 꺼지면 그 줄만큼 카드를 줄여요.
    /// 설정 창을 열 때와 "개발자 모드" 버튼을 누를 때 불러요 (C-71 · C-76)</summary>
    public void RefreshSettings()
    {
        bool dev = DevMode.On;
        int count = Progress.OpenChapterCount;
        if (devChapterSlider != null) devChapterSlider.SetValueWithoutNotify(count);
        if (devChapterNumber != null) devChapterNumber.text = count.ToString();
        if (devOnlyRows != null)
            foreach (var row in devOnlyRows) if (row != null) row.SetActive(dev);
        if (settingsCard != null)
        {
            if (cardFullHeight < 0f) cardFullHeight = settingsCard.sizeDelta.y;
            settingsCard.sizeDelta = new Vector2(settingsCard.sizeDelta.x, dev ? cardFullHeight : cardFullHeight - devOnlyRowHeight);
        }
    }

    /// <summary>[버튼] 설정 창의 닫기 · 창 바깥 누르기</summary>
    public void CloseSettings()
    {
        if (!settingsPanel.activeSelf) return;
        Sfx.Play(Sfx.Tap);
        settingsPanel.SetActive(false);
    }

    /// <summary>[슬라이더] 개발자 모드 "열린 챕터" 수 1 ~ 5 (저장돼요, C-76). 뒤의 챕터 버튼 잠금을 바로 바꿔요</summary>
    public void SetDevOpenChapters(float value)
    {
        if (!DevMode.On) return;
        Progress.SetOpenChapterCount(Mathf.RoundToInt(value));
        if (devChapterNumber != null) devChapterNumber.text = Progress.OpenChapterCount.ToString();
        Sfx.Play(Sfx.Tap);
        RefreshChapters();
    }

    /// <summary>[슬라이더] 배경음 볼륨 (저장돼요)</summary>
    public void SetBgmVolume(float volume) => Sfx.BgmVolume = volume;

    /// <summary>[슬라이더] 효과음 볼륨 (저장돼요). 움직이면 톡 소리를 들려줘요</summary>
    public void SetSfxVolume(float volume)
    {
        Sfx.SfxVolume = volume;
        if (Time.unscaledTime - lastSfxSample < 0.15f) return;
        lastSfxSample = Time.unscaledTime;
        Sfx.Play(Sfx.Tap);
    }
}
