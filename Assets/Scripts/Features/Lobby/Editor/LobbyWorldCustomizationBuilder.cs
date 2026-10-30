#if UNITY_EDITOR
using BlockBlast.Features.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby.Editor
{
    /// <summary>
    /// Editor builder that idempotently constructs the World Customization modal overlay
    /// in LobbyScene matching the target visual mockup and responsive safe area constraints.
    /// </summary>
    public static class LobbyWorldCustomizationBuilder
    {
        private const string ScenePath = "Assets/Scenes/LobbyScene.unity";
        private const string CozyUiBase = "Assets/Art/UI/CozyStationeryUI/";
        private const string FontPath = "Assets/Fonts/TrueType (.ttf)/Kaph-Regular SDF.asset";
        private const string PreviewPath = "Assets/Art/UI/WorldCustomization/Previews/default_world_preview.png";

        private sealed class VisualAssets
        {
            public Sprite PanelPauseMain, BannerPauseHeader, BtnPauseClose, PanelPaperMedium;
            public Sprite PreviewWorld, BtnContinueNormal, BtnContinuePressed, BtnContinueDisabled;
            public Sprite PanelDivider, PanelCardSmall, IconCheck, BadgeLock;
            public Sprite DecoLeafSprig, DecoFlower, DecoAccentRays;
            public TMP_FontAsset Font;
        }

        private struct WorldCardVisual
        {
            public string CardName;
            public string Title;
            public bool IsSelected;
            public bool IsLocked;
        }

        [MenuItem("BlockBlast/Build World Customization Overlay")]
        public static void Build()
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                Debug.LogError($"[LobbyWorldCustomizationBuilder] Active scene is '{activeScene.path}', expected '{ScenePath}'. Aborting.");
                return;
            }

            var lobbyRoot = GameObject.Find("LobbyRoot");
            if (lobbyRoot == null)
            {
                Debug.LogError("[LobbyWorldCustomizationBuilder] LobbyRoot not found in scene.");
                return;
            }

            var canvasObj = System.Array.Find(activeScene.GetRootGameObjects(), r => r.name == "Canvas_LobbySettingsCamera");
            if (canvasObj == null)
            {
                Debug.LogError("[LobbyWorldCustomizationBuilder] Canvas_LobbySettingsCamera not found in root objects.");
                return;
            }

            if (!TryLoadDependencies(out var assets))
            {
                Debug.LogError("[LobbyWorldCustomizationBuilder] Missing required asset dependencies. Aborting build.");
                return;
            }

            var stagingObj = BuildStagingOverlay(canvasObj.transform, assets);
            if (!ValidateStaging(stagingObj))
            {
                Debug.LogError("[LobbyWorldCustomizationBuilder] Staging overlay validation failed. Aborting swap.");
                Object.DestroyImmediate(stagingObj);
                return;
            }

            int siblingIndex = 1;
            var existingCustom = canvasObj.transform.Find("WorldCustomizationOverlay");
            if (existingCustom != null)
            {
                siblingIndex = existingCustom.GetSiblingIndex();
                Object.DestroyImmediate(existingCustom.gameObject);
            }

            stagingObj.name = "WorldCustomizationOverlay";
            stagingObj.transform.SetSiblingIndex(siblingIndex);

            var overlayView = stagingObj.GetComponent<LobbyWorldCustomizationOverlayView>();
            var closeBtn = stagingObj.transform.Find("SafeArea_Customization/WorldCustomizationCard/Button_Close")?.GetComponent<Button>();
            var dimmerBtn = stagingObj.transform.Find("Dimmer_FullBleed")?.GetComponent<Button>();
            var viewWorldBtn = stagingObj.transform.Find("SafeArea_Customization/WorldCustomizationCard/Button_ViewWorldInLobby")?.GetComponent<Button>();

            var overlaySo = new SerializedObject(overlayView);
            overlaySo.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            overlaySo.FindProperty("_dimmerButton").objectReferenceValue = dimmerBtn;
            overlaySo.FindProperty("_viewWorldInLobbyButton").objectReferenceValue = viewWorldBtn;
            overlaySo.FindProperty("_targetWorldId").stringValue = "default";
            overlaySo.ApplyModifiedPropertiesWithoutUndo();

            var transitionView = lobbyRoot.GetComponent<LobbyTransitionView>();
            if (transitionView != null)
            {
                var tvSo = new SerializedObject(transitionView);
                var prop = tvSo.FindProperty("_customizationOverlay");
                if (prop != null)
                {
                    prop.objectReferenceValue = overlayView;
                    tvSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var controller = lobbyRoot.GetComponent<LobbyController>();
            if (controller != null)
            {
                var ctrlSo = new SerializedObject(controller);
                var prop = ctrlSo.FindProperty("_worldCustomizationOverlay");
                if (prop != null)
                {
                    prop.objectReferenceValue = overlayView;
                    ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            overlayView.SetImmediate(false);
            EditorSceneManager.MarkSceneDirty(activeScene);
            Debug.Log("[LobbyWorldCustomizationBuilder] World Customization Overlay built successfully and swapped into scene.");
        }

        private static bool TryLoadDependencies(out VisualAssets assets)
        {
            assets = new VisualAssets
            {
                PanelPauseMain = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/panel_pause_main.png"),
                BannerPauseHeader = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/banner_pause_header.png"),
                BtnPauseClose = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/btn_pause_close.png"),
                PanelPaperMedium = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Components/Panels/panel_paper_medium.png"),
                PreviewWorld = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewPath),
                BtnContinueNormal = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/btn_pause_continue_normal.png"),
                BtnContinuePressed = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/btn_pause_continue_pressed.png"),
                BtnContinueDisabled = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/btn_pause_continue_disabled.png"),
                PanelDivider = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Components/Panels/panel_divider.png"),
                PanelCardSmall = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Components/Panels/panel_card_small.png"),
                IconCheck = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Components/Icons/icon_check.png"),
                BadgeLock = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Components/Controls/badge_lock.png"),
                DecoLeafSprig = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/deco_pause_leaf_sprig.png"),
                DecoFlower = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/deco_pause_flower.png"),
                DecoAccentRays = AssetDatabase.LoadAssetAtPath<Sprite>(CozyUiBase + "Pause/Components/deco_pause_accent_rays.png"),
                Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
            };

            return assets.PanelPauseMain != null && assets.BannerPauseHeader != null &&
                   assets.BtnPauseClose != null && assets.PanelPaperMedium != null &&
                   assets.PreviewWorld != null && assets.BtnContinueNormal != null &&
                   assets.BtnContinuePressed != null && assets.BtnContinueDisabled != null &&
                   assets.PanelDivider != null && assets.PanelCardSmall != null &&
                   assets.IconCheck != null && assets.BadgeLock != null &&
                   assets.DecoLeafSprig != null && assets.DecoFlower != null &&
                   assets.DecoAccentRays != null && assets.Font != null;
        }

        private static GameObject BuildStagingOverlay(Transform canvas, VisualAssets assets)
        {
            var overlayObj = CreateStretchUi("WorldCustomizationOverlay__Staging", canvas);
            overlayObj.AddComponent<CanvasGroup>();
            overlayObj.AddComponent<LobbyWorldCustomizationOverlayView>();

            var dimmerObj = CreateStretchUi("Dimmer_FullBleed", overlayObj.transform);
            dimmerObj.transform.SetSiblingIndex(0);
            var dimmerImg = dimmerObj.AddComponent<Image>();
            dimmerImg.color = new Color(0.04f, 0.07f, 0.12f, 0.62f);
            dimmerImg.raycastTarget = true;
            var dimmerBtn = dimmerObj.AddComponent<Button>();
            dimmerBtn.targetGraphic = dimmerImg;
            dimmerBtn.transition = Selectable.Transition.None;
            dimmerBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            var safeAreaObj = CreateStretchUi("SafeArea_Customization", overlayObj.transform);
            safeAreaObj.AddComponent<LobbySafeAreaView>();

            var cardObj = CreateAnchoredUi("WorldCustomizationCard", safeAreaObj.transform, Vector2.zero, new Vector2(760f, 1320f));
            var cardImg = cardObj.AddComponent<Image>();
            cardImg.sprite = assets.PanelPauseMain;
            cardImg.type = Image.Type.Sliced;
            cardImg.raycastTarget = true;

            var decoBackObj = CreateAnchoredUi("Decorations_Back", cardObj.transform, Vector2.zero, Vector2.zero);
            var leafLeft = CreateAnchoredUi("Deco_Leaf_HeaderLeft", decoBackObj.transform, new Vector2(-350f, 590f), new Vector2(132f, 132f));
            AddSimpleImage(leafLeft, assets.DecoLeafSprig, true, false);

            var leafRight = CreateAnchoredUi("Deco_Leaf_HeaderRight", decoBackObj.transform, new Vector2(340f, 610f), new Vector2(112f, 112f));
            leafRight.GetComponent<RectTransform>().localScale = new Vector3(-1f, 1f, 1f);
            AddSimpleImage(leafRight, assets.DecoLeafSprig, true, false);

            var ribbonObj = CreateAnchoredUi("HeaderRibbon", cardObj.transform, new Vector2(0f, 600f), new Vector2(800f, 190f));
            AddSimpleImage(ribbonObj, assets.BannerPauseHeader, true, false);

            var titleObj = CreateStretchUi("Title_World", ribbonObj.transform);
            var titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.offsetMin = new Vector2(100f, 0f);
            titleRt.offsetMax = new Vector2(-100f, 0f);
            AddTextMesh(titleObj, "DEFAULT WORLD", assets.Font, 56f, 36f, 56f, new Color32(0xFF, 0xF2, 0xD1, 0xFF));
            titleObj.AddComponent<CurvedTMPText>();

            var closeBtnObj = new GameObject("Button_Close");
            closeBtnObj.transform.SetParent(cardObj.transform, false);
            var closeBtnRt = closeBtnObj.AddComponent<RectTransform>();
            closeBtnRt.anchorMin = closeBtnRt.anchorMax = closeBtnRt.pivot = new Vector2(1f, 1f);
            closeBtnRt.anchoredPosition = new Vector2(-16f, -16f);
            closeBtnRt.sizeDelta = new Vector2(112f, 112f);
            var closeBtnImg = AddSimpleImage(closeBtnObj, assets.BtnPauseClose, true, true);
            var closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnImg;
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            var previewFrameObj = CreateAnchoredUi("PreviewFrame", cardObj.transform, new Vector2(0f, 275f), new Vector2(680f, 430f));
            var frameImg = previewFrameObj.AddComponent<Image>();
            frameImg.sprite = assets.PanelPaperMedium;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = false;

            var previewVp = CreateStretchUi("PreviewViewport", previewFrameObj.transform);
            var previewVpRt = previewVp.GetComponent<RectTransform>();
            previewVpRt.offsetMin = new Vector2(24f, 24f);
            previewVpRt.offsetMax = new Vector2(-24f, -24f);
            previewVp.AddComponent<RectMask2D>();

            var previewImgObj = CreateStretchUi("Image_WorldPreview", previewVp.transform);
            AddSimpleImage(previewImgObj, assets.PreviewWorld, false, false);
            var arf = previewImgObj.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 1024f / 640f;

            var ctaObj = CreateAnchoredUi("Button_ViewWorldInLobby", cardObj.transform, new Vector2(0f, -25f), new Vector2(600f, 112f));
            var ctaImg = ctaObj.AddComponent<Image>();
            ctaImg.sprite = assets.BtnContinueNormal;
            ctaImg.type = Image.Type.Sliced;
            ctaImg.raycastTarget = true;
            var ctaBtn = ctaObj.AddComponent<Button>();
            ctaBtn.targetGraphic = ctaImg;
            ctaBtn.transition = Selectable.Transition.SpriteSwap;
            ctaBtn.spriteState = new SpriteState
            {
                pressedSprite = assets.BtnContinuePressed,
                highlightedSprite = assets.BtnContinuePressed,
                disabledSprite = assets.BtnContinueDisabled
            };
            ctaBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            var ctaLabel = CreateStretchUi("Label", ctaObj.transform);
            AddTextMesh(ctaLabel, "VIEW WORLD IN LOBBY", assets.Font, 40f, 28f, 40f, new Color32(0x71, 0x0A, 0x2C, 0xFF));

            var otherHeader = CreateAnchoredUi("OtherWorldsHeader", cardObj.transform, new Vector2(0f, -145f), new Vector2(680f, 64f));
            var dividerObj = CreateAnchoredUi("Divider", otherHeader.transform, Vector2.zero, new Vector2(680f, 18f));
            var dividerImg = dividerObj.AddComponent<Image>();
            dividerImg.sprite = assets.PanelDivider;
            dividerImg.type = Image.Type.Sliced;
            dividerImg.raycastTarget = false;

            var otherLabel = CreateAnchoredUi("Label_OTHER_WORLDS", otherHeader.transform, Vector2.zero, new Vector2(320f, 40f));
            AddTextMesh(otherLabel, "OTHER WORLDS", assets.Font, 34f, 24f, 34f, new Color32(0x71, 0x0A, 0x2C, 0xFF));

            var scrollObj = CreateAnchoredUi("WorldListScrollRect", cardObj.transform, new Vector2(0f, -390f), new Vector2(680f, 360f));
            var scrollRect = scrollObj.AddComponent<ScrollRect>();
            scrollRect.horizontal = true;
            scrollRect.vertical = false;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            scrollRect.elasticity = 0.08f;

            var vpObj = CreateStretchUi("WorldListViewport", scrollObj.transform);
            vpObj.AddComponent<RectMask2D>();
            var vpDragImg = vpObj.AddComponent<Image>();
            vpDragImg.color = new Color(0f, 0f, 0f, 0f);
            vpDragImg.raycastTarget = true;
            scrollRect.viewport = vpObj.GetComponent<RectTransform>();

            var contentObj = new GameObject("WorldListContent");
            contentObj.transform.SetParent(vpObj.transform, false);
            var contentRt = contentObj.AddComponent<RectTransform>();
            contentRt.anchorMin = contentRt.anchorMax = contentRt.pivot = new Vector2(0f, 0.5f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 360f);

            var hlg = contentObj.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.padding = new RectOffset(16, 16, 16, 16);
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;

            var csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            scrollRect.content = contentRt;

            CreateWorldCard(contentObj.transform, new WorldCardVisual { CardName = "Card_DefaultWorld_Selected", Title = "DEFAULT WORLD", IsSelected = true, IsLocked = false }, assets);
            CreateWorldCard(contentObj.transform, new WorldCardVisual { CardName = "Card_ComingSoon_01_Disabled", Title = "COMING SOON", IsSelected = false, IsLocked = true }, assets);
            CreateWorldCard(contentObj.transform, new WorldCardVisual { CardName = "Card_ComingSoon_02_Disabled", Title = "COMING SOON", IsSelected = false, IsLocked = true }, assets);

            var decoFrontObj = CreateAnchoredUi("Decorations_Front", cardObj.transform, Vector2.zero, Vector2.zero);
            var flower = CreateAnchoredUi("Deco_Flower_LowerRight", decoFrontObj.transform, new Vector2(330f, -560f), new Vector2(88f, 88f));
            AddSimpleImage(flower, assets.DecoFlower, true, false);

            var ctaAccent = CreateAnchoredUi("Deco_Accent_CTA", decoFrontObj.transform, new Vector2(310f, -25f), new Vector2(72f, 72f));
            AddSimpleImage(ctaAccent, assets.DecoAccentRays, true, false);

            return overlayObj;
        }

        private static void CreateWorldCard(Transform parent, WorldCardVisual visual, VisualAssets assets)
        {
            var cardObj = new GameObject(visual.CardName);
            cardObj.transform.SetParent(parent, false);
            var cardRt = cardObj.AddComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(210f, 300f);

            var le = cardObj.AddComponent<LayoutElement>();
            le.preferredWidth = 210f;
            le.preferredHeight = 300f;

            var frameImg = cardObj.AddComponent<Image>();
            frameImg.sprite = assets.PanelCardSmall;
            frameImg.type = Image.Type.Sliced;
            frameImg.color = visual.IsLocked ? new Color(0.72f, 0.72f, 0.75f, 0.8f) : Color.white;
            frameImg.raycastTarget = false;

            if (visual.IsSelected)
            {
                var thumbVp = CreateAnchoredUi("ThumbnailViewport", cardObj.transform, new Vector2(0f, -14f), new Vector2(182f, 192f));
                var thumbVpRt = thumbVp.GetComponent<RectTransform>();
                thumbVpRt.anchorMin = thumbVpRt.anchorMax = thumbVpRt.pivot = new Vector2(0.5f, 1f);
                thumbVp.AddComponent<RectMask2D>();

                var thumbObj = CreateStretchUi("Thumbnail", thumbVp.transform);
                AddSimpleImage(thumbObj, assets.PreviewWorld, false, false);
                var arf = thumbObj.AddComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 1024f / 640f;

                var badgeObj = new GameObject("Badge_Selected");
                badgeObj.transform.SetParent(cardObj.transform, false);
                var badgeRt = badgeObj.AddComponent<RectTransform>();
                badgeRt.anchorMin = badgeRt.anchorMax = badgeRt.pivot = new Vector2(1f, 1f);
                badgeRt.anchoredPosition = new Vector2(-8f, -8f);
                badgeRt.sizeDelta = new Vector2(56f, 56f);
                AddSimpleImage(badgeObj, assets.IconCheck, true, false);
            }
            else
            {
                var placeHolder = CreateAnchoredUi("ThumbnailPlaceholder", cardObj.transform, new Vector2(0f, -14f), new Vector2(182f, 192f));
                var phRt = placeHolder.GetComponent<RectTransform>();
                phRt.anchorMin = phRt.anchorMax = phRt.pivot = new Vector2(0.5f, 1f);
                var phImg = placeHolder.AddComponent<Image>();
                phImg.color = new Color(0.35f, 0.32f, 0.35f, 0.2f);
                phImg.raycastTarget = false;

                var lockObj = CreateAnchoredUi("Badge_Locked", cardObj.transform, new Vector2(0f, 24f), new Vector2(72f, 72f));
                AddSimpleImage(lockObj, assets.BadgeLock, true, false);
            }

            var nameObj = CreateAnchoredUi("Label_Name", cardObj.transform, new Vector2(0f, 14f), new Vector2(182f, 54f));
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = nameRt.anchorMax = nameRt.pivot = new Vector2(0.5f, 0f);
            var nameColor = visual.IsLocked ? new Color(0.44f, 0.04f, 0.17f, 0.65f) : (Color)new Color32(0x71, 0x0A, 0x2C, 0xFF);
            var nameTmp = AddTextMesh(nameObj, visual.Title, assets.Font, 26f, 18f, 26f, nameColor);
            nameTmp.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static bool ValidateStaging(GameObject stagingRoot)
        {
            if (stagingRoot == null) return false;
            if (stagingRoot.GetComponent<CanvasGroup>() == null) return false;
            if (stagingRoot.GetComponent<LobbyWorldCustomizationOverlayView>() == null) return false;

            var dimmer = stagingRoot.transform.Find("Dimmer_FullBleed");
            if (dimmer == null || dimmer.GetComponent<Button>() == null) return false;

            var safeArea = stagingRoot.transform.Find("SafeArea_Customization");
            if (safeArea == null || safeArea.GetComponent<LobbySafeAreaView>() == null) return false;

            var card = safeArea.Find("WorldCustomizationCard");
            if (card == null || card.GetComponent<Image>() == null) return false;

            var closeBtn = card.Find("Button_Close");
            if (closeBtn == null || closeBtn.GetComponent<Button>() == null) return false;

            var ctaBtn = card.Find("Button_ViewWorldInLobby");
            if (ctaBtn == null || ctaBtn.GetComponent<Button>() == null) return false;

            var scrollRect = card.Find("WorldListScrollRect");
            if (scrollRect == null || scrollRect.GetComponent<ScrollRect>() == null) return false;

            var content = scrollRect.Find("WorldListViewport/WorldListContent");
            if (content == null || content.childCount != 3) return false;

            return true;
        }

        private static GameObject CreateStretchUi(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return go;
        }

        private static GameObject CreateAnchoredUi(string name, Transform parent, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static Image AddSimpleImage(GameObject go, Sprite sprite, bool preserveAspect, bool raycastTarget)
        {
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = raycastTarget;
            return img;
        }

        private static TextMeshProUGUI AddTextMesh(GameObject go, string text, TMP_FontAsset font, float size, float minSize, float maxSize, Color color)
        {
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.font = font;
            tmp.fontSize = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
#endif
