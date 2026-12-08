using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────
// LobbySceneBuilder : 로비 씬(Assets/Scenes/Lobby.unity) 자동 조립 도구 (에디터 전용)
// ─────────────────────────────────────────────────────────────
// 메뉴 [Tools → 찾아라도깨비 → 로비 씬 만들기] 를 누르거나,
// Temp/mvp_lobby.flag 파일이 생기면 (아래 LobbyAutoBuild) 조립해요.
// 시작 화면 + 챕터 선택 + 사진 팝업 + 소리 설정 창이 한 씬에 들어 있고, 로직은 LobbyManager 에 있어요.
// 끝나면 Build Settings 에 [Lobby, Game] 순서로 등록해요.
// 좌표는 모두 1080 x 1899 화면 기준, 왼쪽 위에서 (x, y, 폭, 높이) 예요.
public static class LobbySceneBuilder
{
    const string ScenePath = "Assets/Scenes/Lobby.unity";
    const string GameScenePath = "Assets/Scenes/Game.unity";
    const string SpriteFolder = "Assets/Sprites";
    const string FontPath = "Assets/Fonts/Jua-Regular SDF.asset";
    const string FallbackFontPath = "Assets/Fonts/NotoSansKR-Regular SDF.asset";
    const float K = 1080f / 2248f;
    const float FrameHeight = 3952f * K;      // ≈ 1899 (게임 씬과 같은 기준)

    static readonly Color RoomColor = new Color32(248, 241, 227, 255);
    static readonly Color OutlineColor = new Color32(74, 43, 22, 255);
    static readonly Color CreamColor = new Color32(251, 245, 231, 255);
    static readonly Color DarkPhoto = new Color(0.35f, 0.35f, 0.42f, 1f);   // 5챕터 그림이 아직 없을 때

    // 챕터 선택 화면 (C-70) : 아트팀 다리 그림 2248 x 3952. 왼쪽 가장자리 검은 세로 줄(0 ~ 7px)이 안 보이게 왼쪽 10px 를 잘라 보여요
    const float LevelW = 2248f, LevelH = 3952f, LevelCrop = 10f;
    // 숫자 버튼 1(아래) ~ 5(위, 등불 쪽) 의 가운데 자리 : 그림을 폭 1080 으로 줄였을 때(1080 x 1899)의 좌표. 다리 길을 따라 놓았어요
    static readonly Vector2[] LevelButtonCenters = { new Vector2(330, 1575), new Vector2(470, 1360), new Vector2(650, 1145), new Vector2(540, 935), new Vector2(810, 760) };
    static readonly Vector2 LevelButtonSize = new Vector2(290, 194);      // 그림 400 x 267 과 같은 비율. 손가락으로 누르기 넉넉하게
    const float LockSize = 96f;                                           // 버튼 오른쪽 위에 얹는 잠금 표시

    // 시작 화면 "게임 시작하기" 버튼 (C-72) : 예전 글씨 자리(가운데 y ≈ 1653)에 폭 640, 글자는 버튼 테두리와 같은 진한 밤색
    const float StartButtonX = 220f, StartButtonY = 1586f, StartButtonW = 640f;
    static readonly Color StartTextColor = new Color32(69, 31, 27, 255);

    static TMP_FontAsset font;
    static Sprite cardSprite, pillCoral, pillCream, circleSprite;

    [MenuItem("Tools/찾아라도깨비/로비 씬 만들기")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath) ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
        EnsureSprites();
        EnsureLevelSelectSprites();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 새 씬을 연 "뒤에" 그림을 불러와야 연결이 끊기지 않아요
        cardSprite = Ui("Common_Card");
        pillCoral = Ui("Common_ButtonCoral");
        pillCream = Ui("Common_ButtonCream");
        circleSprite = Sp("UI/Common_Circle.png");
        Sprite bgStart = Sp("Background/BG_Start.png");
        Sprite levelBg = Sp("LevelSelect/BG_Level_Select.png");
        Sprite lockBadge = Sp("LevelSelect/UI_Lock_Badge.png");
        Sprite picnicPhoto = Sp("UI/Chapter_Picnic.png");
        Sprite forestPhoto = Sp("Chapter5/Chapter_Forest.png");
        Sprite rainPhoto = Sp("Chapter2/Chapter_Rain.png") ?? picnicPhoto;          // 2~4챕터 사진 (임시 그림, 없으면 소풍 사진)
        Sprite birthdayPhoto = Sp("Chapter3/Chapter_Birthday.png") ?? picnicPhoto;
        Sprite snackPhoto = Sp("Chapter4/Chapter_Snack.png") ?? picnicPhoto;
        Material grayMaterial = GrayMaterial();
        bool forestMissing = forestPhoto == null;
        if (forestMissing) forestPhoto = picnicPhoto;       // 아직 없으면 소풍 그림을 어둡게

        // 카메라 · EventSystem · Canvas
        var cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RoomColor;

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, FrameHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        Transform root = canvasGo.transform;

        // 시작 화면 배경 : 화면을 꽉 채워요 (챕터 선택 화면은 자기 배경을 들고 이 위를 덮어요)
        var bg = NewImage("Background", root, Color.white);
        bg.sprite = bgStart;
        Stretch(bg.rectTransform);
        var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 2248f / 3952f;
        bg.raycastTarget = false;

        // 가운데 폭 1080 "Frame"
        var frameGo = new GameObject("Frame", typeof(RectTransform));
        frameGo.transform.SetParent(root, false);
        var frameRt = (RectTransform)frameGo.transform;
        frameRt.anchorMin = new Vector2(0.5f, 0f);
        frameRt.anchorMax = new Vector2(0.5f, 1f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = Vector2.zero;
        frameRt.sizeDelta = new Vector2(1080f, 0f);
        Transform frame = frameGo.transform;

        var mgrGo = new GameObject("LobbyManager");
        var mgr = mgrGo.AddComponent<LobbyManager>();

        // ── 시작 화면 : "게임 시작하기" 버튼을 눌러야만 챕터 선택 (C-72) ──
        var startPanel = NewPanel("StartPanel", frame);
        var startContent = NewContent(startPanel);
        NewSprite("TitleLogo", startContent, Ui("Title_Logo"), 180, 90, 720, 522);
        var boy = NewSprite("TitleBoy", startContent, Sp("Characters/Char_Boy_Normal.png"), 74, 826, 400, 608);
        Anim(boy.gameObject, SimpleAnim.Kind.Gentle, 1.2f, 0f, 15f);
        var dok = NewSprite("TitleDokkaebi", startContent, Sp("Characters/Char_Dokkaebi_Normal.png"), 506, 946, 500, 488);
        Anim(dok.gameObject, SimpleAnim.Kind.Gentle, 1.2f, 0.5f, 15f);
        // 아트팀 버튼 판(UI_Start_Button, 1844 x 388, 글자 없음) 안 가운데에 로비 글꼴(Jua, 미리 구운 글자)로 "게임 시작하기"
        var startImg = NewImage("StartButton", startContent, Color.white);
        startImg.sprite = Sp("LevelSelect/UI_Start_Button.png");
        startImg.preserveAspect = true;
        G(startImg.rectTransform, StartButtonX, StartButtonY, StartButtonW, StartButtonW * 388f / 1844f);
        var startButton = startImg.gameObject.AddComponent<Button>();
        startButton.transition = Selectable.Transition.None;
        var startText = NewText("StartText", startImg.transform, "게임 시작하기", 64, StartTextColor);
        Stretch(startText.rectTransform);
        startText.alignment = TextAlignmentOptions.Center;

        // ── 챕터 선택 (C-70) : 물 위 나무 다리 그림에 숫자 버튼 5개 ──
        // 버튼이 다리 길 위에 그대로 있게, 화면 크기와 상관없이 그림과 버튼을 한 묶음(LevelBackground)으로 늘리고 줄여요.
        // 그래서 이 화면은 폭 1080 Frame 이 아니라 Canvas 에 바로 두고, 시작 화면 배경 위를 통째로 덮어요.
        var chapterPanel = NewPanel("ChapterPanel", root);
        chapterPanel.SetSiblingIndex(bg.transform.GetSiblingIndex() + 1);      // 시작 화면 배경 바로 위, Frame(톱니) 아래
        var levelGo = new GameObject("LevelBackground", typeof(RectTransform));
        levelGo.transform.SetParent(chapterPanel, false);
        var levelRt = (RectTransform)levelGo.transform;
        Stretch(levelRt);
        var levelFitter = levelGo.AddComponent<AspectRatioFitter>();
        levelFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        levelFitter.aspectRatio = (LevelW - LevelCrop) / LevelH;
        var levelPic = NewImage("Picture", levelRt, Color.white);
        levelPic.sprite = levelBg;
        levelPic.raycastTarget = false;
        Stretch(levelPic.rectTransform);
        levelPic.rectTransform.anchorMin = new Vector2(-LevelCrop / (LevelW - LevelCrop), 0f);     // 왼쪽 10px 는 묶음 밖(화면 밖)으로

        var chapterButtons = new Button[5];
        var cardAnims = new SimpleAnim[5];
        var buttonImages = new Image[5];
        var lockBadges = new GameObject[5];
        Sprite[] photos = { picnicPhoto, rainPhoto, birthdayPhoto, snackPhoto, forestPhoto };
        for (int n = 0; n < 5; n++)
        {
            var holder = new GameObject($"Chapter_{n + 1}", typeof(RectTransform));
            holder.transform.SetParent(levelRt, false);
            LevelBox((RectTransform)holder.transform, LevelButtonCenters[n], LevelButtonSize);

            // 버튼 그림은 늘 넣고, 아직 못 연 챕터는 LobbyManager 가 회색 재질 + 잠금 표시로 바꿔요 (깬 기록은 실행할 때 읽어요)
            var img = NewImage("Button", holder.transform, Color.white);
            img.sprite = Sp($"LevelSelect/Level_Button_{n + 1}.png");
            img.preserveAspect = true;
            Stretch(img.rectTransform);
            chapterButtons[n] = img.gameObject.AddComponent<Button>();
            chapterButtons[n].transition = Selectable.Transition.None;
            cardAnims[n] = Anim(img.gameObject, SimpleAnim.Kind.None, 0.4f, 0f, 18f);
            buttonImages[n] = img;

            var lockImg = NewImage("Lock", img.transform, Color.white);
            lockImg.sprite = lockBadge;
            lockImg.preserveAspect = true;
            lockImg.raycastTarget = false;
            var lrt = lockImg.rectTransform;          // 버튼 오른쪽 위 모서리에 살짝 걸쳐요
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.86f, 0.9f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(LockSize, LockSize);
            lockBadges[n] = lockImg.gameObject;
        }

        // ── 위 줄 톱니 (두 화면 모두) ──
        var topGo = new GameObject("TopBar", typeof(RectTransform));
        topGo.transform.SetParent(frame, false);
        var topRt = (RectTransform)topGo.transform;
        topRt.anchorMin = new Vector2(0f, 1f);
        topRt.anchorMax = new Vector2(1f, 1f);
        topRt.pivot = new Vector2(0.5f, 1f);
        topRt.anchoredPosition = Vector2.zero;
        topRt.sizeDelta = new Vector2(0f, 200f);
        var gearImg = NewImage("SettingsButton", topRt, Color.white);
        gearImg.sprite = Ui("HUD_SettingsButton");
        gearImg.preserveAspect = true;
        G(gearImg.rectTransform, 902, 45, 110, 112);
        var gearButton = gearImg.gameObject.AddComponent<Button>();
        // 챕터 선택 왼쪽 위 ← (C-78) : 아트팀 그림 UI_Back_Button. 톱니와 좌우 대칭 자리, 시작 화면에서는 LobbyManager 가 숨겨요
        var backImg = NewImage("BackButton", topRt, Color.white);
        backImg.sprite = Sp("LevelSelect/UI_Back_Button.png");
        backImg.preserveAspect = true;
        G(backImg.rectTransform, 1080 - 902 - 110, 45, 110, 112);
        var backButton = backImg.gameObject.AddComponent<Button>();

        // ── 큰 사진 창 : 어둡게 덮고, 창을 누르면 게임 시작 · 바깥을 누르면 닫기 ──
        var popup = NewEmpty("Popup", root);
        var popupDim = popup.gameObject.AddComponent<Image>();
        popupDim.color = new Color(0f, 0f, 0f, 0.55f);
        var popupDimButton = popup.gameObject.AddComponent<Button>();
        popupDimButton.transition = Selectable.Transition.None;
        var popupContent = NewContent(popup);
        var popupCard = NewImage("PopupCard", popupContent, Color.white);
        popupCard.sprite = cardSprite;
        popupCard.type = Image.Type.Sliced;
        popupCard.pixelsPerUnitMultiplier = 1f / K;
        G(popupCard.rectTransform, 80, 460, 920, 800);
        var popupCardButton = popupCard.gameObject.AddComponent<Button>();
        popupCardButton.transition = Selectable.Transition.None;
        var popupPhoto = NewImage("Photo", popupCard.transform, Color.white);
        popupPhoto.raycastTarget = false;
        PIn(popupPhoto.rectTransform, 40, 40, 840, 600);
        var popupName = NewText("Name", popupCard.transform, "", 80, OutlineColor);
        PIn(popupName.rectTransform, 0, 660, 920, 140);

        // ── 소리 설정 창 : 60,770,960,360 = [왼쪽 110 빈칸] [두 줄 슬라이더] [닫기 110] ──
        var settings = NewEmpty("SettingsPanel", root);
        var settingsDim = settings.gameObject.AddComponent<Image>();
        settingsDim.color = new Color(0f, 0f, 0f, 0.45f);
        var settingsDimButton = settings.gameObject.AddComponent<Button>();
        settingsDimButton.transition = Selectable.Transition.None;
        var settingsContent = NewContent(settings);
        var settingsCard = NewImage("SettingsCard", settingsContent, Color.white);
        settingsCard.sprite = cardSprite;
        settingsCard.type = Image.Type.Sliced;
        settingsCard.pixelsPerUnitMultiplier = 1f / K;
        G(settingsCard.rectTransform, 60, 700, 960, 640);
        var closeButton = NewCloseButton("CloseHolder", settingsContent, Sp("UI/Mix_CloseIcon.png"));
        G((RectTransform)closeButton.transform.parent, 890, 720, 110, 110);
        var bgmSlider = VolumeRow("BgmSlider", "배경음", settingsContent, 770);
        var sfxSlider = VolumeRow("SfxSlider", "효과음", settingsContent, 910);
        // 개발자 모드 (C-66) : 누를 때마다 켜짐 ↔ 꺼짐. 켜면 판정을 AI 대신 O · X 로 골라요
        var devButton = ToggleRow("DevMode", "개발자 모드", settingsContent, 1050, out Image devBack, out TMP_Text devState);
        var devToggle = devBack.gameObject.AddComponent<DevModeToggle>();
        UnityEventTools.AddPersistentListener(devButton.onClick, devToggle.Toggle);
        UnityEventTools.AddPersistentListener(devButton.onClick, mgr.RefreshSettings);    // 밑의 "열린 챕터" 줄을 보이기 ↔ 숨기기 (C-71 · C-76)
        UnityEventTools.AddPersistentListener(devButton.onClick, mgr.RefreshChapters);    // 저장된 진행 기록대로 챕터를 다시 보여 줘요
        var devSo = new SerializedObject(devToggle);
        Set(devSo, "stateText", devState);
        Set(devSo, "back", devBack);
        Set(devSo, "onSprite", pillCoral);
        Set(devSo, "offSprite", pillCream);
        devSo.ApplyModifiedPropertiesWithoutUndo();
        // 열린 챕터 (C-76, 테스트용, C-70 · C-71 의 "챕터 모두 열기" 버튼 대신) : 1 ~ 5 칸으로 딱딱 끊기는 슬라이드바, 손잡이 안에 숫자.
        //   개발자 모드가 켜졌을 때만 이 줄이 보이고(LobbyManager.RefreshSettings), 값을 바꾸면 진행 기록에 저장돼요
        var devSlider = VolumeRow("DevChaptersSlider", "열린 챕터", settingsContent, 1190);
        var devLabel = settingsContent.Find("DevChaptersSliderLabel").GetComponent<TMP_Text>();
        devLabel.fontSize = 52;
        G(devLabel.rectTransform, 90, 1195, 300, 90);
        devSlider.wholeNumbers = true;
        devSlider.minValue = 1f; devSlider.maxValue = 5f; devSlider.value = 5f;
        var devNumber = NewText("Number", devSlider.handleRect, "5", 44, OutlineColor);
        devNumber.raycastTarget = false;
        Stretch(devNumber.rectTransform);
        UnityEventTools.AddPersistentListener(devSlider.onValueChanged, mgr.SetDevOpenChapters);   // 뒤에 있는 버튼 색 · 잠금 표시도 바로 바꿔요

        // 겹치는 순서 : 시작 배경 < 챕터 선택 < Frame(시작 화면 · 톱니) < 사진 창 < 소리 설정 창
        topRt.SetAsLastSibling();
        popup.SetAsLastSibling();
        settings.SetAsLastSibling();

        // ── 버튼 연결 ──
        UnityEventTools.AddPersistentListener(startButton.onClick, mgr.StartTap);
        for (int i = 0; i < 5; i++) UnityEventTools.AddIntPersistentListener(chapterButtons[i].onClick, mgr.ChapterTap, i);
        UnityEventTools.AddPersistentListener(popupCardButton.onClick, mgr.PopupPlay);
        UnityEventTools.AddPersistentListener(popupDimButton.onClick, mgr.ClosePopup);
        UnityEventTools.AddPersistentListener(gearButton.onClick, mgr.ToggleSettings);
        UnityEventTools.AddPersistentListener(backButton.onClick, mgr.BackToStart);
        UnityEventTools.AddPersistentListener(closeButton.onClick, mgr.CloseSettings);
        UnityEventTools.AddPersistentListener(settingsDimButton.onClick, mgr.CloseSettings);
        UnityEventTools.AddPersistentListener(bgmSlider.onValueChanged, mgr.SetBgmVolume);
        UnityEventTools.AddPersistentListener(sfxSlider.onValueChanged, mgr.SetSfxVolume);

        // ── LobbyManager 칸 채우기 ──
        var so = new SerializedObject(mgr);
        Set(so, "startPanel", startPanel.gameObject);
        Set(so, "chapterPanel", chapterPanel.gameObject);
        Set(so, "popup", popup.gameObject);
        Set(so, "settingsPanel", settings.gameObject);
        Set(so, "startButton", startImg.rectTransform);
        Set(so, "backButton", backImg.gameObject);
        SetArray(so, "cardAnims", cardAnims);
        SetArray(so, "chapterPhotos", photos);
        SetArray(so, "chapterButtons", buttonImages);
        SetArray(so, "lockBadges", lockBadges);
        Set(so, "grayMaterial", grayMaterial);
        Set(so, "popupPhoto", popupPhoto);
        Set(so, "popupName", popupName);
        Set(so, "bgmSlider", bgmSlider);
        Set(so, "sfxSlider", sfxSlider);
        Set(so, "settingsCard", settingsCard.rectTransform);
        SetArray(so, "devOnlyRows", new Object[] { devLabel.gameObject, devSlider.gameObject });
        Set(so, "devChapterSlider", devSlider);
        Set(so, "devChapterNumber", devNumber);
        var tint = so.FindProperty("chapter5Tint");
        if (tint != null) tint.colorValue = forestMissing ? DarkPhoto : Color.white;
        so.ApplyModifiedPropertiesWithoutUndo();

        popup.gameObject.SetActive(false);
        settings.gameObject.SetActive(false);
        chapterPanel.gameObject.SetActive(false);       // 시작할 때 LobbyManager 가 알맞게 켜요
        startPanel.gameObject.SetActive(true);

        // ── 저장 + Build Settings : Lobby 가 첫 번째, Game 이 두 번째 ──
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        AssetDatabase.SaveAssets();
        Debug.Log("[찾아라도깨비] 로비 씬을 만들었어요: " + ScenePath + (forestMissing ? " (5챕터 그림 Chapter_Forest.png 가 아직 없어 소풍 그림을 어둡게 썼어요)" : ""));
    }

    // ───────────── 그림 설정 ─────────────
    // 게임 씬 조립 때 이미 설정돼 있으면 그대로 두고, 아직 Sprite 가 아닌 것만 맞춰요 (게임 씬과 같은 값)
    static void EnsureSprites()
    {
        string[] files =
        {
            "UI/Common_Card.png", "UI/Common_ButtonCoral.png", "UI/Common_ButtonCream.png", "UI/Common_Circle.png",
            "UI/Chapter_Picnic.png", "UI/Chapter_Lock.png", "UI/HUD_SettingsButton.png", "UI/Mix_CloseIcon.png", "UI/Title_Logo.png",
            "Background/BG_Start.png", "Background/BG_Room.png",
            "Characters/Char_Boy_Normal.png", "Characters/Char_Dokkaebi_Normal.png",
            "Chapter5/Chapter_Forest.png",
            "Chapter2/Chapter_Rain.png", "Chapter3/Chapter_Birthday.png", "Chapter4/Chapter_Snack.png",
        };
        foreach (string f in files)
        {
            string path = SpriteFolder + "/" + f;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single) continue;
            Vector4 border = Vector4.zero;
            if (path.EndsWith("UI/Common_Card.png")) border = new Vector4(80, 80, 80, 80);
            if (path.EndsWith("UI/Common_ButtonCoral.png")) border = new Vector4(182, 0, 182, 0);
            if (path.EndsWith("UI/Common_ButtonCream.png")) border = new Vector4(140, 0, 140, 0);
            bool crisp = path.Contains("/UI/") || path.EndsWith("Background/BG_Start.png");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.textureCompression = crisp ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = path.Contains("Chapter_") ? 1024 : 4096;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }

    // 챕터 선택 그림 (C-70) : 배경은 흐려지지 않게 4096 까지(원본 2248 x 3952 그대로, 다른 배경과 같은 압축).
    //   배경 원본은 대부분 알파 245(살짝 투명)라 뒤의 시작 화면이 비쳐 보여서, 알파를 버리고 불투명으로 가져와요 (투명한 곳은 잘라 낸 왼쪽 검은 줄뿐).
    // 숫자 버튼은 원본 크기 그대로 압축 없이(또렷하게), 잠금 표시 · ← 버튼은 작게 띄우니 256, 시작 버튼 판은 폭 640 으로 띄우니 1024 로 줄여요. 바뀐 것만 다시 가져와요
    static void EnsureLevelSelectSprites()
    {
        string[] files =
        {
            "BG_Level_Select.png", "UI_Lock_Badge.png", "UI_Start_Button.png", "UI_Back_Button.png",
            "Level_Button_1.png", "Level_Button_2.png", "Level_Button_3.png", "Level_Button_4.png", "Level_Button_5.png",
        };
        foreach (string f in files)
        {
            var importer = AssetImporter.GetAtPath(SpriteFolder + "/LevelSelect/" + f) as TextureImporter;
            if (importer == null) continue;
            bool bg = f.StartsWith("BG_");
            int max = bg ? 4096 : f.StartsWith("UI_Lock") || f.StartsWith("UI_Back") ? 256 : f.StartsWith("UI_Start") ? 1024 : 512;
            var compression = bg ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            var alpha = bg ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                && importer.maxTextureSize == max && importer.textureCompression == compression && importer.mipmapEnabled
                && importer.alphaSource == alpha) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = compression;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = max;
            importer.alphaSource = alpha;
            importer.alphaIsTransparency = !bg;
            importer.SaveAndReimport();
        }
    }

    // 아직 못 연 챕터 사진을 흑백으로 그리는 재질 (Assets/Materials/UI_Grayscale.mat). 없으면 만들어요
    static Material GrayMaterial()
    {
        const string path = "Assets/Materials/UI_Grayscale.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("FindDokkaebi/UI Grayscale");
        if (shader == null) return null;
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Sprite Sp(string relative) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/{relative}");
    static Sprite Ui(string name) => Sp("UI/" + name + ".png");

    // ───────────── UI 도우미 (MvpSceneBuilder 에서 필요한 것만 옮겨 왔어요) ─────────────

    static Transform NewEmpty(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        return go.transform;
    }

    // 화면이 더 길어도 1080 x 1899 그림이 가운데에 오게 하는 묶음
    static Transform NewContent(Transform parent)
    {
        var go = new GameObject("Content", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(1080f, FrameHeight);
        return rt;
    }

    // 화면 패널 : 켜질 때 서서히 나타나요
    static Transform NewPanel(string name, Transform parent)
    {
        var panel = NewEmpty(name, parent);
        panel.gameObject.AddComponent<CanvasGroup>();
        Anim(panel.gameObject, SimpleAnim.Kind.FadeIn, 0.35f, 0f, 0f);
        return panel;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        return img;
    }

    static Image NewSprite(string name, Transform parent, Sprite sprite, float x, float y, float w, float h)
    {
        var img = NewImage(name, parent, Color.white);
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        G(img.rectTransform, x, y, w, h);
        return img;
    }

    static TMP_Text NewText(string name, Transform parent, string text, float size, Color color)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    static SimpleAnim Anim(GameObject go, SimpleAnim.Kind kind, float time, float delay, float distance)
    {
        var a = go.AddComponent<SimpleAnim>();
        a.kind = kind;
        a.popTime = time;
        a.delay = delay;
        a.distance = distance;
        return a;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    // 부모(폭 1080)의 왼쪽 위에서 (x, y), 크기 (w, h)
    static void G(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x + w * 0.5f - 540f, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // 부모 안의 왼쪽 위 기준 좌표
    static void PIn(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void Anchor(RectTransform rt, float ax, float ay, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.pivot = new Vector2(ax, ay);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // 동그란 닫기 버튼 : [묶음] 안에 [테두리 동그라미] + [크림 동그라미 + X 그림]
    static Button NewCloseButton(string name, Transform parent, Sprite icon)
    {
        var holder = new GameObject(name, typeof(RectTransform));
        holder.transform.SetParent(parent, false);
        var edge = NewImage("Edge", holder.transform, OutlineColor);
        edge.sprite = circleSprite;
        Stretch(edge.rectTransform);
        edge.raycastTarget = false;
        var img = NewImage("Button", holder.transform, Color.white);
        img.sprite = circleSprite;
        Stretch(img.rectTransform, 5);
        var button = img.gameObject.AddComponent<Button>();
        var iconImg = NewImage("Icon", img.transform, Color.white);
        iconImg.sprite = icon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        Stretch(iconImg.rectTransform, 110 * 0.14f);
        return button;
    }

    // 챕터 선택 그림 묶음 안의 자리 : center 는 그림을 폭 1080 으로 줄였을 때의 가운데, size 도 같은 기준. 그림과 같이 늘고 줄어요
    static void LevelBox(RectTransform rt, Vector2 center, Vector2 size)
    {
        float scale = LevelW / 1080f;                       // 1080 기준 → 원본 픽셀
        float shownW = LevelW - LevelCrop, frameH = LevelH / scale;
        float u = (center.x * scale - LevelCrop) / shownW, v = 1f - center.y / frameH;
        float hw = size.x * scale / shownW * 0.5f, hh = size.y / frameH * 0.5f;
        rt.anchorMin = new Vector2(u - hw, v - hh);
        rt.anchorMax = new Vector2(u + hw, v + hh);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // 설정 창의 켜짐/꺼짐 한 줄 : 이름 글자 + 크림색 알약 버튼 (개발자 모드)
    static Button ToggleRow(string name, string label, Transform parent, float y, out Image back, out TMP_Text state)
    {
        var text = NewText(name + "Label", parent, label, 52, OutlineColor);
        G(text.rectTransform, 90, y + 5, 440, 90);
        back = NewImage(name + "Button", parent, Color.white);
        back.sprite = pillCream; back.type = Image.Type.Sliced; back.pixelsPerUnitMultiplier = pillCream.rect.height / 100f;
        G(back.rectTransform, 560, y, 300, 100);
        var button = back.gameObject.AddComponent<Button>();
        state = NewText("Label", back.transform, "꺼짐", 40, OutlineColor);
        Stretch(state.rectTransform);
        return button;
    }

    // 이름 글자 + 슬라이더 한 줄 (y = 줄 위쪽)
    static Slider VolumeRow(string name, string label, Transform parent, float y)
    {
        var text = NewText(name + "Label", parent, label, 60, OutlineColor);
        G(text.rectTransform, 190, y, 200, 90);
        var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(parent, false);
        G((RectTransform)go.transform, 400, y, 470, 90);
        var track = NewImage("Background", go.transform, Color.white);
        track.sprite = pillCream; track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = 2f / K;
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f); track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 44f);
        var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(go.transform, false);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(-40f, 44f);
        var fill = NewImage("Fill", fillArea, Color.white);
        fill.sprite = pillCoral; fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 2f / K;
        fill.rectTransform.sizeDelta = new Vector2(40f, 0f);
        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(go.transform, false);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(40f, 0f); handleArea.offsetMax = new Vector2(-40f, 0f);
        var handle = NewImage("Handle", handleArea, OutlineColor);
        handle.sprite = circleSprite;
        handle.rectTransform.sizeDelta = new Vector2(84f, 0f);
        var handleFill = NewImage("Fill", handle.transform, CreamColor);
        handleFill.sprite = circleSprite;
        handleFill.raycastTarget = false;
        Stretch(handleFill.rectTransform, 9);
        var slider = go.GetComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = 0f; slider.maxValue = 1f; slider.value = 1f;
        return slider;
    }

    // SerializedObject 칸 채우기. 칸 이름이 틀리면 바로 알려줘요.
    static void Set(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new System.Exception($"{so.targetObject.GetType().Name} 에 '{field}' 칸이 없어요");
        p.objectReferenceValue = value;
    }

    static void SetArray(SerializedObject so, string field, Object[] items)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new System.Exception($"{so.targetObject.GetType().Name} 에 '{field}' 칸이 없어요");
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}

// Temp/mvp_lobby.flag 파일이 생기면 로비 씬을 조립해요 (MvpAutoBuild 와 같은 방식)
[InitializeOnLoad]
static class LobbyAutoBuild
{
    const string Flag = "Temp/mvp_lobby.flag";
    static double nextCheck;
    static bool refreshed;

    static LobbyAutoBuild()
    {
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!File.Exists(Flag)) return;

        // 바뀐 코드를 먼저 읽고, 다음 확인 때 조립해요
        if (!refreshed)
        {
            refreshed = true;
            AssetDatabase.Refresh();
            return;
        }
        refreshed = false;
        File.Delete(Flag);
        LobbySceneBuilder.Build();
    }
}
