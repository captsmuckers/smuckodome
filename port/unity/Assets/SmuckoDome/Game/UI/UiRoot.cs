using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-S-UI-00: the UI Toolkit base. One UIDocument on a runtime PanelSettings (scale with screen size, 1280 x 720
    /// reference, like the Godot project's canvas), the theme sheet, and the screens as layers in draw order: the HUD,
    /// the practice bar, the vote menu (P4-YARD-07), the pre-match screen. Only where something draws (a dedicated server or a batch
    /// test builds the screens' elements without a panel).
    /// </summary>
    public sealed class UiRoot : MonoBehaviour
    {
        public UIDocument Doc = null!;
        public readonly HudScreen Hud = new HudScreen();
        public readonly PracticeBar Practice = new PracticeBar();
        public readonly VoteMenu Vote = new VoteMenu();
        public readonly PrematchScreen Prematch = new PrematchScreen();
        public readonly PromptBar Prompt = new PromptBar();
        /// <summary>P4-YARD-17: THE MIRROR (the yard's shop).</summary>
        public readonly ShopPanel Shop = new ShopPanel();

        public static UiRoot Create(Transform parent)
        {
            var go = new GameObject("UiRoot");
            go.transform.SetParent(parent, false);
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1280, 720);
            ps.match = 0.5f;
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            var ui = go.AddComponent<UiRoot>();
            ui.Doc = doc;
            return ui;
        }

        void OnEnable()
        {
            if (Doc == null)
                return;
            var root = Doc.rootVisualElement;
            if (UiStyle.Sheet != null && !root.styleSheets.Contains(UiStyle.Sheet))
                root.styleSheets.Add(UiStyle.Sheet);
            root.pickingMode = PickingMode.Ignore;
            foreach (var e in new VisualElement[] { Hud.Root, Prompt.Root, Practice.Root, Vote.Root, Shop.Root, Prematch.Root })
                if (e.parent != root)
                    root.Add(e);
        }

        void Start() => OnEnable();
    }
}
