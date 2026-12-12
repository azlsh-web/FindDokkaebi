using UnityEngine;

// ─────────────────────────────────────────────────────────────
// ItemData : "물건 하나"에 필요한 데이터 (2026-12 StageData 에서 이름을 바꿈, .meta GUID 는 그대로)
// ─────────────────────────────────────────────────────────────
// - ScriptableObject 는 "씬에 올리지 않는 데이터 파일"이에요.
//   Project 창에서 우클릭 → Create → 찾아라도깨비 → Item Data 로 만들 수 있어요.
// - 코드(GameManager)는 그대로 두고, 이 데이터 파일만 바꾸면 단계 내용이 바뀌어요.
// - 파일 : Assets/Data/Ch1_Bat ~ Ch5_PatBag (챕터 번호 + 물건 이름)
//
// 기획서 3장 "단계별로 추가되는 요소" 표가 colorMode 와 features 로 들어가 있어요.
//   1 방망이 : 검정 형태          → BlackOnly
//   2 가방   : + 패턴             → BlackOnly (특징에 패턴이 추가)
//   3 돗자리 : + 빨강·노랑·파랑    → Primaries
//   4 김밥   : + 두 색 혼합        → MixTwo
//   5 친구   : + 자유 혼합         → MixFree

/// <summary>그리기 화면에서 쓸 수 있는 색 도구의 범위</summary>
public enum ColorMode
{
    BlackOnly,   // 검정 펜만
    Primaries,   // 검정 + 빨강·노랑·파랑
    MixTwo,      // + 두 가지 색 섞기
    MixFree,     // + 두 가지 이상(2~3가지) 색 섞기
}

/// <summary>
/// 자동 판정(LocalJudge)이 이 특징을 "어떤 계산으로" 확인할지.
/// AI(OpenAI) 판정은 criteria 글을 읽고, 자동 판정은 이 값을 보고 계산해요.
/// </summary>
public enum AutoCheck
{
    LongHandle,         // 가늘고 긴 부분이 있다 (방망이 손잡이)
    ThickHead,          // 한쪽 끝이 손잡이보다 굵다 (방망이 머리)
    Spikes,             // 머리 둘레에 뾰족한 돌기가 2개 이상
    RectOutline,        // 네모난 외곽 (가방 몸체, 돗자리)
    HandleOnTop,        // 몸체 위쪽에 손잡이
    InnerPocket,        // 몸체 안에 닫힌 작은 네모 (주머니)
    PocketStripes,      // 주머니 안 가로 줄무늬 2줄 이상
    CrossLines,         // 안쪽을 네 칸으로 나누는 가로선 + 세로선
    ColorAt,            // 정해진 칸(area)의 주된 색이 color
    RoundBlackRing,     // 둥근 검은 테두리 (김 테두리)
    WhiteInside,        // 테두리 안쪽이 대부분 흰색 (밥)
    ColorInside,        // 테두리 안쪽에 color 조각이 있다 (김밥 재료)
    PersonShape,        // 동그란 머리 + 아래로 이어진 몸 (사람)
    ShirtStripes,       // 상의 안 가로 줄무늬 2줄 이상
    ShirtColor,         // 상의의 주된 색이 color
    PantsColor,         // 하의의 주된 색이 color
    ColorBands,         // 외곽 안이 색 띠 네 줄로 나뉨 (돗자리)
    ColorInZone,        // 그림의 위(area=Head)·가운데(Body)·아래(Legs) 부분에 color 가 충분히 있다 (친구)
    BatShape,           // 굵은 머리 + 돌기 (방망이 형태)
    BagShape,           // 네모 몸체 + 위쪽 손잡이 + 앞주머니 (가방 형태)
    BandOrder,          // 맨 위와 맨 아래가 파랑, 그 사이에 위에서부터 빨강 · 노랑 (돗자리 색)
    IngredientLayout,   // 재료가 위에 둘, 아래에 하나 (김밥 배치)
    PigTails,           // 머리 양옆으로 튀어나온 양 갈래 (친구 형태)
    PocketPatch,        // 멜빵바지 주머니 자리의 검은 천 조각 (친구 패턴)
    RoundOutline,       // 색과 관계없이 둥글게 둘러진 외곽 (김밥 형태)
}

/// <summary>자동 판정에서 쓰는 색 이름 (HSV 로 구분)</summary>
public enum InkColor { Black, Red, Yellow, Blue, Green, Orange, Purple, Brown }

/// <summary>ColorAt 이 볼 칸 (화면에서 보이는 방향 기준)</summary>
public enum Area
{
    TopLeft, TopRight, BottomBoth,      // (예전 4칸 돗자리)
    Band2, Band3, BothEnds,             // 돗자리 띠 : 위에서 두 번째 · 세 번째 · 맨 위와 맨 아래
    Head, Body, Legs,                   // 친구 : 머리 · 몸통(상의) · 다리(하의)
}

/// <summary>판정할 특징 하나 (기획서의 F1, F2 …)</summary>
[System.Serializable]
public class Feature
{
    [Tooltip("특징 번호. AI 판정 JSON 의 featureId 와 같아야 해요. 예) F1")]
    public string id = "F1";

    [Tooltip("화면에 보일 짧은 이름. 예) 길쭉한 손잡이")]
    public string name;

    [Tooltip("AI 에게 알려줄 충족 기준 (기획서 부록 B 의 '충족 기준')")]
    [TextArea(2, 5)]
    public string criteria;

    [Header("자동 판정 (기획서 6장 대체 기술 : HSV 색 분석 + 모양 계산)")]
    public AutoCheck check;
    [Tooltip("색을 보는 판정(ColorAt, ColorInside, ShirtColor, PantsColor)에서 쓸 색")]
    public InkColor color;
    [Tooltip("ColorAt 에서 볼 칸")]
    public Area area;
}

[CreateAssetMenu(fileName = "NewItem", menuName = "찾아라도깨비/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("단계 정보")]
    public int stageNumber = 1;

    [Tooltip("그려야 할 대상 이름. 예) 방망이")]
    public string targetName = "방망이";

    [Header("도구")]
    public ColorMode colorMode = ColorMode.BlackOnly;

    [Header("그림")]
    [Tooltip("3초 동안 보여줄 원본(정답) 그림")]
    public Sprite originalSprite;

    [Header("판정")]
    [Tooltip("색과 무늬를 제외하고 형태만 평가해요 (1챕터).")]
    public bool shapeOnly;

    [Tooltip("판정 서버에서 이 물건의 프롬프트를 찾는 이름. 비워 두면 1챕터 규칙대로 (picnic-shape-N)")]
    public string serverKey;

    [Tooltip("AI 에게 알려줄 목표 대상 설명 (기획서 부록 B 의 '목표 대상')")]
    [TextArea(3, 6)]
    public string targetDescription;

    [Tooltip("그림에 들어 있어야 할 특징들 (순서대로 F1, F2 …)")]
    public Feature[] features;

    [Tooltip("판정 조합별 오답 그림. F1부터 순서대로 X를 1로 읽은 값 - 1번 칸. 기준 2개: OX, XO, XX / 기준 3개: OOX, OXO, OXX, XOO, XOX, XXO, XXX")]
    public Sprite[] wrongSprites = new Sprite[0];

    // 배포된 판정 서버(Server/judge/stages.json)의 이름. 예전 소풍 게임의 단계 번호(1~5)와 겹치지 않게 나눠요.
    public string ServerStageKey => !string.IsNullOrEmpty(serverKey) ? serverKey : shapeOnly ? $"picnic-shape-{stageNumber}" : stageNumber.ToString();

    /// <summary>판정 기준을 전부 놓쳤을 때 가져오는 물건.</summary>
    public Sprite AllWrongSprite => wrongSprites != null && wrongSprites.Length > 0
        ? wrongSprites[wrongSprites.Length - 1] : null;

    /// <summary>F1부터의 O/X 조합에 대응하는 그림. 재시도 횟수는 그림 선택에 쓰지 않아요.</summary>
    public Sprite SpriteFor(bool[] present)
    {
        if (features == null || features.Length == 0 || present == null || present.Length != features.Length)
            throw new System.ArgumentException("판정 결과는 이 물건의 특징 수와 같아야 해요.", nameof(present));
        int missing = 0;
        foreach (bool ok in present) missing = (missing << 1) | (ok ? 0 : 1);
        if (missing == 0) return originalSprite;
        if (wrongSprites == null || missing > wrongSprites.Length || wrongSprites[missing - 1] == null)
        {
            Debug.LogError($"{name}: 판정 조합 {missing}의 오답 그림이 연결되지 않았어요.", this);
            return null;
        }
        return wrongSprites[missing - 1];
    }

    /// <summary>화면에 보일 단계 제목. 예) 1단계 방망이</summary>
    public string Title => $"{stageNumber}단계 {targetName}";
}
