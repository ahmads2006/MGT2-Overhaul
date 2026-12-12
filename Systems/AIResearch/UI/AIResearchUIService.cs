using System.Collections;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace MGT2_OverhaulMod.Systems.AIResearch.UI
{
    public sealed class AIResearchUIService
    {
        private const string RootName = "MGT2_AIResearchUI";
        private readonly AIResearchDepartmentManager _departments;
        private readonly AIResearchDepartmentSelectionManager _selections;
        private readonly IAIResearchService _research;
        private readonly EventBus _events;
        private readonly HashSet<string> _loggedCanvasTransformWarnings = new HashSet<string>(StringComparer.Ordinal);

        private GUI_Main _guiMain;
        private GameObject _root;
        private Transform _categoryArea;
        private Transform _categoryContent;
        private Transform _projectArea;
        private Transform _projectContent;
        private Transform _detailsArea;
        private Transform _detailsContent;
        private ScrollRect _categoryScroll;
        private ScrollRect _projectScroll;
        private ScrollRect _detailsScroll;
        private Button _selectButton;
        private Text _selectButtonLabel;
        private Text _selectionErrorText;
        private AIResearchUIRefreshScheduler _refreshScheduler;
        private Font _font;
        private Text _departmentValue;
        private Text _currentProjectValue;
        private int _roomId = -1;
        private EventBus.SubscriptionToken _progressSubscription;
        private EventBus.SubscriptionToken _availabilitySubscription;
        private AIResearchCategory _category = AIResearchCategory.Foundations;
        private string _focusedNodeId;
        private string _selectionError;
        private bool _opening;
        private bool _disposed;

        public AIResearchUIService(
            AIResearchDepartmentManager departments,
            AIResearchDepartmentSelectionManager selections,
            IAIResearchService research,
            EventBus events = null)
        {
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
            _selections = selections ?? throw new ArgumentNullException(nameof(selections));
            _research = research ?? throw new ArgumentNullException(nameof(research));
            _events = events;
            _departments.DepartmentIdentityInvalidated += OnDepartmentIdentityInvalidated;
        }

        public bool IsOpening(GUI_Main guiMain)
        {
            return _opening && ReferenceEquals(_guiMain, guiMain);
        }

        public bool TryOpen(GUI_Main guiMain, int roomId, int livePhysicalRoomType, out string error)
        {
            error = null;
            if (_disposed || guiMain == null)
            {
                error = "The AI Research UI service or game menu is unavailable.";
                return false;
            }

            DepartmentIdentityResolution resolution = _departments.ResolveIdentity(
                roomId,
                livePhysicalRoomType,
                out _,
                out string identityReason);
            if (resolution != DepartmentIdentityResolution.Valid)
            {
                error = resolution == DepartmentIdentityResolution.Invalid
                    ? identityReason ?? "The AI Research Department identity is invalid."
                    : "The room has no AI Research Department identity.";
                return false;
            }

            try
            {
                if (!EnsureRoot(guiMain, out error))
                    return false;

                _roomId = roomId;
                _category = AIResearchCategory.Foundations;
                _focusedNodeId = _selections.GetSelectedNodeId(roomId);
                ResearchNodeDefinition selectedDefinition = _focusedNodeId == null
                    ? null
                    : _research.Definitions.FirstOrDefault(definition =>
                        string.Equals(definition.Id, _focusedNodeId, StringComparison.Ordinal));
                if (selectedDefinition != null)
                    _category = selectedDefinition.Category;
                else
                {
                    _focusedNodeId = _research.Definitions
                        .FirstOrDefault(definition => definition.Category == _category)?.Id;
                }
                _selectionError = null;

                _opening = true;
                _guiMain.OpenMenu(false);
                _root.SetActive(true);
                SubscribeToResearchEvents();
                Canvas.ForceUpdateCanvases();
                Render();
                return true;
            }
            catch (Exception ex)
            {
                error = $"Could not open the AI Research UI: {ex.Message}";
                HideRoot();
                try
                {
                    if (guiMain.menuOpen)
                        guiMain.CloseMenu();
                }
                catch (Exception closeException)
                {
                    Plugin.Log?.LogError($"[AIResearchUI] Could not restore menu state after an opening failure: {closeException}");
                }
                return false;
            }
            finally
            {
                _opening = false;
            }
        }

        public void OnExternalMenuOpening(GUI_Main guiMain)
        {
            if (_opening && ReferenceEquals(_guiMain, guiMain))
                return;
            if (ReferenceEquals(_guiMain, guiMain) && _root != null && _root.activeSelf)
                HideRoot();
        }

        public void OnGameMenuClosing(GUI_Main guiMain)
        {
            if (ReferenceEquals(_guiMain, guiMain))
                HideRoot();
        }

        public void CloseForSessionEnd()
        {
            HideRoot();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _departments.DepartmentIdentityInvalidated -= OnDepartmentIdentityInvalidated;
            _progressSubscription?.Dispose();
            _progressSubscription = null;
            _availabilitySubscription?.Dispose();
            _availabilitySubscription = null;
            HideRoot();
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _root = null;
            _guiMain = null;
        }

        private bool EnsureRoot(GUI_Main guiMain, out string error)
        {
            error = null;
            Transform menuParent = AccessTools.Field(typeof(GUI_Main), "menuParent")?
                .GetValue(guiMain) as GameObject is GameObject menuParentObject
                ? menuParentObject.transform
                : null;
            Canvas canvas = ResolveHostCanvas(guiMain, menuParent);
            if (canvas == null)
            {
                LogCanvasDiscoveryFailure(guiMain, menuParent);
                error = $"No valid Canvas was found for GUI_Main '{guiMain.gameObject.name}' or its registered UI objects.";
                return false;
            }

            if (_root != null &&
                ReferenceEquals(_guiMain, guiMain) &&
                _root.transform.parent == canvas.transform &&
                _categoryArea != null &&
                _projectArea != null &&
                _detailsArea != null &&
                _categoryContent != null &&
                _projectContent != null &&
                _detailsContent != null)
            {
                return true;
            }

            if (_root != null)
            {
                HideRoot();
                UnityEngine.Object.Destroy(_root);
                _root = null;
                _categoryArea = null;
                _categoryContent = null;
                _projectArea = null;
                _projectContent = null;
                _detailsArea = null;
                _detailsContent = null;
            }

            if (_guiMain != null && !ReferenceEquals(_guiMain, guiMain))
            {
                _guiMain = null;
            }

            _guiMain = guiMain;
            _font = guiMain.GetComponentsInChildren<Text>(true)
                .Select(text => text != null ? text.font : null)
                .FirstOrDefault(font => font != null);
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
            {
                _guiMain = null;
                error = "No usable UI font was found.";
                return false;
            }

            Transform existing = canvas.transform.Find(RootName);
            _root = existing != null ? existing.gameObject : new GameObject(RootName, typeof(RectTransform));
            _refreshScheduler = _root.GetComponent<AIResearchUIRefreshScheduler>();
            if (_refreshScheduler == null)
                _refreshScheduler = _root.AddComponent<AIResearchUIRefreshScheduler>();
            RectTransform rootRect = _root.GetComponent<RectTransform>();
            rootRect.SetParent(canvas.transform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.localScale = Vector3.one;

            try
            {
                if (_root.transform.childCount == 0)
                    BuildPanel();
                else
                    CachePanelRegions();
                if (_categoryArea == null || _projectArea == null || _detailsArea == null ||
                    _categoryContent == null || _projectContent == null || _detailsContent == null)
                    throw new InvalidOperationException("The AI Research panel hierarchy could not be initialized.");
            }
            catch
            {
                _root.SetActive(false);
                _root.transform.DetachChildren();
                _categoryArea = null;
                _categoryContent = null;
                _projectArea = null;
                _projectContent = null;
                _detailsArea = null;
                _detailsContent = null;
                _categoryScroll = null;
                _projectScroll = null;
                _detailsScroll = null;
                _selectButton = null;
                _selectButtonLabel = null;
                _selectionErrorText = null;
                throw;
            }

            Transform panel = _root.transform.Find("Panel");
            _root.SetActive(false);
            RectTransform canvasRect = canvas.transform as RectTransform;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.GetComponentInParent<CanvasScaler>(true);
            Vector3 canvasScale = canvas.transform.lossyScale;
            Vector3 parentScale = canvas.transform.parent != null
                ? canvas.transform.parent.lossyScale
                : Vector3.one;
            Plugin.Log?.LogInfo(
                $"[AIResearchUI] Canvas host resolved: canvas='{canvas.name}', path='{GetHierarchyPath(canvas.transform)}', " +
                $"parent='{(canvas.transform.parent != null ? GetHierarchyPath(canvas.transform.parent) : "<root>")}', " +
                $"activeSelf={canvas.gameObject.activeSelf}, activeInHierarchy={canvas.gameObject.activeInHierarchy}, " +
                $"enabled={canvas.enabled}, renderMode={canvas.renderMode}, sortingOrder={canvas.sortingOrder}, " +
                $"relationshipToGUI={GetHierarchyRelationship(guiMain.transform, canvas.transform)}, " +
                $"guiMain='{guiMain.gameObject.name}', menuParent='{(menuParent != null ? GetHierarchyPath(menuParent) : "<null>")}', " +
                $"screen={Screen.width}x{Screen.height}, canvasRect={(canvasRect != null ? $"{canvasRect.rect.width:0.##}x{canvasRect.rect.height:0.##}" : "<none>")}, " +
                $"canvasScaleFactor={canvas.scaleFactor:0.###}, canvasLocalScale={canvas.transform.localScale}, canvasLossyScale={canvasScale}, " +
                $"canvasParentLossyScale={parentScale}, canvasScaler={(scaler != null ? $"{scaler.uiScaleMode}/{scaler.screenMatchMode}, reference={scaler.referenceResolution}, match={scaler.matchWidthOrHeight:0.##}" : "<none>")}.");
            Plugin.Log?.LogInfo($"[AIResearchUI] Canvas transform chain: {GetTransformChainDiagnostic(canvas.transform)}");
            LogCanvasTransformWarningIfNeeded(canvas);
            return true;
        }

        private static Canvas ResolveHostCanvas(GUI_Main guiMain, Transform menuParent)
        {
            Canvas directCanvas = guiMain.GetComponent<Canvas>();
            if (IsLoadedSceneCanvas(directCanvas))
                return directCanvas;

            Canvas guiAncestor = guiMain.GetComponentInParent<Canvas>(true);
            if (IsLoadedSceneCanvas(guiAncestor))
                return guiAncestor;

            Canvas menuParentAncestor = menuParent != null
                ? menuParent.GetComponentInParent<Canvas>(true)
                : null;
            if (IsLoadedSceneCanvas(menuParentAncestor))
                return menuParentAncestor;

            var candidates = new HashSet<Canvas>();
            AddCanvases(candidates, guiMain.GetComponentsInChildren<Canvas>(true));
            if (menuParent != null)
                AddCanvases(candidates, menuParent.GetComponentsInChildren<Canvas>(true));

            GameObject[] uiObjects = AccessTools.Field(typeof(GUI_Main), "uiObjects")?
                .GetValue(guiMain) as GameObject[];
            if (uiObjects != null)
            {
                foreach (GameObject uiObject in uiObjects)
                {
                    if (uiObject == null || !uiObject.scene.IsValid() || !uiObject.scene.isLoaded)
                        continue;

                    Canvas parentCanvas = uiObject.GetComponentInParent<Canvas>(true);
                    if (IsLoadedSceneCanvas(parentCanvas))
                        candidates.Add(parentCanvas);
                    AddCanvases(candidates, uiObject.GetComponentsInChildren<Canvas>(true));
                }
            }

            if (menuParent != null)
            {
                Canvas[] containingMenuParent = candidates
                    .Where(canvas => menuParent == canvas.transform || menuParent.IsChildOf(canvas.transform))
                    .ToArray();
                if (containingMenuParent.Length == 1)
                    return containingMenuParent[0];
            }

            return candidates.Count == 1 ? candidates.Single() : null;
        }

        private static void AddCanvases(ISet<Canvas> destination, IEnumerable<Canvas> canvases)
        {
            foreach (Canvas canvas in canvases)
            {
                if (IsLoadedSceneCanvas(canvas))
                    destination.Add(canvas);
            }
        }

        private static bool IsLoadedSceneCanvas(Canvas canvas)
        {
            return canvas != null &&
                canvas.gameObject.scene.IsValid() &&
                canvas.gameObject.scene.isLoaded;
        }

        private static void LogCanvasDiscoveryFailure(GUI_Main guiMain, Transform menuParent)
        {
            GameObject[] uiObjects = AccessTools.Field(typeof(GUI_Main), "uiObjects")?
                .GetValue(guiMain) as GameObject[];
            int uiObjectCount = uiObjects?.Length ?? 0;
            Plugin.Log?.LogWarning(
                $"[AIResearchUI] Canvas discovery failed for GUI_Main '{guiMain.gameObject.name}' " +
                $"at '{GetHierarchyPath(guiMain.transform)}'; menuParent='{(menuParent != null ? GetHierarchyPath(menuParent) : "<null>")}', " +
                $"uiObjects={uiObjectCount}. Loaded scene Canvas candidates follow.");

            Canvas[] sceneCanvases = Resources.FindObjectsOfTypeAll<Canvas>()
                .Where(IsLoadedSceneCanvas)
                .OrderBy(canvas => GetHierarchyPath(canvas.transform), StringComparer.Ordinal)
                .ToArray();
            foreach (Canvas canvas in sceneCanvases)
            {
                Plugin.Log?.LogWarning(
                    $"[AIResearchUI] Canvas candidate: name='{canvas.name}', path='{GetHierarchyPath(canvas.transform)}', " +
                    $"parent='{(canvas.transform.parent != null ? GetHierarchyPath(canvas.transform.parent) : "<root>")}', " +
                    $"activeSelf={canvas.gameObject.activeSelf}, activeInHierarchy={canvas.gameObject.activeInHierarchy}, " +
                    $"enabled={canvas.enabled}, renderMode={canvas.renderMode}, sortingOrder={canvas.sortingOrder}, " +
                    $"relationshipToGUI={GetHierarchyRelationship(guiMain.transform, canvas.transform)}, " +
                    $"relationshipToMenuParent={(menuParent != null ? GetHierarchyRelationship(menuParent, canvas.transform) : "unavailable")}.");
            }

            if (sceneCanvases.Length == 0)
                Plugin.Log?.LogWarning("[AIResearchUI] No Canvas components were found in loaded scenes.");
        }

        private static string GetHierarchyRelationship(Transform owner, Transform canvas)
        {
            if (owner == canvas)
                return "same-object";
            if (owner.IsChildOf(canvas))
                return "Canvas-ancestor";
            if (canvas.IsChildOf(owner))
                return "Canvas-descendant";
            return "separate-hierarchy";
        }

        private static string GetHierarchyPath(Transform transform)
        {
            if (transform == null)
                return "<null>";

            string path = transform.name;
            Transform parent = transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }
            return path;
        }

        private void BuildPanel()
        {
            Image backdrop = _root.GetComponent<Image>();
            if (backdrop == null)
                backdrop = _root.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 0.62f);
            backdrop.raycastTarget = true;

            GameObject panel = CreateAnchoredRect(
                "Panel", _root.transform, new Vector2(0.035f, 0.06f), new Vector2(0.965f, 0.94f),
                Vector2.zero, Vector2.zero);
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.10f, 0.13f, 0.18f, 0.98f);

            CreateAnchoredText(panel.transform, "Title", AIResearchLocalization.Get("title"), 27, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -58f), new Vector2(-140f, -12f), TextAnchor.MiddleLeft);
            CreateAnchoredButton(panel.transform, "Close", AIResearchLocalization.Get("close"),
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-124f, -54f), new Vector2(-16f, -12f),
                CloseFromUser, new Color(0.34f, 0.22f, 0.23f, 1f));

            CreateAnchoredText(panel.transform, "DepartmentLabel", AIResearchLocalization.Get("department"), 15,
                FontStyle.Bold, new Vector2(0.02f, 0.82f), new Vector2(0.13f, 0.92f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            _departmentValue = CreateAnchoredText(panel.transform, "DepartmentValue", string.Empty, 15,
                FontStyle.Normal, new Vector2(0.13f, 0.82f), new Vector2(0.30f, 0.92f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            CreateAnchoredText(panel.transform, "CurrentLabel", AIResearchLocalization.Get("current"), 15,
                FontStyle.Bold, new Vector2(0.32f, 0.82f), new Vector2(0.47f, 0.92f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            _currentProjectValue = CreateAnchoredText(panel.transform, "CurrentProjectValue", string.Empty, 15,
                FontStyle.Normal, new Vector2(0.47f, 0.82f), new Vector2(0.98f, 0.92f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);

            CreateAnchoredText(panel.transform, "CategoriesLabel", AIResearchLocalization.Get("categories"), 16,
                FontStyle.Bold, new Vector2(0.02f, 0.73f), new Vector2(0.20f, 0.81f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            CreateAnchoredText(panel.transform, "ProjectsLabel", AIResearchLocalization.Get("projects"), 16,
                FontStyle.Bold, new Vector2(0.22f, 0.73f), new Vector2(0.55f, 0.81f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            CreateAnchoredText(panel.transform, "DetailsLabel", AIResearchLocalization.Get("details"), 16,
                FontStyle.Bold, new Vector2(0.57f, 0.73f), new Vector2(0.98f, 0.81f),
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);

            _categoryArea = CreateAnchoredRect("Categories", panel.transform,
                new Vector2(0.02f, 0.04f), new Vector2(0.20f, 0.72f),
                Vector2.zero, Vector2.zero).transform;
            _projectArea = CreateAnchoredRect("Projects", panel.transform,
                new Vector2(0.22f, 0.04f), new Vector2(0.55f, 0.72f),
                Vector2.zero, Vector2.zero).transform;
            _detailsArea = CreateAnchoredRect("Details", panel.transform,
                new Vector2(0.57f, 0.04f), new Vector2(0.98f, 0.72f),
                Vector2.zero, Vector2.zero).transform;
            _categoryScroll = CreateScrollRegion(_categoryArea, out _categoryContent);
            _projectScroll = CreateScrollRegion(_projectArea, out _projectContent);
            _detailsScroll = CreateScrollRegion(_detailsArea, out _detailsContent,
                new Vector2(0f, 0.20f), new Vector2(1f, 1f));

            _selectionErrorText = CreateAnchoredText(_detailsArea, "SelectionError", string.Empty, 12,
                FontStyle.Normal, new Vector2(0f, 0.12f), new Vector2(1f, 0.20f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f), TextAnchor.MiddleLeft,
                new Color(1f, 0.63f, 0.55f, 1f));
            _selectButton = CreateAnchoredButton(_detailsArea, "SelectProject", string.Empty,
                new Vector2(0f, 0.01f), new Vector2(1f, 0.12f),
                new Vector2(8f, 4f), new Vector2(-8f, -4f),
                () => SelectProject(_focusedNodeId), new Color(0.20f, 0.38f, 0.27f, 1f));
            _selectButtonLabel = _selectButton.GetComponentInChildren<Text>();
        }

        private void CachePanelRegions()
        {
            Transform panel = _root.transform.Find("Panel");
            if (panel == null)
            {
                _root.transform.DetachChildren();
                BuildPanel();
                return;
            }
            _categoryArea = panel.Find("Categories");
            _projectArea = panel.Find("Projects");
            _detailsArea = panel.Find("Details");
            _categoryContent = _categoryArea != null ? _categoryArea.Find("Viewport/Content") : null;
            _projectContent = _projectArea != null ? _projectArea.Find("Viewport/Content") : null;
            _detailsContent = _detailsArea != null ? _detailsArea.Find("Viewport/Content") : null;
            _categoryScroll = _categoryArea != null ? _categoryArea.GetComponent<ScrollRect>() : null;
            _projectScroll = _projectArea != null ? _projectArea.GetComponent<ScrollRect>() : null;
            _detailsScroll = _detailsArea != null ? _detailsArea.GetComponent<ScrollRect>() : null;
            _departmentValue = panel.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(text => text.gameObject.name == "DepartmentValue");
            _currentProjectValue = panel.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(text => text.gameObject.name == "CurrentProjectValue");
            _selectionErrorText = panel.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(text => text.gameObject.name == "SelectionError");
            _selectButton = panel.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(button => button.gameObject.name == "SelectProject");
            _selectButtonLabel = _selectButton != null ? _selectButton.GetComponentInChildren<Text>() : null;
            if (_categoryArea == null || _projectArea == null || _detailsArea == null ||
                _categoryContent == null || _projectContent == null || _detailsContent == null ||
                _categoryScroll == null || _projectScroll == null || _detailsScroll == null ||
                _selectionErrorText == null || _selectButton == null || _selectButtonLabel == null)
            {
                _root.transform.DetachChildren();
                BuildPanel();
            }
        }

        private void Render()
        {
            if (_root == null || _roomId < 0 ||
                _departments.ResolveIdentity(_roomId, AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    out _, out _) != DepartmentIdentityResolution.Valid)
            {
                HideRoot();
                return;
            }

            ClearChildren(_categoryContent);
            ClearChildren(_projectContent);
            ClearChildren(_detailsContent);

            AIResearchDepartmentRecord department;
            if (!_departments.TryGetDepartment(_roomId, out department))
            {
                HideRoot();
                return;
            }

            string currentNodeId = _selections.GetSelectedNodeId(_roomId);
            ResearchNodeState selectedState = currentNodeId == null ? null : _research.GetNodeState(currentNodeId);
            string currentProject = selectedState == null
                ? AIResearchLocalization.Get("none")
                : AIResearchLocalization.ProjectName(selectedState.Definition);
            if (_departmentValue != null)
                _departmentValue.text = $"#{department.RoomId}";
            if (_currentProjectValue != null)
                _currentProjectValue.text = currentProject;

            AIResearchCategory[] categories = (AIResearchCategory[])Enum.GetValues(typeof(AIResearchCategory));
            SetContentHeight(_categoryContent, _categoryArea, categories.Length * 52f);
            for (int i = 0; i < categories.Length; i++)
            {
                AIResearchCategory captured = categories[i];
                CreateTopButton(_categoryContent, AIResearchLocalization.Category(captured), 44f, i * 52f,
                    () =>
                    {
                        _category = captured;
                        _focusedNodeId = null;
                        _selectionError = null;
                        Render();
                    }, captured == _category
                        ? new Color(0.23f, 0.38f, 0.52f, 1f)
                        : new Color(0.17f, 0.21f, 0.27f, 1f));
            }

            ResearchNodeDefinition[] definitions = _research.Definitions
                .Where(definition => definition.Category == _category)
                .ToArray();
            if (_focusedNodeId == null || !definitions.Any(definition => definition.Id == _focusedNodeId))
                _focusedNodeId = definitions.FirstOrDefault()?.Id;

            SetContentHeight(_projectContent, _projectArea, definitions.Length * 72f);
            for (int i = 0; i < definitions.Length; i++)
            {
                ResearchNodeDefinition definition = definitions[i];
                ResearchNodeState state = _research.GetNodeState(definition.Id);
                bool isSelected = string.Equals(currentNodeId, definition.Id, StringComparison.Ordinal);
                string status = isSelected
                    ? $"{AIResearchLocalization.Get("alreadySelected")} - {StatusText(state)}"
                    : StatusText(state);
                int row = i;
                CreateTopButton(_projectContent, $"{AIResearchLocalization.ProjectName(definition)}\n{status}",
                    64f, row * 72f,
                    () =>
                    {
                        _focusedNodeId = definition.Id;
                        _selectionError = null;
                        Render();
                    }, definition.Id == _focusedNodeId
                        ? new Color(0.23f, 0.38f, 0.52f, 1f)
                        : new Color(0.17f, 0.21f, 0.27f, 1f));
            }

            RenderDetails(_focusedNodeId, currentNodeId);
        }

        private void RenderDetails(string nodeId, string currentNodeId)
        {
            ResearchNodeState state = nodeId == null ? null : _research.GetNodeState(nodeId);
            if (state == null)
            {
                _selectionErrorText.text = _selectionError == null
                    ? string.Empty
                    : $"{AIResearchLocalization.Get("selectionFailed")} {_selectionError}";
                _selectButton.interactable = false;
                _selectButtonLabel.text = AIResearchLocalization.Get("select");
                SetContentHeight(_detailsContent, _detailsArea, _detailsArea.GetComponent<RectTransform>().rect.height);
                CreateTopText(_detailsContent, AIResearchLocalization.Get("none"), 16, FontStyle.Normal,
                    0f, 80f, TextAnchor.UpperLeft);
                return;
            }

            ResearchNodeDefinition definition = state.Definition;
            bool isSelected = string.Equals(currentNodeId, definition.Id, StringComparison.Ordinal);
            string aiPrerequisites = definition.PrerequisiteIds.Count == 0
                ? AIResearchLocalization.Get("none")
                : string.Join(", ", definition.PrerequisiteIds.Select(id =>
                {
                    ResearchNodeDefinition prerequisite = _research.Definitions
                        .FirstOrDefault(item => item.Id == id);
                    return prerequisite == null ? id : AIResearchLocalization.ProjectName(prerequisite);
                }));
            string vanillaPrerequisites = definition.VanillaPrerequisiteUnlockIds.Count == 0
                ? string.Empty
                : "\nVanilla unlocks: " + string.Join(", ", definition.VanillaPrerequisiteUnlockIds);
            string lockReason = state.Status == ResearchNodeStatus.Locked && !string.IsNullOrEmpty(state.LockReason)
                ? "\n" + state.LockReason
                : string.Empty;
            string details =
                $"{AIResearchLocalization.ProjectDescription(definition)}\n\n" +
                $"{StatusText(state)}{(isSelected ? " · " + AIResearchLocalization.Get("alreadySelected") : string.Empty)}\n\n" +
                $"{AIResearchLocalization.Get("prerequisites")}: {aiPrerequisites}{vanillaPrerequisites}{lockReason}\n\n" +
                $"{AIResearchLocalization.Get("work")}: {state.WorkCompleted:0.##} / {state.WorkRequired:0.##}\n" +
                $"{AIResearchLocalization.Get("duration")}: {state.WeeksElapsed} / {state.WeeksRequired} {AIResearchLocalization.Get("weeks")}" +
                (definition.AvailableFrom.HasValue
                    ? $"\n{AIResearchLocalization.Get("availability")}: {definition.AvailableFrom.Value}"
                    : string.Empty);
            CreateTopText(_detailsContent, AIResearchLocalization.ProjectName(definition), 19, FontStyle.Bold,
                0f, 40f, TextAnchor.MiddleLeft);
            Text detailsText = CreateTopText(_detailsContent, details, 15, FontStyle.Normal,
                48f, 80f, TextAnchor.UpperLeft);
            Canvas.ForceUpdateCanvases();
            float detailsHeight = Mathf.Max(80f, detailsText.preferredHeight);
            RectTransform detailsRect = detailsText.rectTransform;
            detailsRect.sizeDelta = new Vector2(0f, detailsHeight);
            SetContentHeight(_detailsContent, _detailsArea,
                56f + detailsHeight + 20f);
            _selectionErrorText.text = _selectionError == null
                ? string.Empty
                : $"{AIResearchLocalization.Get("selectionFailed")} {_selectionError}";

            bool canSelect = isSelected
                ? state.Status != ResearchNodeStatus.Completed
                : state.Status == ResearchNodeStatus.Available ||
                  state.Status == ResearchNodeStatus.Active;
            _selectButtonLabel.text = isSelected
                ? AIResearchLocalization.Get("selected")
                : AIResearchLocalization.Get("select");
            _selectButton.interactable = canSelect;
        }

        private void SelectProject(string nodeId)
        {
            DepartmentIdentityResolution resolution = _departments.ResolveIdentity(
                _roomId,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                out _,
                out string reason);
            if (resolution != DepartmentIdentityResolution.Valid)
            {
                _selectionError = reason ?? AIResearchLocalization.Get("invalidIdentity");
                Plugin.Log?.LogWarning(
                    $"[AIResearchUI] Project selection rejected: department={_roomId}, node='{nodeId}', " +
                    $"result={resolution}, reason='{_selectionError}', stored='{_selections.GetSelectedNodeId(_roomId) ?? "<none>"}'.");
                HideRoot();
                return;
            }

            AIResearchOperationResult result = _selections.SelectProject(
                _roomId,
                nodeId,
                AIResearchDepartmentManager.ResearchRoomPhysicalType);
            string storedNodeId = _selections.GetSelectedNodeId(_roomId);
            bool storedForDepartment = string.Equals(storedNodeId, nodeId, StringComparison.Ordinal);
            string reasonText = string.IsNullOrWhiteSpace(result.Message) ? "<none>" : result.Message;
            if (result.IsSuccess)
            {
                Plugin.Log?.LogInfo(
                    $"[AIResearchUI] Project selection: department={_roomId}, node='{nodeId}', " +
                    $"result={result.Status}, storedForDepartment={storedForDepartment}, reason='{reasonText}'.");
            }
            else
            {
                Plugin.Log?.LogWarning(
                    $"[AIResearchUI] Project selection rejected: department={_roomId}, node='{nodeId}', " +
                    $"result={result.Status}, storedForDepartment={storedForDepartment}, reason='{reasonText}'.");
            }
            _selectionError = result.IsSuccess ? null : result.Message;
            if (result.IsSuccess)
                _focusedNodeId = nodeId;
            Render();
        }

        private static string StatusText(ResearchNodeState state)
        {
            if (state == null)
                return AIResearchLocalization.Get("locked");
            switch (state.Status)
            {
                case ResearchNodeStatus.Available:
                    return AIResearchLocalization.Get("available");
                case ResearchNodeStatus.Active:
                    return AIResearchLocalization.Get("active");
                case ResearchNodeStatus.Completed:
                    return AIResearchLocalization.Get("completed");
                default:
                    return AIResearchLocalization.Get("locked");
            }
        }

        private void CloseFromUser()
        {
            HideRoot();
            if (_guiMain != null && _guiMain.menuOpen)
                _guiMain.CloseMenu();
        }

        private void OnDepartmentIdentityInvalidated(int roomId)
        {
            if (_roomId != roomId)
                return;
            CloseFromUser();
        }

        private void HideRoot()
        {
            _refreshScheduler?.Cancel();
            if (_root != null)
                _root.SetActive(false);
            UnsubscribeFromResearchEvents();
            _roomId = -1;
            _focusedNodeId = null;
            _selectionError = null;
        }

        private void SubscribeToResearchEvents()
        {
            if (_events == null)
                return;

            if (_progressSubscription == null || _progressSubscription.IsDisposed)
                _progressSubscription = _events.Subscribe<AIResearchProgressChangedEvent>(OnResearchProgressChanged);
            if (_availabilitySubscription == null || _availabilitySubscription.IsDisposed)
                _availabilitySubscription = _events.Subscribe<AIResearchAvailabilityChangedEvent>(OnResearchAvailabilityChanged);
        }

        private void UnsubscribeFromResearchEvents()
        {
            _progressSubscription?.Dispose();
            _progressSubscription = null;
            _availabilitySubscription?.Dispose();
            _availabilitySubscription = null;
        }

        private void OnResearchProgressChanged(AIResearchProgressChangedEvent progress)
        {
            QueueRefreshForNode(progress?.NodeId);
        }

        private void OnResearchAvailabilityChanged(AIResearchAvailabilityChangedEvent availability)
        {
            QueueRefreshForNode(availability?.NodeId);
        }

        private void QueueRefreshForNode(string nodeId)
        {
            if (CanRefreshForNode(nodeId))
                _refreshScheduler?.Schedule(RefreshIfOpen);
        }

        private void RefreshIfOpen()
        {
            if (_root != null && _root.activeSelf && _roomId >= 0)
                Render();
        }

        private bool CanRefreshForNode(string nodeId)
        {
            return !_disposed &&
                _root != null &&
                _root.activeSelf &&
                _roomId >= 0 &&
                !string.IsNullOrEmpty(nodeId) &&
                (string.Equals(_focusedNodeId, nodeId, StringComparison.Ordinal) ||
                 string.Equals(_selections.GetSelectedNodeId(_roomId), nodeId, StringComparison.Ordinal));
        }

        private void LogCanvasTransformWarningIfNeeded(Canvas canvas)
        {
            Vector3 scale = canvas.transform.lossyScale;
            bool mirrored = scale.x <= 0f || scale.y <= 0f || scale.z <= 0f;
            bool nonUniform = Mathf.Abs(Mathf.Abs(scale.x) - Mathf.Abs(scale.y)) > 0.001f;
            if (!mirrored && !nonUniform)
                return;

            string key = GetHierarchyPath(canvas.transform);
            if (_loggedCanvasTransformWarnings.Add(key))
            {
                Plugin.Log?.LogWarning(
                    $"[AIResearchUI] Canvas host has a mirrored or non-uniform transform; verify UI orientation and scaling. " +
                    $"canvas='{key}', chain='{GetTransformChainDiagnostic(canvas.transform)}'.");
            }
        }

        private static string GetTransformChainDiagnostic(Transform transform)
        {
            var chain = new List<string>();
            for (Transform current = transform; current != null; current = current.parent)
            {
                RectTransform rect = current as RectTransform;
                string anchors = rect == null
                    ? string.Empty
                    : $", anchors={rect.anchorMin}->{rect.anchorMax}, pivot={rect.pivot}";
                chain.Add($"{current.name}(localScale={current.localScale}, localRotation={current.localRotation.eulerAngles}, lossyScale={current.lossyScale}{anchors})");
            }
            return string.Join(" <- ", chain);
        }

        private static GameObject CreateAnchoredRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return gameObject;
        }

        private static GameObject CreateTopRect(
            string name,
            Transform parent,
            float top,
            float height,
            float horizontalInset = 4f)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(horizontalInset, -top - height);
            rect.offsetMax = new Vector2(-horizontalInset, -top);
            return gameObject;
        }

        private ScrollRect CreateScrollRegion(
            Transform region,
            out Transform content,
            Vector2? anchorMin = null,
            Vector2? anchorMax = null)
        {
            Image background = region.gameObject.AddComponent<Image>();
            background.color = new Color(0.07f, 0.09f, 0.13f, 0.72f);
            background.raycastTarget = true;
            ScrollRect scroll = region.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;

            GameObject viewportObject = CreateAnchoredRect(
                "Viewport", region,
                anchorMin ?? Vector2.zero, anchorMax ?? Vector2.one,
                Vector2.zero, Vector2.zero);
            Image viewportImage = viewportObject.AddComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            viewportImage.raycastTarget = true;
            Mask mask = viewportObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            RectTransform contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.SetParent(viewportObject.transform, false);
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            contentRect.anchoredPosition = Vector2.zero;
            scroll.viewport = viewportObject.GetComponent<RectTransform>();
            scroll.content = contentRect;
            content = contentRect;
            return scroll;
        }

        private void SetContentHeight(Transform content, Transform region, float requiredHeight)
        {
            if (content == null || region == null)
                return;

            ScrollRect scroll = region.GetComponent<ScrollRect>();
            RectTransform viewport = scroll != null
                ? scroll.viewport
                : region.GetComponent<RectTransform>();
            RectTransform contentRect = content as RectTransform;
            if (viewport == null || contentRect == null)
                return;

            float visibleHeight = viewport.rect.height;
            if (visibleHeight <= 0f && _root != null)
            {
                RectTransform rootRect = _root.GetComponent<RectTransform>();
                visibleHeight = rootRect != null ? rootRect.rect.height * 0.60f : 0f;
            }
            contentRect.sizeDelta = new Vector2(0f, Mathf.Max(visibleHeight, requiredHeight));
        }

        private Text CreateAnchoredText(
            Transform parent,
            string objectName,
            string value,
            int fontSize,
            FontStyle fontStyle,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            TextAnchor alignment,
            Color? color = null)
        {
            GameObject textObject = CreateAnchoredRect(
                objectName, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            return ConfigureText(textObject, value, fontSize, fontStyle, alignment, color);
        }

        private Text CreateTopText(
            Transform parent,
            string value,
            int fontSize,
            FontStyle fontStyle,
            float top,
            float height,
            TextAnchor alignment)
        {
            GameObject textObject = CreateTopRect("Text", parent, top, height, 8f);
            return ConfigureText(textObject, value, fontSize, fontStyle, alignment, null);
        }

        private Text ConfigureText(
            GameObject textObject,
            string value,
            int fontSize,
            FontStyle fontStyle,
            TextAnchor alignment,
            Color? color)
        {
            Text text = textObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.color = color ?? new Color(0.91f, 0.93f, 0.96f, 1f);
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateAnchoredButton(
            Transform parent,
            string objectName,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Action onClick,
            Color color,
            bool interactable = true)
        {
            GameObject buttonObject = CreateAnchoredRect(
                objectName, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            Image image = buttonObject.AddComponent<Image>();
            image.color = color;
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;
            button.onClick.AddListener(() => onClick());
            CreateAnchoredText(buttonObject.transform, "Label", label, 14, FontStyle.Normal,
                Vector2.zero, Vector2.one, new Vector2(7f, 4f), new Vector2(-7f, -4f),
                TextAnchor.MiddleCenter);
            return button;
        }

        private Button CreateTopButton(
            Transform parent,
            string label,
            float height,
            float top,
            Action onClick,
            Color color)
        {
            GameObject buttonObject = CreateTopRect("Button", parent, top, height);
            Image image = buttonObject.AddComponent<Image>();
            image.color = color;
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            CreateAnchoredText(buttonObject.transform, "Label", label, 14, FontStyle.Normal,
                Vector2.zero, Vector2.one, new Vector2(7f, 4f), new Vector2(-7f, -4f),
                TextAnchor.MiddleCenter);
            return button;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
                return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }
    }

    public sealed class AIResearchUIRefreshScheduler : MonoBehaviour
    {
        private Coroutine _pendingRefresh;
        private Action _refresh;

        public void Schedule(Action refresh)
        {
            _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
            if (_pendingRefresh == null)
                _pendingRefresh = StartCoroutine(RefreshAfterDelay());
        }

        public void Cancel()
        {
            if (_pendingRefresh != null)
                StopCoroutine(_pendingRefresh);
            _pendingRefresh = null;
            _refresh = null;
        }

        private IEnumerator RefreshAfterDelay()
        {
            yield return new WaitForSecondsRealtime(0.2f);
            _pendingRefresh = null;
            Action refresh = _refresh;
            _refresh = null;
            refresh?.Invoke();
        }

        private void OnDisable()
        {
            Cancel();
        }
    }
}
