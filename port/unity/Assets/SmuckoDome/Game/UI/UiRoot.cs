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
        /// <summary>The active mode's own panels (ModeBase.HudPanels: Lunch Wars' ability bar, minimap, shop...).</summary>
        public readonly ModePanels Modes = new ModePanels();
        /// <summary>P4-YARD-17: THE MIRROR (the yard's shop).</summary>
        public readonly ShopPanel Shop = new ShopPanel();
        /// <summary>P4-KART-25: the cup standings between races (standings_ui.gd).</summary>
        public readonly StandingsBoardView Standings = new StandingsBoardView();
        /// <summary>P4-CAS-24: the wallet card, top right (wallet_hud.gd).</summary>
        public readonly WalletCardView Wallet = new WalletCardView();
        /// <summary>The end-of-match results card (results_card.gd; section 7 #12).</summary>
        public readonly ResultsCardView Results = new ResultsCardView();
        /// <summary>The pause menu (hud.gd _build_pause) and Settings (settings.gd).</summary>
        public readonly PauseMenu Pause = new PauseMenu();
        public readonly SettingsScreen Settings = new SettingsScreen();
        /// <summary>A controller's focus in the menus (Godot's Control focus; the ring over the focused button).</summary>
        public readonly PadNav Nav = new PadNav();
        /// <summary>bug_report.gd's window, and hud.gd bug_toast's line (bottom, 96 px up).</summary>
        public readonly BugReportWindow Report = new BugReportWindow();
        /// <summary>chat_box.gd: the text chat box.</summary>
        public readonly ChatBox Chat = new ChatBox();
        /// <summary>voice_hud.gd: ON AIR and who is talking.</summary>
        public readonly VoiceHud VoiceHud = new VoiceHud();
        public readonly Label BugToast = MakeToast();
        public double BugToastT;

        static Label MakeToast()
        {
            var l = UiStyle.Text("", 22, new Color(1, 0.95f, 0.7f), true, "bug_toast");
            l.style.position = Position.Absolute;
            l.style.left = l.style.right = 0;
            l.style.bottom = 96;
            l.style.unityTextAlign = TextAnchor.LowerCenter;
            l.style.unityTextOutlineWidth = 0.6f;
            l.style.unityTextOutlineColor = UiStyle.Ink;
            l.pickingMode = PickingMode.Ignore;
            l.style.display = DisplayStyle.None;
            return l;
        }

        /// <summary>hud.gd:1084-1093 bug_toast: shown 8 s with the "add a note" key, else 4 s; fades in its last second.</summary>
        public void Toast(string text, bool offerNote, string noteKey)
        {
            BugToast.text = text + (offerNote ? "  (" + noteKey + ": add a note)" : "");
            BugToast.style.display = DisplayStyle.Flex;
            BugToast.style.opacity = 1;
            BugToastT = offerNote ? 8.0 : 4.0;
        }

        public void ToastTick(double dt)
        {
            if (BugToastT <= 0)
                return;
            BugToastT -= dt;
            BugToast.style.opacity = Mathf.Clamp01((float)BugToastT);
            if (BugToastT <= 0)
                BugToast.style.display = DisplayStyle.None;
        }
        /// <summary>P4-CAS-25: the drunk screen behind the HUD (a warm tint, the vignette's darkening, the nap's black).</summary>
        public readonly VisualElement Drunk = MakeLayer("DrunkVision");
        /// <summary>A black screen over everything (the casino's way down and up: CasinoArea.FadeAlpha). Opacity 0 = off.</summary>
        public readonly VisualElement Fade = MakeFade();
        /// <summary>The mode's cover (ModeBase.Cover) hangs in here, over the HUD.</summary>
        public readonly VisualElement CoverRoot = MakeLayer("Cover");

        public void SetCover(VisualElement? c)
        {
            if (c == null ? CoverRoot.childCount == 0 : c.parent == CoverRoot)
                return;
            CoverRoot.Clear();
            if (c != null)
                CoverRoot.Add(c);
            CoverRoot.style.display = c != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static VisualElement MakeLayer(string name)
        {
            var f = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            f.style.position = Position.Absolute;
            f.style.left = 0;
            f.style.top = 0;
            f.style.right = 0;
            f.style.bottom = 0;
            f.style.display = DisplayStyle.None;
            return f;
        }

        /// <summary>The drunk screen: warm tint + vignette darkening, then the nap's black (0..1 each).</summary>
        public void SetDrunk(float tint, float vignette, float black)
        {
            float a = Mathf.Clamp01(Mathf.Max(tint * 0.22f + vignette * 0.12f, black));
            var warm = new Color(0.55f, 0.32f, 0.12f);
            var c = Color.Lerp(warm, Color.black, Mathf.Clamp01(black + vignette * 0.3f));
            Drunk.style.backgroundColor = new Color(c.r, c.g, c.b, a);
            Drunk.style.display = a > 0.002f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static VisualElement MakeFade()
        {
            var f = new VisualElement { name = "ScreenFade", pickingMode = PickingMode.Ignore };
            f.style.position = Position.Absolute;
            f.style.left = 0;
            f.style.top = 0;
            f.style.right = 0;
            f.style.bottom = 0;
            f.style.backgroundColor = Color.black;
            f.style.opacity = 0f;
            f.style.display = DisplayStyle.None;
            return f;
        }

        /// <summary>Show the fade at this opacity (0 hides it).</summary>
        public void SetFade(float a)
        {
            Fade.style.opacity = a;
            Fade.style.display = a > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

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
            // (with no theme style sheet the document root doesn't fill the screen: its children are all absolute, so it
            // was 0 px tall and every percentage top (the announcements at 18 %, the centre line at 30 %) sat at the top,
            // over the title and the clock. The theme's .unity-ui-document__root rule, by hand)
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            // (a runtime PanelSettings with no theme style sheet has no font: every label drew empty in a player build.
            // The built-in runtime font, inherited by every element; Godot draws its default font too)
            if (root.style.unityFontDefinition.value.font == null && root.style.unityFontDefinition.value.fontAsset == null)
            {
                var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (f != null)
                    root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
            }
            foreach (var e in new VisualElement[] { Drunk, Hud.Root, Modes.Root, Prompt.Root, CoverRoot, Practice.Root, Vote.Root, Shop.Root, Prematch.Root, Wallet.Root, Standings.Root, Results.Root, VoiceHud.Root, Chat.Root, Pause.Root, Settings.Root, Report.Root, BugToast, Fade, Nav.Ring })
                if (e.parent != root)
                    root.Add(e);
        }

        void Start() => OnEnable();
    }
}
