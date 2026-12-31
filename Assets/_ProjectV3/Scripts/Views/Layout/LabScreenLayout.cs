// ChemLabSim v3 — LabV3 screen layout (phone, tablet, desktop)
// The 3D bench fills the whole screen; the controls lie over it:
//   • left   : Lab Controls, a scrolling drawer with Mix and the speed bar under it
//   • centre : free for the beaker; the material picker's category bar at the bottom
//   • right  : one column of tabs, each a vertical scroll list — "Learn" (guided
//              experiments), "Result" (result, identity, details, explanation, safety,
//              quiz), "Progress" (objective, challenge, progress, notebook), "Assistant"
//              and "Tests"
// Each column opens and closes with the button at its edge. On phones and most tablets
// (LabScreenMetrics.Compact) only one is open at a time and Mix closes the controls, so the
// reaction is seen; "Full view" clears everything off the bench on any screen. A closed column is
// moved off the screen, not switched off, so its views keep following the experiment.
// Everything sits inside a SafeArea rect (notches, rounded corners, nav bars).
// It only re-parents the existing panels at runtime; views and controllers keep
// their references, so no scene or controller changes are needed.

using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    [RequireComponent(typeof(Canvas))]
    public class LabScreenLayout : MonoBehaviour
    {
        private const string TargetScene = "LabV3";
        private const string CanvasName  = "V3Canvas";

        private static readonly string[] ResultPanels =
        {
            "ReactionResultPanel", "ReactionIdentityPanel", "ReactionDetailsPanel",
            "ScientificExplanationPanel", "SafetyNotePanel", "QuizHintPanel", "QuizPanel"
        };

        private static readonly string[] ProgressPanels =
        {
            "ObjectivePanel", "ChallengePanel", "ProgressPanel", "NotebookPanel"
        };

        // ── Sizes (canvas units, see LabScreenMetrics) ──────────────────
        private const float TabHeight = 44f;
        private const float Gap       = 8f;
        private const float BarRow    = 44f;    // speed bar
        private const float MixHeight = 52f;
        private const float HandleWidth = 96f, HandleHeight = 44f, HomeWidth = 48f, MoreHeight = 16f;
        private const float SlideSeconds = 0.18f;
        private const float OverlayMinHeight = 560f;   // the full-screen panels are designed for at least this

        /// <summary>Sizes of the current screen (the bench cards use the same scale).</summary>
        public static LabScreenMetrics Metrics { get; private set; } = LabScreenMetrics.For(1920f, 1080f, 0f, false);
        /// <summary>The part of the screen the bench is seen in, between the open columns (0…1 of the width).</summary>
        public static float FreeLeft { get; private set; }
        public static float FreeRight { get; private set; } = 1f;
        /// <summary>The height between the materials or the hint and the headline (0…1 of the screen): the bench cards stay in it.</summary>
        public static float FreeBottom { get; private set; }
        public static float FreeTop { get; private set; } = 1f;
        /// <summary>Lower edge of the headline (0…1 of the screen); the beaker stays below it.</summary>
        public static float HeadlineEdge { get; private set; } = 1f;
        /// <summary>The hint speaks of the beaker; another bench that needs its place turns it off.</summary>
        public static bool HintOff { get; set; }

        private static readonly Color TabOn  = new Color(0.16f, 0.45f, 0.85f, 1f);
        private static readonly Color TabOff = new Color(0.12f, 0.14f, 0.20f, 0.92f);

        private RectTransform safeArea;
        private RectTransform controlsPanel, controlsDrawer, column, mixRow, overlayHost;
        private RectTransform controlsHandle, resultsHandle, fullHandle, homeHandle;
        private CanvasGroup controlsGroup, columnGroup, mixGroup, speedGroup, pickerGroup, hintGroup, controlsHandleGroup, resultsHandleGroup, fullHandleGroup, homeHandleGroup;
        private bool leftOpen, rightOpen, fullView;
        private float leftSlide, rightSlide;     // 0 = off the screen, 1 = open
        private const int LearnTab = 0, ResultTab = 1, ProgressTab = 2, ResearchTab = 3, TestsTab = 4;
        private ScrollRect[] scrolls;
        private Image[] tabImages;
        private int activeTab;
        private LabAssistantView assistantView;
        private LabTestsView tests;
        private HomeView home;
        private GameObject moreBelow;
        private FirstRunGuide guide;
        private SimulationSpeedBar speedBar;
        private MaterialPickerView materialPicker;
        private ReactionHeadline headline;
        private GameObject quizPanel, quizHintPanel;
        private Rect lastSafeArea;
        private Vector2 lastScreen;
        private int placeFrames;   // re-place the panels for a few frames after the scaler changes

        public bool ControlsOpen => leftOpen && !fullView;
        public bool ResultsOpen => rightOpen && !fullView;
        public bool FullView => fullView;

        // ── Bootstrap ───────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate(scene);

        private static void TryCreate(Scene scene)
        {
            if (scene.name != TargetScene || FindObjectOfType<LabScreenLayout>() != null) return;
            var canvasGo = GameObject.Find(CanvasName);
            if (canvasGo == null || canvasGo.GetComponent<Canvas>() == null)
            {
                Debug.LogWarning($"[LabScreenLayout] '{CanvasName}' not found; keeping the scene layout.");
                return;
            }
            canvasGo.AddComponent<LabScreenLayout>();
        }

        // ── Lifecycle ───────────────────────────────────────────────────

        private void Start()
        {
            ApplyScaler();
            safeArea = CreateSafeArea();
            controlsPanel = FindPanel("LabInputPanel");
            materialPicker = MaterialPickerView.Create(safeArea);   // first, so the columns cover it
            materialPicker.Opening += () => { if (Metrics.Phone) SetOpen(false, false); };   // the cards need the width
            pickerGroup = materialPicker.gameObject.AddComponent<CanvasGroup>();

            column = NewRect("InfoColumn", safeArea);
            column.anchorMin = new Vector2(1f, 0f);
            column.anchorMax = new Vector2(1f, 1f);
            column.pivot = new Vector2(1f, 0.5f);
            columnGroup = column.gameObject.AddComponent<CanvasGroup>();

            var tabs = NewRect("Tabs", column);
            tabs.anchorMin = new Vector2(0f, 1f);
            tabs.anchorMax = new Vector2(1f, 1f);
            tabs.pivot = new Vector2(0.5f, 1f);
            tabs.sizeDelta = new Vector2(0f, TabHeight);
            var tabRow = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabRow.spacing = Gap;
            tabRow.childControlWidth = tabRow.childControlHeight = true;
            tabRow.childForceExpandWidth = tabRow.childForceExpandHeight = true;

            tabImages = new[]
            {
                CreateTab(tabs, "Learn",     () => OpenTab(LearnTab)),
                CreateTab(tabs, "Result",    () => OpenTab(ResultTab)),
                CreateTab(tabs, "Progress",  () => OpenTab(ProgressTab)),
                CreateTab(tabs, "Research",  () => OpenTab(ResearchTab)),
                CreateTab(tabs, "Tests",     () => { tests.ShowOnly(null); OpenTab(TestsTab); }),
            };
            scrolls = new[]
            {
                CreateScrollList("LearnScroll", column),
                CreateScrollList("ResultsScroll", column),
                CreateScrollList("ProgressScroll", column),
                CreateScrollList("ResearchScroll", column),
                CreateScrollList("TestsScroll", column),
            };

            foreach (var name in ResultPanels)   Adopt(name, scrolls[ResultTab].content);
            foreach (var name in ProgressPanels) Adopt(name, scrolls[ProgressTab].content);
            var amounts = StoichiometryPanelView.Create(scrolls[ResultTab].content);
            amounts.transform.SetSiblingIndex(1);   // right below the reaction result
            // Molecules: a row in the Result tab (only for reactions with a molecular view) that opens
            // a full-screen panel, like the periodic table.
            overlayHost = NewRect("Overlays", safeArea);
            overlayHost.anchorMin = overlayHost.anchorMax = overlayHost.pivot = new Vector2(0.5f, 0.5f);
            var molecules = MoleculeLauncher.Create(scrolls[ResultTab].content, MoleculeView.Create(overlayHost));
            molecules.transform.SetSiblingIndex(2);
            ContentsPanelView.Create(scrolls[ResultTab].content).transform.SetSiblingIndex(0);   // the beaker, live
            assistantView = LabAssistantView.Create(scrolls[ResearchTab].content);
            ResearchStudioView.Create(scrolls[ResearchTab].content);
            tests = LabTestsView.Create(scrolls[TestsTab].content);
            LearnView.Create(scrolls[LearnTab].content);
            BuildControlsDrawer();
            CreateMenuRow();
            speedBar = SimulationSpeedBar.Create(safeArea);
            speedGroup = speedBar.gameObject.AddComponent<CanvasGroup>();

            quizPanel = FindPanel("QuizPanel")?.gameObject;
            quizHintPanel = FindPanel("QuizHintPanel")?.gameObject;
            headline = ReactionHeadline.Create(safeArea);
            controlsHandle = CreateHandle("ControlsHandle", "Controls", ToggleControls, out controlsHandleGroup);
            resultsHandle = CreateHandle("ResultsHandle", "Results", ToggleResults, out resultsHandleGroup);
            fullHandle = CreateHandle("FullViewHandle", "Full view", ToggleFullView, out fullHandleGroup);
            moreBelow = CreateMoreBelow(column);
            homeHandle = CreateHandle("HomeButton", string.Empty, OpenHome, out homeHandleGroup);
            homeHandle.sizeDelta = new Vector2(HomeWidth, HandleHeight);
            AddPicture(homeHandle, "Modes/home", 9f);
            overlayHost.SetAsLastSibling();
            LabTheme.Apply(transform);
            UpdateNotice.Create(safeArea);

            // After Apply, which would paint the light home screen in the colours of the lab.
            home = HomeView.Create(safeArea, this);
            guide = FirstRunGuide.Create(safeArea, this);
            if (IsTour) home.Close();   // the screenshot tour starts at the bench
            else if (!FirstRunGuide.Done) guide.Begin();

            // Start with the controls in view; a wide screen has room for the results as well.
            leftOpen = true;
            rightOpen = !Metrics.Compact;
            leftSlide = leftOpen ? 1f : 0f;
            rightSlide = rightOpen ? 1f : 0f;
            ShowTab(ResultTab);
            ApplySafeArea();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnReactionEvaluated);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnReactionNotFound);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnReactionEvaluated);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnReactionNotFound);
        }

        private void LateUpdate()
        {
            if (safeArea == null) return;
            if (Screen.safeArea != lastSafeArea || new Vector2(Screen.width, Screen.height) != lastScreen)
                ApplySafeArea();

            float step = Time.unscaledDeltaTime / SlideSeconds;   // also while the lab is paused
            float left = Mathf.MoveTowards(leftSlide, ControlsOpen ? 1f : 0f, step);
            float right = Mathf.MoveTowards(rightSlide, ResultsOpen ? 1f : 0f, step);
            bool sliding = left != leftSlide || right != rightSlide;
            leftSlide = left;
            rightSlide = right;
            // The canvas takes the new scale on its next update, so the sizes that depend on it are
            // set again once it has settled.
            if (sliding || placeFrames > 0)
            {
                placeFrames = Mathf.Max(0, placeFrames - 1);
                PlacePanels();
            }
            WatchHint();
            var list = scrolls[activeTab];
            bool more = ResultsOpen && list.content.rect.height > list.viewport.rect.height + 8f && list.verticalNormalizedPosition > 0.02f;
            if (moreBelow.activeSelf != more) moreBelow.SetActive(more);
            // The back key of a phone leads home, from anywhere but the panels that have their own way back.
            if (Input.GetKeyDown(KeyCode.Escape) && !guide.Running && !home.IsOpen && !periodicTable.IsOpen) OpenHome();
            HeadlineEdge = headline != null && headline.Visible ? BelowTop(Metrics.Margin + headline.Height * HeadlineSize) : 1f;
            // Below the edge buttons: one row, or two where "Full view" stands under "Controls".
            float buttons = Metrics.Phone || fullView ? HandleHeight : 2f * HandleHeight + Gap;
            FreeTop = Mathf.Min(BelowTop(Metrics.Margin + buttons), HeadlineEdge);
            if (hintGroup != null) hintGroup.alpha = HintVisible ? 1f : 0f;

            // "Think about it" repeats the quiz question; show it only when there is no quiz.
            if (quizHintPanel != null && quizPanel != null && quizPanel.activeSelf && quizHintPanel.activeSelf)
                quizHintPanel.SetActive(false);
        }

        // A new result should be visible right away, from the top (the assistant and learn
        // tabs answer the new experiment by themselves, so they stay open).
        private void OnReactionEvaluated(ReactionEvaluatedEvent e) => OnNewExperiment();
        private void OnReactionNotFound(ReactionNotFoundEvent e) => OnNewExperiment();
        private void OnNewExperiment()
        {
            ShowTab(activeTab == ResearchTab || activeTab == LearnTab ? activeTab : ResultTab);
            if (!Metrics.Compact) return;
            // Show the reaction, unless the answer to a prediction is being read …
            if (predictCard == null || !predictCard.gameObject.activeSelf) leftOpen = false;
            placeFrames = 2;
            UpdateHandles();
            if (!rightOpen) SetHandle(resultsHandle, "Results", LabTheme.Accent);   // … and that there is a result to read
        }

        // ── Opening and closing ─────────────────────────────────────────

        /// <summary>The material picker (the guide watches what is chosen).</summary>
        public MaterialPickerView Picker => materialPicker;
        public bool HomeOpen => home != null && home.IsOpen;
        public bool GuideRunning => guide != null && guide.Running;

        private static bool IsTour => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-chemlab-tour") >= 0;

        public void OpenHome()
        {
            materialPicker.Close();
            home.Open();
        }

        public void CloseHome() => home.Close();
        public void StartGuide() => guide.Begin();
        public void OpenPeriodicTable() => periodicTable.Open();

        public void OpenLearn()
        {
            tests.CloseBenches();
            OpenTab(LearnTab);
        }

        /// <summary>The beaker, with as little over it as the screen allows.</summary>
        public void OpenBench()
        {
            tests.CloseBenches();
            materialPicker.Close();
            SetOpen(!Metrics.Compact, false);
        }

        /// <summary>One test on its own in the Tests tab, set up and ready to use.</summary>
        public void OpenTest(LabTest test)
        {
            materialPicker.Close();
            tests.ShowOnly(test);
            ShowTab(TestsTab);
            SetOpen(false, true);
            tests.Prepare(test);
        }

        public void ToggleControls() => SetOpen(!leftOpen, rightOpen && !(Metrics.Compact && !leftOpen));
        public void ToggleResults() => SetOpen(leftOpen && !(Metrics.Compact && !rightOpen), !rightOpen);

        public void SetOpen(bool controls, bool results)
        {
            fullView = false;
            leftOpen = controls;
            rightOpen = results;
            placeFrames = 2;
            UpdateHandles();
        }

        /// <summary>Clears the panels off the bench, or puts them back as they were.</summary>
        public void ToggleFullView()
        {
            fullView = !fullView;
            if (materialPicker != null) materialPicker.Close();
            placeFrames = 2;
            UpdateHandles();
        }

        private void OpenTab(int tab)
        {
            ShowTab(tab);
            if (!ResultsOpen) SetOpen(leftOpen && !Metrics.Compact, true);
        }

        private void UpdateHandles()
        {
            SetHandle(controlsHandle, leftOpen ? "Hide" : "Controls", LabTheme.ControlColor);
            SetHandle(resultsHandle, rightOpen ? "Hide" : "Results", LabTheme.ControlColor);
            SetHandle(fullHandle, fullView ? "Show panels" : "Full view", LabTheme.ControlColor);
        }

        private static void SetHandle(RectTransform handle, string label, Color colour)
        {
            if (handle == null) return;
            handle.GetComponent<Image>().color = colour;
            var text = handle.GetComponentInChildren<TextMeshProUGUI>(true);
            if (handleLabels.TryGetValue(handle, out string shown) && shown == label) return;
            handleLabels[handle] = label;
            text.text = label;
        }

        private static readonly System.Collections.Generic.Dictionary<RectTransform, string> handleLabels =
            new System.Collections.Generic.Dictionary<RectTransform, string>();

        private RectTransform CreateHandle(string name, string label, UnityEngine.Events.UnityAction onClick, out CanvasGroup group)
        {
            var button = UiKit.AddButton(safeArea, name, label, LabTheme.ControlColor, onClick);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(HandleWidth, HandleHeight);
            handleLabels[rect] = label;
            group = rect.gameObject.AddComponent<CanvasGroup>();
            return rect;
        }

        // ── Layout pieces ───────────────────────────────────────────────

        /// <summary>Sizes for the current window. "-chemlab-phone" and "-chemlab-tablet" preview those layouts on a desktop build.</summary>
        private static LabScreenMetrics Measure()
        {
            var args = System.Environment.GetCommandLineArgs();
            float shortSide = Mathf.Min(Screen.width, Screen.height);
            if (System.Array.IndexOf(args, "-chemlab-phone") >= 0) return LabScreenMetrics.For(Screen.width, Screen.height, shortSide / 2.6f, true);
            if (System.Array.IndexOf(args, "-chemlab-tablet") >= 0) return LabScreenMetrics.For(Screen.width, Screen.height, shortSide / 6.2f, true);
            return LabScreenMetrics.For(Screen.width, Screen.height, Screen.dpi, UnityEngine.Application.isMobilePlatform);
        }

        private void ApplyScaler()
        {
            Metrics = Measure();
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = Metrics.ScaleFactor;
        }

        private RectTransform CreateSafeArea()
        {
            var rect = NewRect("SafeArea", transform);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            // Move every existing UI child into the safe area (keeps their own anchors).
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == rect) continue;
                child.SetParent(rect, false);
                child.SetSiblingIndex(0);
            }
            return rect;
        }

        private void ApplySafeArea()
        {
            lastSafeArea = Screen.safeArea;
            lastScreen = new Vector2(Screen.width, Screen.height);
            placeFrames = 3;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            bool wasCompact = Metrics.Compact;
            ApplyScaler();
            if (Metrics.Compact && !wasCompact && leftOpen && rightOpen) rightOpen = false;
            assistantView.SetWidth(Metrics.ColumnWidth);
            UpdateHandles();

            Rect area = Screen.safeArea;
            safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        // ── Left drawer ────────────────────────────────────────────────

        /// <summary>Puts Lab Controls in a scroll list; Mix and Predict stay in reach under it.</summary>
        private void BuildControlsDrawer()
        {
            controlsDrawer = NewRect("ControlsDrawer", safeArea);
            controlsDrawer.anchorMin = new Vector2(0f, 0f);
            controlsDrawer.anchorMax = new Vector2(0f, 1f);
            controlsDrawer.pivot = new Vector2(0f, 1f);
            controlsGroup = controlsDrawer.gameObject.AddComponent<CanvasGroup>();
            if (controlsPanel == null) return;

            var hit = controlsDrawer.gameObject.AddComponent<Image>();
            LabTheme.Round(hit, LabTheme.PanelColor);
            controlsDrawer.gameObject.AddComponent<RectMask2D>();
            controlsPanel.SetParent(controlsDrawer, false);
            controlsPanel.anchorMin = new Vector2(0f, 1f);
            controlsPanel.anchorMax = new Vector2(1f, 1f);
            controlsPanel.pivot = new Vector2(0.5f, 1f);
            controlsPanel.sizeDelta = new Vector2(0f, controlsPanel.sizeDelta.y);
            controlsPanel.anchoredPosition = Vector2.zero;
            var scroll = controlsDrawer.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = controlsDrawer;
            scroll.content = controlsPanel;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var mix = FindObjectOfType<MixButtonView>(true);
            if (mix != null)
            {
                mixRow = (RectTransform)mix.transform;
                mixRow.SetParent(safeArea, false);
                mixRow.anchorMin = mixRow.anchorMax = mixRow.pivot = Vector2.zero;
                mixGroup = mixRow.gameObject.AddComponent<CanvasGroup>();
            }
            // The questions cover the whole column, so they can be read without scrolling.
            var predict = PredictView.Create(controlsPanel, safeArea);
            if (predict != null) predict.Opening += () => { if (!ControlsOpen) SetOpen(true, rightOpen && !Metrics.Compact); };
            predictCard = predict != null ? predict.Card : null;
            EnlargeControls();
        }

        private RectTransform predictCard;

        /// <summary>The scene's rows were drawn for a mouse; make them tall enough for a finger.</summary>
        private void EnlargeControls()
        {
            foreach (var text in controlsPanel.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.fontSize = Mathf.Round(text.fontSize * 1.15f);
                if (text.verticalAlignment == VerticalAlignmentOptions.Top) text.verticalAlignment = VerticalAlignmentOptions.Middle;
            }
            foreach (Transform row in controlsPanel)
            {
                var element = row.GetComponent<LayoutElement>();
                if (element == null || element.ignoreLayout) continue;
                var dropdown = row.GetComponentInChildren<TMP_Dropdown>(true);
                if (dropdown != null)
                {
                    element.preferredHeight = 72f;
                    SetHeight(row.Find("Label"), 28f);
                    SetHeight(dropdown.transform, 42f);
                    if (dropdown.captionText != null)   // a long name stays on its line
                    {
                        dropdown.captionText.enableWordWrapping = false;
                        dropdown.captionText.overflowMode = TextOverflowModes.Ellipsis;
                        dropdown.captionText.fontSizeMax = dropdown.captionText.fontSize;
                        dropdown.captionText.fontSizeMin = 10f;
                        dropdown.captionText.enableAutoSizing = true;
                    }
                    var item = dropdown.template != null ? dropdown.template.GetComponentInChildren<Toggle>(true) : null;
                    if (item != null)   // the rows of the open list
                    {
                        var itemRect = (RectTransform)item.transform;
                        itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, 40f);
                        var content = (RectTransform)itemRect.parent;
                        content.sizeDelta = new Vector2(content.sizeDelta.x, 40f);
                    }
                }
                else if (element.preferredHeight >= 24f)
                {
                    element.preferredHeight = Mathf.Max(40f, element.preferredHeight * 1.25f);
                    var toggle = row.GetComponentInChildren<Toggle>(true);
                    var box = toggle != null ? toggle.GetComponent<LayoutElement>() : null;
                    if (box != null) box.preferredWidth = box.minWidth = 40f;
                }
            }
        }

        private static void SetHeight(Transform t, float height)
        {
            var element = t != null ? t.GetComponent<LayoutElement>() : null;
            if (element != null) element.preferredHeight = height;
        }

        // ── Placing everything ─────────────────────────────────────────

        // The hint speaks of mixing, so it leaves while a test or a guided experiment is open. On a phone
        // it would cover the foot of the beaker; there the guide explains how the lab is used.
        private bool HintVisible => !fullView && !HintOff && !(materialPicker != null && materialPicker.IsOpen)
                                    && !Metrics.Phone && !(rightOpen && (activeTab == TestsTab || activeTab == LearnTab));
        private bool hintShown, pickerShown, otherBench;
        // On a phone the open cards need the height up to the top edge; they have their own close button.
        private bool PickerCoversTop => Metrics.Phone && !fullView && materialPicker != null && materialPicker.IsOpen;

        private void WatchHint()
        {
            if (HintVisible == hintShown && PickerCoversTop == pickerShown && HintOff == otherBench) return;
            otherBench = HintOff;
            hintShown = HintVisible;
            pickerShown = PickerCoversTop;
            headline.Covered = pickerShown;
            placeFrames = Mathf.Max(placeFrames, 1);
        }

        private void PlacePanels()
        {
            float margin = Metrics.Margin, width = safeArea.rect.width, height = safeArea.rect.height;
            const float left = LabScreenMetrics.ControlsWidth;
            float right = Metrics.ColumnWidth;
            float l = Mathf.SmoothStep(0f, 1f, leftSlide), r = Mathf.SmoothStep(0f, 1f, rightSlide);

            // Columns. A closed one is out of the safe area by more than any notch.
            bool speedUnderControls = leftOpen && !Metrics.Phone;
            float leftX = Mathf.Lerp(-left - 200f, margin, l);
            float mixY = margin + (speedUnderControls ? BarRow + Gap : 0f);
            controlsDrawer.anchoredPosition = new Vector2(leftX, -margin);
            controlsDrawer.sizeDelta = new Vector2(left, -(margin + mixY + MixHeight + Gap));
            controlsGroup.blocksRaycasts = leftSlide > 0.5f;
            if (predictCard != null)
            {
                predictCard.anchoredPosition = new Vector2(leftX, 0f);
                predictCard.sizeDelta = new Vector2(left, -2f * margin);
            }
            column.anchoredPosition = new Vector2(Mathf.Lerp(right + 200f, -margin, r), 0f);
            column.sizeDelta = new Vector2(right, -2f * margin);
            columnGroup.blocksRaycasts = rightSlide > 0.5f;

            // Free space between them.
            float freeLeft = Mathf.Lerp(margin, left + margin + Gap, l);
            float freeRight = width - Mathf.Lerp(margin, right + margin + Gap, r);
            float scale = Metrics.ScaleFactor, offset = Screen.safeArea.xMin;
            FreeLeft = Mathf.Lerp(0f, (offset + freeLeft * scale) / Screen.width, l);
            FreeRight = Mathf.Lerp(1f, (offset + freeRight * scale) / Screen.width, r);

            // Edge buttons.
            controlsHandle.anchoredPosition = new Vector2(freeLeft, -margin);
            homeHandle.anchoredPosition = new Vector2(freeLeft + (fullView ? 0f : HandleWidth + Gap), -margin);
            Show(homeHandleGroup, !fullView && !PickerCoversTop);
            // Under the first button; on a phone the pH card is there, so beside the right one.
            bool besideResults = Metrics.Phone && !fullView;
            fullHandle.anchoredPosition = besideResults
                ? new Vector2(freeRight - 2f * HandleWidth - Gap, -margin)
                : new Vector2(freeLeft, -margin - (fullView ? 0f : HandleHeight + Gap));
            Show(fullHandleGroup, !Metrics.Phone || !(ControlsOpen || ResultsOpen || PickerCoversTop));   // no room beside an open panel
            resultsHandle.anchoredPosition = new Vector2(freeRight - HandleWidth, -margin);
            Show(controlsHandleGroup, !fullView && !PickerCoversTop);
            Show(resultsHandleGroup, !fullView && !PickerCoversTop);

            // Bottom row: speed · materials · Mix. With the controls open, speed and Mix belong to that column.
            float rowLeft = freeLeft, rowRight = freeRight;
            var speed = (RectTransform)speedBar.transform;
            float speedWidth = Metrics.Phone ? 220f : 260f, mixWidth = Metrics.Phone ? 180f : 260f;
            bool showSpeed = !fullView && !(Metrics.Phone && (leftOpen || rightOpen));
            Show(speedGroup, showSpeed);
            speed.anchoredPosition = new Vector2(leftOpen ? leftX : freeLeft, margin);
            speed.sizeDelta = new Vector2(leftOpen ? left : speedWidth, BarRow);
            Show(mixGroup, !fullView && !HintOff);   // reagents and Mix belong to the beaker
            if (mixRow != null)
            {
                mixRow.anchoredPosition = leftOpen ? new Vector2(leftX, mixY) : new Vector2(freeRight - mixWidth, margin);
                mixRow.sizeDelta = new Vector2(leftOpen ? left : mixWidth, MixHeight);
            }
            if (!leftOpen)
            {
                if (showSpeed || fullView) rowLeft += speedWidth + Gap;
                rowRight -= mixWidth + Gap;
            }

            float barWidth = Mathf.Max(160f, rowRight - rowLeft);
            float bottom = margin;
            if (barWidth < 260f && !Metrics.Phone)   // no room between them: one row up
            {
                rowLeft = freeLeft;
                rowRight = freeRight;
                barWidth = Mathf.Max(200f, rowRight - rowLeft);
                bottom += MixHeight + Gap;
            }
            float barCentre = (rowLeft + rowRight) * 0.5f - width * 0.5f;
            Show(pickerGroup, !fullView && !HintOff);
            if (materialPicker != null) materialPicker.Place(barCentre, bottom, barWidth, height,
                (freeLeft + freeRight) * 0.5f - width * 0.5f, freeRight - freeLeft);

            // Hint above the materials.
            float free = freeRight - freeLeft, centre = (freeLeft + freeRight) * 0.5f - width * 0.5f;
            float above = bottom + Mathf.Max(MaterialPickerView.BarHeight, leftOpen ? 0f : MixHeight) + Gap;
            var hint = FindPanel("GuidancePanel");
            float hintHeight = 0f;
            if (hint != null)
            {
                if (hintGroup == null)
                {
                    hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
                    hintGroup.blocksRaycasts = false;
                    hint.sizeDelta += new Vector2(0f, 10f);   // the second line touched the edge
                }
                hintHeight = hint.sizeDelta.y;
                hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(0.5f, 0f);
                hint.anchoredPosition = new Vector2(centre, above);
                hint.sizeDelta = new Vector2(Mathf.Clamp(free, 200f, 720f), hintHeight);
            }

            float top = above + (HintVisible ? hintHeight + Gap : 0f);
            FreeBottom = fullView ? 0f : (Screen.safeArea.yMin + top * scale) / Screen.height;

            // Headline between the edge buttons, smaller on a phone; the toast below the middle.
            if (headline != null)
            {
                var rect = (RectTransform)headline.transform;
                float size = HeadlineSize;
                float headLeft = freeLeft + HandleWidth + HomeWidth + 2f * Gap;
                float headRight = freeRight - (HandleWidth + Gap) * (besideResults && !ControlsOpen && !ResultsOpen ? 2f : 1f);
                rect.localScale = new Vector3(size, size, 1f);
                rect.anchoredPosition = new Vector2((headLeft + headRight) * 0.5f - width * 0.5f, -margin);
                rect.sizeDelta = new Vector2(Mathf.Max(200f, headRight - headLeft) / size, rect.sizeDelta.y);
            }
            var toast = FindPanel("AchievementToastPanel");
            if (toast != null)
            {
                toast.anchorMin = toast.anchorMax = toast.pivot = new Vector2(0.5f, 0f);
                toast.anchoredPosition = new Vector2(centre, above + (HintVisible ? hintHeight + Gap : 0f));
            }

            // Full-screen panels keep their design size and are drawn smaller on a phone.
            float fit = Mathf.Min(1f, height / OverlayMinHeight);
            overlayHost.localScale = new Vector3(fit, fit, 1f);
            overlayHost.sizeDelta = new Vector2(width, height) / fit;
        }

        /// <summary>A distance from the top of the safe area as a height of the screen (0…1).</summary>
        private static float BelowTop(float units)
            => (Screen.safeArea.yMax - units * Metrics.ScaleFactor) / Mathf.Max(1f, Screen.height);

        private static float HeadlineSize => Metrics.Phone ? 0.68f : 0.9f;

        private static void Show(CanvasGroup group, bool on)
        {
            if (group == null) return;
            group.alpha = on ? 1f : 0f;
            group.blocksRaycasts = group.interactable = on;
        }

        // Periodic Table & Element Explorer (a full-screen panel over the lab) and the language,
        // side by side at the top of Lab Controls.
        private PeriodicTableView periodicTable;

        private void CreateMenuRow()
        {
            periodicTable = PeriodicTableView.Create(overlayHost, null);
            var row = UiKit.Row(controlsPanel != null ? controlsPanel : scrolls[TestsTab].content, "MenuRow");
            row.SetSiblingIndex(1);   // below the panel's title
            row.GetComponent<LayoutElement>().preferredHeight = 42f;
            UiKit.AddButton(row, "PeriodicTableButton", "Periodic Table", LabTheme.Accent, () => periodicTable.Open());
            LanguageButton.Create(row);
            TextSizeButtons.Create(row);
            // A phone shows only the first rows of the controls: the temperature is one of them.
            var temperature = controlsPanel != null ? controlsPanel.GetComponentInChildren<TemperatureSliderView>(true) : null;
            if (Metrics.Phone && temperature != null) temperature.transform.SetSiblingIndex(2);
        }

        /// <summary>An arrow at the foot of the column: the list goes on below.</summary>
        private static GameObject CreateMoreBelow(RectTransform column)
        {
            var badge = NewRect("MoreBelow", column);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0.5f, 0f);
            badge.anchoredPosition = Vector2.zero;
            badge.sizeDelta = new Vector2(56f, MoreHeight - 2f);
            var back = badge.gameObject.AddComponent<Image>();
            LabTheme.Round(back, LabTheme.Accent, 1f);
            back.raycastTarget = false;
            badge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            for (int side = -1; side <= 1; side += 2)
            {
                var stroke = NewRect("Stroke", badge);
                stroke.anchorMin = stroke.anchorMax = stroke.pivot = new Vector2(0.5f, 0.5f);
                stroke.anchoredPosition = new Vector2(side * 4.2f, 0f);
                stroke.sizeDelta = new Vector2(12f, 2.5f);
                stroke.localRotation = Quaternion.Euler(0f, 0f, side * 32f);
                var line = stroke.gameObject.AddComponent<Image>();
                line.color = Color.white;
                line.raycastTarget = false;
            }
            return badge.gameObject;
        }

        private static void AddPicture(RectTransform button, string resource, float inset)
        {
            var rect = NewRect("Picture", button);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            var picture = rect.gameObject.AddComponent<RawImage>();
            picture.texture = Resources.Load<Texture2D>(resource);
            picture.raycastTarget = false;
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
        }

        private Image CreateTab(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var rect = NewRect(label + "Tab", parent);
            var image = rect.gameObject.AddComponent<Image>();
            LabTheme.Round(image, TabOff, 2f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var textRect = NewRect("Label", rect);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 0f);
            textRect.offsetMax = new Vector2(-5f, 0f);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = label;
            text.fontSize = 18;
            text.enableAutoSizing = true;   // five tabs share the phone column
            text.fontSizeMin = 11;
            text.fontSizeMax = 18;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return image;
        }

        private static ScrollRect CreateScrollList(string name, RectTransform column)
        {
            var root = NewRect(name, column);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = new Vector2(0f, MoreHeight);   // the arrow of a longer list has its own strip
            root.offsetMax = new Vector2(0f, -(TabHeight + Gap));
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);    // invisible, but catches drags between panels

            var viewport = NewRect("Viewport", root);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var list = content.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = Gap;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            return scroll;
        }

        /// <summary>Moves a panel into a scroll list and lets its height follow its text.</summary>
        private void Adopt(string panelName, RectTransform content)
        {
            var panel = FindPanel(panelName);
            if (panel == null)
            {
                Debug.LogWarning($"[LabScreenLayout] Panel '{panelName}' not found.");
                return;
            }

            panel.SetParent(content, false);
            panel.anchorMin = new Vector2(0f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.localScale = Vector3.one;

            // The list sizes the panel now; a fitter on the panel would fight it.
            var fitter = panel.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;

            if (panel.GetComponent<LayoutGroup>() == null)
            {
                var element = panel.GetComponent<LayoutElement>();
                if (element == null) element = panel.gameObject.AddComponent<LayoutElement>();
                element.preferredHeight = Mathf.Max(element.preferredHeight, panel.sizeDelta.y);
            }

            // Fixed 28-unit text rows cut long explanations; let each text take its wrapped height.
            foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.enableWordWrapping = true;
                var element = text.GetComponent<LayoutElement>();
                if (element != null && element.preferredHeight > 0f)
                {
                    element.minHeight = Mathf.Max(element.minHeight, 18f);
                    element.preferredHeight = -1f;
                }
            }
        }

        private void ShowTab(int tab)
        {
            if (scrolls == null) return;
            activeTab = tab;
            for (int i = 0; i < scrolls.Length; i++)
            {
                scrolls[i].gameObject.SetActive(i == tab);
                tabImages[i].color = i == tab ? TabOn : TabOff;
            }
            Canvas.ForceUpdateCanvases();
            scrolls[tab].verticalNormalizedPosition = 1f;
        }

        // ── Helpers ────────────────────────────────────────────────────

        private RectTransform FindPanel(string panelName)
        {
            var root = safeArea != null ? safeArea : transform;
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                if (rect.name == panelName) return rect;
            return null;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
