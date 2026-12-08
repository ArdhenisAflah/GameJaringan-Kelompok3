#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using EdenFarm.UI;
using Object = UnityEngine.Object;

namespace EdenFarm.EditorScripts
{
    /// <summary>
    /// Editor Tool untuk membuat Prefab reusable 'Assets/Prefabs/UI/AudioSettingsCanvas.prefab'
    /// dan memasangnya secara permanen ke Hierarchy scene MainMenu, Lobby, dan Gameplay.
    /// </summary>
    public static class AudioSettingsUIHierarchyBuilder
    {
        private const string PrefabFolderPath = "Assets/Prefabs/UI";
        private const string PrefabAssetPath = "Assets/Prefabs/UI/AudioSettingsCanvas.prefab";

        private static readonly Color BackdropColor = new Color(0.04f, 0.05f, 0.08f, 0.72f);
        private static readonly Color CardBgColor = new Color(0.15f, 0.13f, 0.11f, 0.98f);
        private static readonly Color CardBorderColor = new Color(0.76f, 0.62f, 0.36f, 0.95f);
        private static readonly Color HeaderBgColor = new Color(0.21f, 0.17f, 0.13f, 1f);
        private static readonly Color TitleColor = new Color(0.98f, 0.93f, 0.80f, 1f);
        private static readonly Color LabelColor = new Color(0.92f, 0.88f, 0.82f, 1f);
        private static readonly Color ValueColor = new Color(0.96f, 0.82f, 0.48f, 1f);
        private static readonly Color SliderTrackColor = new Color(0.09f, 0.08f, 0.07f, 1f);
        private static readonly Color SliderFillColor = new Color(0.45f, 0.74f, 0.36f, 1f);
        private static readonly Color SliderHandleColor = new Color(0.96f, 0.90f, 0.74f, 1f);
        private static readonly Color PrimaryBtnColor = new Color(0.32f, 0.56f, 0.28f, 1f);
        private static readonly Color MuteOffBtnColor = new Color(0.28f, 0.25f, 0.22f, 1f);
        private static readonly Color ExitBtnColor = new Color(0.64f, 0.23f, 0.20f, 1f);
        private static readonly Color CloseXBtnColor = new Color(0.55f, 0.22f, 0.20f, 1f);
        private static readonly Color HudGearBtnColor = new Color(0.18f, 0.15f, 0.12f, 0.90f);

        [MenuItem("Tools/Eden Farm/Build Audio Settings UI (Current Scene)")]
        [MenuItem("GameObject/Eden Farm/Build Audio Settings UI", false, 11)]
        public static void BuildInCurrentScene()
        {
            Scene activeScene = EditorSceneManager.GetActiveScene();
            BuildIntoScene(activeScene);
        }

        [MenuItem("Tools/Eden Farm/Build Audio Settings UI (All Scenes: MainMenu, Lobby, Gameplay)")]
        public static void BuildInAllScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string originalScenePath = EditorSceneManager.GetActiveScene().path;
            string[] targetScenes =
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Lobby.unity",
                "Assets/Scenes/Gameplay.unity"
            };

            EnsurePrefabAssetExists();

            for (int i = 0; i < targetScenes.Length; i++)
            {
                string path = targetScenes[i];
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[AudioSettingsUIHierarchyBuilder] Scene tidak ditemukan: {path}");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                BuildIntoScene(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[AudioSettingsUIHierarchyBuilder] Selesai memasang AudioSettingsCanvas Prefab ke MainMenu, Lobby, dan Gameplay!");
        }

        private static void BuildIntoScene(Scene scene)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Audio Settings UI Hierarchy");

            // 1. Pastikan EventSystem tersedia
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
            }

            // 2. Pastikan Prefab master ada
            GameObject prefabAsset = EnsurePrefabAssetExists();

            // 3. Hapus instance lama jika ada agar bersih & ter-update dengan Prefab terbaru
            AudioSettingsUI existingUi = Object.FindObjectOfType<AudioSettingsUI>(true);
            if (existingUi != null)
            {
                Undo.DestroyObjectImmediate(existingUi.gameObject);
            }

            // 4. Instantiate Prefab ke scene aktif
            GameObject canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
            Undo.RegisterCreatedObjectUndo(canvasGo, "Instantiate AudioSettingsCanvas Prefab");
            AudioSettingsUI controller = canvasGo.GetComponent<AudioSettingsUI>();

            // 5. Konfigurasi per-scene
            string sceneName = scene.name;
            bool isMainMenu = sceneName.Equals("MainMenu", StringComparison.OrdinalIgnoreCase);
            bool isLobby = sceneName.Equals("Lobby", StringComparison.OrdinalIgnoreCase);
            bool isGameplay = sceneName.Equals("Gameplay", StringComparison.OrdinalIgnoreCase) ||
                              sceneName.Equals("GameplayBackup", StringComparison.OrdinalIgnoreCase);

            // Tombol HUD SettingsTriggerButton hanya ditampilkan di Lobby & Gameplay (MainMenu memakai Setting_Button)
            Transform hudBtnTransform = canvasGo.transform.Find("SettingsTriggerButton");
            Button hudTriggerBtn = hudBtnTransform != null ? hudBtnTransform.GetComponent<Button>() : null;
            if (hudBtnTransform != null)
            {
                hudBtnTransform.gameObject.SetActive(!isMainMenu);
            }

            Button settingBtn = isMainMenu ? FindMainMenuSettingButton() : hudTriggerBtn;
            if (settingBtn != null)
            {
                WireButtonToOpenUI(settingBtn, controller);
            }

            // 6. Set properti kontekstual pada AudioSettingsUI
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("settingButton").objectReferenceValue = settingBtn;
            so.FindProperty("showExitLobbyButton").boolValue = isGameplay;
            so.FindProperty("showExitGameButton").boolValue = isLobby;
            so.FindProperty("enableEscapeToggle").boolValue = isLobby || isGameplay;
            so.FindProperty("lockPlayerMovementWhileOpen").boolValue = isGameplay;
            so.ApplyModifiedProperties();

            // Update visibilitas awal tombol Exit di Editor Hierarchy juga agar langsung terlihat sesuai scene
            Transform exitLobbyTr = FindChildRecursive(canvasGo.transform, "ExitLobbyButton");
            if (exitLobbyTr != null) exitLobbyTr.gameObject.SetActive(isGameplay);

            Transform exitGameTr = FindChildRecursive(canvasGo.transform, "ExitGameButton");
            if (exitGameTr != null) exitGameTr.gameObject.SetActive(isLobby);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = canvasGo;
            Undo.CollapseUndoOperations(undoGroup);

            Debug.Log($"[AudioSettingsUIHierarchyBuilder] AudioSettingsCanvas Prefab terpasang di scene '{sceneName}'.");
        }

        private static GameObject EnsurePrefabAssetExists()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            {
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            }
            if (!AssetDatabase.IsValidFolder(PrefabFolderPath))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
            }

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath);
            if (existingPrefab != null)
            {
                return existingPrefab;
            }

            GameObject tempRoot = BuildTemplateHierarchy();
            try
            {
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, PrefabAssetPath);
                AssetDatabase.SaveAssets();
                return savedPrefab;
            }
            finally
            {
                Object.DestroyImmediate(tempRoot);
            }
        }

        private static GameObject BuildTemplateHierarchy()
        {
            // Root Canvas (Always-Active Controller)
            GameObject canvasGo = new GameObject("AudioSettingsCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            AudioSettingsUI controller = canvasGo.AddComponent<AudioSettingsUI>();

            // HUD Trigger Button (pojok kanan atas untuk Lobby & Gameplay, ikon Gear)
            Button hudSettingsBtn = CreateButton(canvasGo.transform, "SettingsTriggerButton", "Settings", 18, HudGearBtnColor, out TextMeshProUGUI hudBtnTxt, out _);
            if (hudBtnTxt != null) hudBtnTxt.gameObject.SetActive(false);
            RectTransform hudBtnRt = hudSettingsBtn.GetComponent<RectTransform>();
            hudBtnRt.anchorMin = new Vector2(1f, 1f);
            hudBtnRt.anchorMax = new Vector2(1f, 1f);
            hudBtnRt.pivot = new Vector2(1f, 1f);
            hudBtnRt.anchoredPosition = new Vector2(-24f, -24f);
            hudBtnRt.sizeDelta = new Vector2(56f, 56f);
            Outline hudOutline = hudSettingsBtn.gameObject.AddComponent<Outline>();
            hudOutline.effectColor = CardBorderColor;
            hudOutline.effectDistance = new Vector2(2f, -2f);

            GameObject gearIconObj = new GameObject("GearIcon");
            gearIconObj.transform.SetParent(hudSettingsBtn.transform, false);
            RectTransform gearRt = gearIconObj.AddComponent<RectTransform>();
            gearRt.anchorMin = Vector2.zero;
            gearRt.anchorMax = Vector2.one;
            gearRt.offsetMin = new Vector2(9f, 9f);
            gearRt.offsetMax = new Vector2(-9f, -9f);
            Image gearImg = gearIconObj.AddComponent<Image>();
            gearImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset/UI/SettingsGearIcon.png");
            gearImg.preserveAspect = true;
            gearImg.raycastTarget = false;

            // Child Modal Overlay (hanya ini yang di-toggle SetActive)
            GameObject overlayObj = new GameObject("SettingsModalOverlay");
            overlayObj.transform.SetParent(canvasGo.transform, false);
            RectTransform overlayRect = overlayObj.AddComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image overlayImg = overlayObj.AddComponent<Image>();
            overlayImg.color = BackdropColor;

            // Centered Pop-Up Card
            GameObject cardObj = new GameObject("SettingsCard");
            cardObj.transform.SetParent(overlayObj.transform, false);
            RectTransform cardRt = cardObj.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(640f, 520f);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = CardBgColor;
            Outline cardOutline = cardObj.AddComponent<Outline>();
            cardOutline.effectColor = CardBorderColor;
            cardOutline.effectDistance = new Vector2(3f, -3f);

            // Header Bar
            GameObject headerObj = new GameObject("Header");
            headerObj.transform.SetParent(cardObj.transform, false);
            RectTransform headerRt = headerObj.AddComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 72f);

            Image headerImg = headerObj.AddComponent<Image>();
            headerImg.color = HeaderBgColor;

            TextMeshProUGUI titleTmp = CreateText(headerObj.transform, "Title", "AUDIO SETTINGS", 28, FontStyles.Bold, TitleColor, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = titleTmp.rectTransform;
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(28f, 0f);
            titleRt.offsetMax = new Vector2(-76f, 0f);

            Button xBtn = CreateButton(headerObj.transform, "CloseXButton", "X", 22, CloseXBtnColor, out _, out _);
            RectTransform xRt = xBtn.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 0.5f);
            xRt.anchorMax = new Vector2(1f, 0.5f);
            xRt.pivot = new Vector2(1f, 0.5f);
            xRt.anchoredPosition = new Vector2(-16f, 0f);
            xRt.sizeDelta = new Vector2(44f, 44f);

            // Sliders
            float startY = -104f;
            float rowStep = 82f;
            CreateSliderRow(cardObj.transform, "MasterVolumeRow", "Master Volume", startY, out Slider masterSld, out TextMeshProUGUI masterVal);
            CreateSliderRow(cardObj.transform, "BgmVolumeRow", "BGM Volume", startY - rowStep, out Slider bgmSld, out TextMeshProUGUI bgmVal);
            CreateSliderRow(cardObj.transform, "SfxVolumeRow", "SFX Volume", startY - rowStep * 2f, out Slider sfxSld, out TextMeshProUGUI sfxVal);

            // Contextual Exit Buttons Row (di atas row Mute/Close, hanya aktif di Gameplay/Lobby)
            Button exitLobbyBtn = CreateButton(cardObj.transform, "ExitLobbyButton", "Exit to Lobby", 20, ExitBtnColor, out _, out _);
            RectTransform exitLobbyRt = exitLobbyBtn.GetComponent<RectTransform>();
            exitLobbyRt.anchorMin = new Vector2(0.5f, 0f);
            exitLobbyRt.anchorMax = new Vector2(0.5f, 0f);
            exitLobbyRt.pivot = new Vector2(0.5f, 0f);
            exitLobbyRt.anchoredPosition = new Vector2(0f, 94f);
            exitLobbyRt.sizeDelta = new Vector2(448f, 50f);
            exitLobbyBtn.gameObject.SetActive(false);

            Button exitGameBtn = CreateButton(cardObj.transform, "ExitGameButton", "Exit Game", 20, ExitBtnColor, out _, out _);
            RectTransform exitGameRt = exitGameBtn.GetComponent<RectTransform>();
            exitGameRt.anchorMin = new Vector2(0.5f, 0f);
            exitGameRt.anchorMax = new Vector2(0.5f, 0f);
            exitGameRt.pivot = new Vector2(0.5f, 0f);
            exitGameRt.anchoredPosition = new Vector2(0f, 94f);
            exitGameRt.sizeDelta = new Vector2(448f, 50f);
            exitGameBtn.gameObject.SetActive(false);

            // Bottom Action Buttons (Mute All & Close)
            Button muteBtn = CreateButton(cardObj.transform, "MuteButton", "Mute All", 20, MuteOffBtnColor, out TextMeshProUGUI muteTxt, out Image muteImg);
            RectTransform muteRt = muteBtn.GetComponent<RectTransform>();
            muteRt.anchorMin = new Vector2(0.5f, 0f);
            muteRt.anchorMax = new Vector2(0.5f, 0f);
            muteRt.pivot = new Vector2(1f, 0f);
            muteRt.anchoredPosition = new Vector2(-14f, 28f);
            muteRt.sizeDelta = new Vector2(210f, 52f);

            Button doneBtn = CreateButton(cardObj.transform, "CloseButton", "Close", 20, PrimaryBtnColor, out _, out _);
            RectTransform doneRt = doneBtn.GetComponent<RectTransform>();
            doneRt.anchorMin = new Vector2(0.5f, 0f);
            doneRt.anchorMax = new Vector2(0.5f, 0f);
            doneRt.pivot = new Vector2(0f, 0f);
            doneRt.anchoredPosition = new Vector2(14f, 28f);
            doneRt.sizeDelta = new Vector2(210f, 52f);

            // Assign semua SerializeField pada Prefab
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("panelRoot").objectReferenceValue = overlayObj;
            so.FindProperty("cardRect").objectReferenceValue = cardRt;
            so.FindProperty("masterSlider").objectReferenceValue = masterSld;
            so.FindProperty("masterValueText").objectReferenceValue = masterVal;
            so.FindProperty("bgmSlider").objectReferenceValue = bgmSld;
            so.FindProperty("bgmValueText").objectReferenceValue = bgmVal;
            so.FindProperty("sfxSlider").objectReferenceValue = sfxSld;
            so.FindProperty("sfxValueText").objectReferenceValue = sfxVal;
            so.FindProperty("muteButton").objectReferenceValue = muteBtn;
            so.FindProperty("muteButtonText").objectReferenceValue = muteTxt;
            so.FindProperty("muteButtonImage").objectReferenceValue = muteImg;
            so.FindProperty("closeButton").objectReferenceValue = doneBtn;
            so.FindProperty("headerCloseButton").objectReferenceValue = xBtn;
            so.FindProperty("exitLobbyButton").objectReferenceValue = exitLobbyBtn;
            so.FindProperty("exitGameButton").objectReferenceValue = exitGameBtn;
            so.ApplyModifiedProperties();

            overlayObj.SetActive(false);
            return canvasGo;
        }

        private static void WireButtonToOpenUI(Button btn, AudioSettingsUI controller)
        {
            Undo.RecordObject(btn, "Wire Button to AudioSettingsUI");
            for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (btn.onClick.GetPersistentTarget(i) is AudioSettingsUI ||
                    btn.onClick.GetPersistentMethodName(i) == nameof(AudioSettingsUI.OpenUI))
                {
                    UnityEventTools.RemovePersistentListener(btn.onClick, i);
                }
            }
            UnityEventTools.AddPersistentListener(btn.onClick, controller.OpenUI);
            EditorUtility.SetDirty(btn);
        }

        private static Button FindMainMenuSettingButton()
        {
            Button[] allButtons = Object.FindObjectsOfType<Button>(true);
            for (int i = 0; i < allButtons.Length; i++)
            {
                Button b = allButtons[i];
                if (b == null) continue;
                string goName = b.gameObject.name;
                if (goName.Equals("Setting_Button", StringComparison.OrdinalIgnoreCase) ||
                    goName.Equals("Settings_Button", StringComparison.OrdinalIgnoreCase))
                {
                    return b;
                }
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == targetName) return child;
                Transform found = FindChildRecursive(child, targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static void CreateSliderRow(Transform parent, string name, string labelTitle, float yOffset, out Slider slider, out TextMeshProUGUI valueText)
        {
            GameObject rowObj = new GameObject(name);
            rowObj.transform.SetParent(parent, false);
            RectTransform rowRt = rowObj.AddComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, yOffset);
            rowRt.sizeDelta = new Vector2(-56f, 64f);

            TextMeshProUGUI titleTmp = CreateText(rowObj.transform, "Label", labelTitle, 21, FontStyles.Bold, LabelColor, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = titleTmp.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0.5f);
            titleRt.anchorMax = new Vector2(0.75f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;

            valueText = CreateText(rowObj.transform, "Value", "100%", 21, FontStyles.Bold, ValueColor, TextAlignmentOptions.MidlineRight);
            RectTransform valRt = valueText.rectTransform;
            valRt.anchorMin = new Vector2(0.75f, 0.5f);
            valRt.anchorMax = new Vector2(1f, 1f);
            valRt.offsetMin = Vector2.zero;
            valRt.offsetMax = Vector2.zero;

            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(rowObj.transform, false);
            RectTransform sliderRt = sliderObj.AddComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 0f);
            sliderRt.anchorMax = new Vector2(1f, 0.48f);
            sliderRt.offsetMin = new Vector2(0f, 2f);
            sliderRt.offsetMax = new Vector2(0f, -2f);

            slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.wholeNumbers = false;

            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = SliderTrackColor;

            GameObject fillAreaObj = new GameObject("Fill Area");
            fillAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRt = fillAreaObj.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(4f, 0f);
            fillAreaRt.offsetMax = new Vector2(-4f, 0f);

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillAreaObj.transform, false);
            RectTransform fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = SliderFillColor;

            GameObject handleAreaObj = new GameObject("Handle Slide Area");
            handleAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRt = handleAreaObj.AddComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleAreaObj.transform, false);
            RectTransform handleRt = handleObj.AddComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(22f, 28f);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.color = SliderHandleColor;

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, string label, float fontSize, Color bgColor, out TextMeshProUGUI labelTmp, out Image bgImage)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            btnObj.AddComponent<RectTransform>();

            bgImage = btnObj.AddComponent<Image>();
            bgImage.color = bgColor;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bgImage;

            labelTmp = CreateText(btnObj.transform, "Text", label, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform txtRt = labelTmp.rectTransform;
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            return btn;
        }
    }
}
#endif
