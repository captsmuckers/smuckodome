using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using B = SmuckoDome.Core.Casino.BarRules;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Lilith working the bar (2026-12-20, after the first demo video: "slower and deliberate, to match her sultry,
    /// seductive personality"; no foot sliding, no clipping, real things in her hands).
    /// <list type="bullet">
    /// <item><b>Walks</b> follow the aisle paths the bar plans (App BarTable.PathBetween: inside the lane between the counter
    /// and the back bar), timed by Core BarRules.WalkTime exactly as the server times them: an eased turn on the spot,
    /// then the Mixamo catwalk, then an eased turn to face the work. A long walk starts with Female Start Walking and ends
    /// with Catwalk Walk Stop, both moved by their own root motion; between them (and on a short walk, which eases in and
    /// out) she cruises on the Catwalk Walk Forward loop with the animation's speed set from how fast she really moves
    /// (its measured root speed), so the stride always matches the ground: her feet never slide. Her heading eases round
    /// the corners (no snapping).</item>
    /// <item><b>Work</b> plays slower (Core ActPace) and puts the kit's real things in her hands: the drink's glass from the
    /// grab to the slide, the bottle she pours from, the glass in her other hand while she pours or pulls a beer.</item>
    /// <item>Without the Mixamo clips she glides the same paths on the same clock (the procedural idle); without the bar
    /// kit her hands stay empty.</item>
    /// </list>
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>One planned walk in world space: the path on the floor (first point = where it starts), the way she faces
        /// at the end, its length and the times of its three parts (turn, move, turn; Core BarRules).</summary>
        public sealed class WalkSpec
        {
            public List<Vector3> Path = new List<Vector3>();
            public Vector3 EndFwd = Vector3.forward;
            public float Len, TurnIn, Move, TurnOut;
            public float Total => TurnIn + Move + TurnOut;
        }

        /// <summary>Plans her own (untimed) walks the bar's way: from (pos, facing) to (pos, facing). Null: a straight line
        /// with Core's timing.</summary>
        public Func<Vector3, Vector3, Vector3, Vector3, WalkSpec>? Planner;

        /// <summary>One order's routine as the server timed it (BarTable.Serve.cs, Core BarRules.ServePlan): seconds per
        /// leg from its start; Elapsed = how much of it had already happened when this client heard of it.</summary>
        public struct ServeSpec
        {
            /// <summary>The station point (taps, shelf, glasses, register).</summary>
            public string Station;
            public WalkSpec GoWalk, CarryWalk, HomeWalk;
            public float Go, Work, Carry, Slide, Release, Elapsed, HomeWait;
            /// <summary>The glass she carries over ("" none), the bottle she pours from ("" none).</summary>
            public string Hold, Pour;
            /// <summary>The drink (its id): what the glass is filled with (World/DrinkFill), where the kit's glass comes empty.</summary>
            public string Fill;
            /// <summary>Where the server puts the drink down at the release (world, its bottom on the counter); null: unknown.</summary>
            public Vector3? ReleaseAt;
            /// <summary>Her captured take at the counter ("pour", "set"; Lilith.Takes).</summary>
            public string Take;
            /// <summary>A shaken drink (Core BarRules.Shaken): the Boston shaker instead of the bottle at the back bar.</summary>
            public bool Shake;
        }

        /// <summary>The serve on this client: her clock when it started, and its end (labs).</summary>
        public float ServeStart = -1f, ServeEnd = -1f;
        public bool Serving => ServeEnd > 0f && _t < ServeEnd;
        /// <summary>Saying a line now (Lilith.Speech.cs).</summary>
        public bool Speaking { get; private set; }
        /// <summary>Her own clock (seconds since she appeared).</summary>
        public float Clock => _t;
        /// <summary>Walking now (labs, the demo's camera).</summary>
        public bool Walking => _walk != null;
        /// <summary>Labs: walks done; the worst foot slip seen while cruising (|ground speed - stride speed| / ground speed,
        /// 0..1, over whole gait cycles); the last walk's ground distance and stride (root-motion) distance over those cycles (m); how far from the path's end she
        /// was when its time ran out (m: catch-up error).</summary>
        public int Walks;
        public float SlipMax, CruiseV, StrideV, ArriveErr;

        /// <summary>One step of her work: walk (a WalkSpec, or to a point), face a point's way, an action, a wait. Until
        /// (her clock, -1 = none) is its deadline; a step whose deadline had already passed when the routine was planned
        /// (a late-joining client) is skipped, a walk landing where it ends.</summary>
        sealed class WorkStep
        {
            public string Kind = "", Arg = "", Fill = "";
            /// <summary>A take's own start (her clock; negative: when its turn comes).</summary>
            public float From = -1f;
            /// <summary>What it needs laid out first.</summary>
            public Action? Before;
            public float Dur, Until = -1f;
            public Vector3 Pos, Fwd;
            public WalkSpec? Walk;
            public bool Skip;
            /// <summary>Something that happens part-way through an action (MidAt: its fraction): a glass in her hand, a
            /// bottle back on the shelf.</summary>
            public Action? Mid;
            public float MidAt;
        }
        readonly List<WorkStep> _steps = new List<WorkStep>();
        /// <summary>Things at a time on her clock, in time order (props into and out of her hands).</summary>
        readonly List<(float at, Action act)> _at = new List<(float, Action)>();
        float _stepEnd, _nextChore = 8f;
        bool _stepStarted;

        void At(float t, Action a)
        {
            int i = _at.Count;
            while (i > 0 && _at[i - 1].at > t)
                i--;
            _at.Insert(i, (t, a));
        }

        /// <summary>The points she works between (children of root named "lilith_*"); chores start when there are some.</summary>
        public void UsePoints(Transform root)
        {
            _pts.Clear();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("lilith_", StringComparison.Ordinal))
                    _pts[t.name.Substring(7)] = t;
        }

        /// <summary>One order: to the station, make it, carry it to the buyer's spot, slide it along the counter, linger,
        /// walk home. Every leg ends on the server's schedule.</summary>
        public void ServeRoutine(ServeSpec s)
        {
            _steps.Clear();
            _at.Clear();
            _goals.Clear();
            EndTake();
            HandedOver();
            _stepStarted = false;
            EndWalk(false);
            // (an order cuts a chore short: a rag in her hand goes back on its spot; the serve's own clock can't wait for it)
            if (_ragRest != null && !_ragRest.activeSelf)
                _ragRest.SetActive(true);
            PutBack();
            Prop(null, false);
            Prop(null, true);
            float t0 = _t - Mathf.Max(0f, s.Elapsed);
            float tGo = t0 + s.Go, tWork = tGo + s.Work, tCarry = tWork + s.Carry, tEnd = tCarry + s.Slide;
            ServeStart = t0;
            ServeEnd = tEnd;
            AddWalk(s.GoWalk, tGo);
            float w = s.Work;
            string hold = s.Hold ?? "", pour = s.Pour ?? "";
            // all of an order's takes or none (2026-12-22: without the clip she fetches with, she poured at the shelf the old way, and then
            // "poured" the full glass at the counter, where the bottle should have been)
            if (s.Take is { Length: > 0 } takes)
                foreach (var need in TakesFor(s.Station, takes))
                    if (!CanTake(need))
                    {
                        Debug.LogWarning("lilith: no clip for the take \"" + need + "\" (" + (TakeOf(need)?.Clip ?? "?") + "): this order the old way");
                        s.Take = "";
                        break;
                    }
            switch (s.Station)
            {
                case "taps" when s.Take == "setleft" && CanTake("pull") && CanTake("setleft"):
                    // (a glass from over the taps, filled under the handle she pulls; it stays in that hand all the way to him)
                    Add("take", "pull", w, default, default, tWork);
                    At(tGo + (TapMug - TakeOf("pull")!.From) / 0.9f, () => { Prop(hold, true); EmptyGlass(hold, s.Fill); });   // (from under the bar)
                    break;
                case "glasses" when s.Take == "set" && CanTake("reach"):
                case "shelf" when s.Take == "set" && CanTake("reach"):
                    Add("take", "reach", w, default, default, tWork);
                    At(tGo + 0.93f / 0.9f, () => Full(hold, s.Fill));
                    break;
                case "register" when s.Take == "set" && CanTake("low"):
                    Add("take", "low", w, default, default, tWork);
                    At(tGo + 1.55f / 0.9f, () => Full(hold, s.Fill));
                    break;
                case "shelf" when s.Take is "pour" or "shake" && CanTake("fetch") && CanTake(s.Take):
                    // (a glass, then the bottle, off the back bar; she pours it in front of him)
                    Add("take", "fetch", w, default, default, tWork);
                    At(tGo + 0.5f / 0.9f, () => { Prop(hold, true); EmptyGlass(hold, s.Fill); });
                    At(tGo + 1.62f / 0.9f, () => Prop(s.Shake ? "bar/shaker" : pour, false));
                    break;
                case "taps":
                    At(tGo + w * 0.08f, () => Prop(hold, true));          // (a glass from under the taps, in her left hand)
                    Add("act", "pull_beer", w, default, default, tWork);
                    At(tWork - 0.05f, () => { Prop(null, true); Full(hold, s.Fill); });
                    break;
                case "shelf" when s.Shake && Has("Flair_Shaker_02"):
                {
                    // a shaken drink (2026-12-20): the shaker from the back bar into her right hand, a slow shake (most of the
                    // window: Core gives shaken drinks ShakeWork, else it's a brief one), poured into the glass in her left
                    // hand, the shaker back under the bar, the glass on to the buyer
                    float pick = Mathf.Min(1.6f, w * 0.2f), shake = w * 0.62f;
                    Add("act", "pick_bottle", pick, default, default, tGo + pick);
                    At(tGo + pick * 0.45f, () => Prop("bar/shaker", false));
                    Add("act", "shake_drink", shake, default, default, tGo + pick + shake);
                    At(tGo + pick + shake * 0.5f, () => Prop(hold, true));   // (the glass to pour into)
                    Add("act", "pour", w - pick - shake, default, default, tWork);
                    At(tWork - 0.05f, () => { Prop(null, false); Prop(null, true); Full(hold, s.Fill); });
                    break;
                }
                case "shelf":
                    if (pour == "")
                    {
                        // (the bottle is the drink: PACIFICO)
                        Add("act", "pick_bottle", w, default, default, tWork);
                        At(tGo + w * 0.45f, () => Full(hold, s.Fill));
                        break;
                    }
                    Add("act", "pick_bottle", w * 0.4f, default, default, tGo + w * 0.4f);
                    At(tGo + w * 0.4f * 0.45f, () => Prop(pour, false));   // (the bottle, from the back bar)
                    At(tGo + w * 0.4f, () => Prop(hold, true));            // (the glass to pour into)
                    Add("act", "pour", w * 0.6f, default, default, tWork);
                    At(tWork - 0.05f, () => { Prop(null, false); Prop(null, true); Full(hold, s.Fill); });
                    break;
                case "glasses":
                    Add("act", "pick_glass", w, default, default, tWork);
                    At(tGo + w * 0.45f, () => Full(hold, s.Fill));          // (the grab under the bar: the glass is in her hand from here)
                    break;
                default:
                    Add("act", "pick_up", w, default, default, tWork);
                    if (hold != "")
                        At(tGo + w * 0.45f, () => Full(hold, s.Fill));
                    break;
            }
            AddWalk(s.CarryWalk, tCarry);
            // the set-down (2026-12-20): she reaches over the counter and lowers the drink onto the exact spot the server
            // puts it at the release, lets go there (the real drink, sliding on, takes over from the one in her hand), and
            // her hand lifts off; without the spot (an old server) the slide gesture as before
            float tRel = t0 + s.Release;
            if (s.ReleaseAt is Vector3 mark && hold != "" && NewBody && CanTake(s.Take))
            {
                float take = TakeOf(s.Take)!.Length;
                _steps.Add(new WorkStep { Kind = "take", Arg = s.Take, Pos = mark, Fill = s.Fill, From = tCarry, Until = tCarry + take });
                if (s.Take is "pour" or "shake" && CanTake("stow"))
                    _steps.Add(new WorkStep { Kind = "take", Arg = "stow", Pos = mark, From = tCarry + take, Until = tEnd });
            }
            else
            if (s.ReleaseAt is Vector3 rel && hold != "")
            {
                Add("wait", "", 0f, default, default, tEnd);
                SetDown(false, rel, NewBody ? tRel - 1.25f : Mathf.Max(tCarry, tRel - 0.9f), tRel, Mathf.Min(tEnd + s.HomeWait, tRel + (NewBody ? 1.6f : 0.85f)), () => { Prop(null, false); Prop(null, true); });
            }
            else
            {
                Add("act", "slide_drink", s.Slide, default, default, tEnd);
                At(tRel, () => Prop(null, false));   // (the server spawns the real drink now)
            }
            float tHome = tEnd + s.HomeWait;
            Add("wait", "", 0f, default, default, tHome);
            if (s.HomeWalk != null)
                AddWalk(s.HomeWalk, tHome + s.HomeWalk.Total);
            _nextChore = tHome + (s.HomeWalk?.Total ?? 0f) + R(8f, 14f) + Stay;
            // (what had already happened before this client heard of it: skipped)
            foreach (var st in _steps)
                st.Skip = st.Until >= 0f && st.Until <= _t;
        }

        /// <summary>Every take an order needs: at its station, and at the counter.</summary>
        public static string[] TakesFor(string station, string counter) => counter switch
        {
            "pour" or "shake" => new[] { "fetch", counter, "stow" },
            "setleft" => new[] { "pull", counter },
            "set" => new[] { station == "register" ? "low" : "reach", counter },
            _ => new[] { counter },
        };

        /// <summary>The take's clip is installed (and sampled).</summary>
        bool CanTake(string? name) => name != null && _ctl != null && Captured && _sampled.ContainsKey(name);

        /// <summary>Labs and studio checks: walk this way now (deadline: her clock; -1 = its own time).</summary>
        public void LabWalk(WalkSpec w, float until = -1f)
        {
            _steps.Clear();
            _stepStarted = false;
            EndWalk(false);
            AddWalk(w, until);
            if (until < 0f)
                _steps[_steps.Count - 1].Until = -1f;
        }

        void Add(string kind, string arg, float dur, Vector3 pos, Vector3 fwd, float until)
            => _steps.Add(new WorkStep { Kind = kind, Arg = arg, Dur = dur, Pos = pos, Fwd = fwd, Until = until });

        void AddWalk(WalkSpec? w, float until)
        {
            if (w == null || w.Path.Count == 0)
                return;
            _steps.Add(new WorkStep { Kind = "walk", Walk = w, Pos = w.Path[w.Path.Count - 1], Fwd = w.EndFwd, Until = until });
        }

        /// <summary><c>--lilith-chores=3,4,0</c> (test shots): her next chores, in order (0 pour, 1 set out a glass, 2 pull a beer,
        /// 3 wipe the counter, 4 dry or polish a glass), then her own picks again.</summary>
        static readonly Queue<int> ForcedChores = ParseChores();

        static Queue<int> ParseChores()
        {
            var q = new Queue<int>();
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--lilith-chores=", StringComparison.Ordinal))
                    foreach (var p in a.Substring(16).Split(','))
                        if (int.TryParse(p, out int k) && k >= 0 && k <= 4)
                            q.Enqueue(k);
            return q;
        }

        /// <summary>A walk she plans herself (chores): the bar's planner, or straight there.</summary>
        WalkSpec PlanTo(Vector3 to, Vector3 fwd)
        {
            var from = transform.position;
            if (Planner != null)
                return Planner(from, transform.forward, to, fwd);
            to.y = from.y;
            float len = Vector3.Distance(from, to);
            var dir = len > 0.02f ? (to - from) / len : fwd;
            return new WalkSpec
            {
                Path = new List<Vector3> { from, to }, EndFwd = fwd, Len = len,
                TurnIn = (float)B.TurnTime(Vector3.Angle(transform.forward, dir)), Move = (float)B.MoveTime(len), TurnOut = (float)B.TurnTime(Vector3.Angle(dir, fwd)),
            };
        }

        void GoTo(Transform at) => _steps.Add(new WorkStep { Kind = "walk", Pos = at.position, Fwd = at.forward });

        /// <summary>A chore while nobody's ordering (2026-12-20, the owner: every action visibly does something): each with the
        /// real thing in her hand and the world showing it: fetch a bottle from the back bar, pour a glass at the taps (it
        /// stays on the counter) and put the bottle back; take a glass from the rack and set it out by the taps; pull a beer
        /// (it stays on the counter). No wiping: there's no rag in any installed pack.</summary>
        void Chore()
        {
            if (!_pts.TryGetValue("home", out var home))
                return;
            _goals.RemoveAll(g => g.Hold);
            if (Captured)
            {
                Polish();   // (Lilith.Chores.cs)
                return;
            }
            bool him = NewBody && _target != null;   // (somebody at the counter: work she can do facing him, less of it)
            int k = him && RagReady() ? 3 + _rng.Next(2) : _rng.Next(RagReady() ? 5 : 3);   // (with the rag installed, two more: wipe the counter, dry or polish a glass)
            if (ForcedChores.Count > 0 && (ForcedChores.Peek() < 3 || RagReady()))
                k = ForcedChores.Dequeue();   // (--lilith-chores: test shots)
            bool To(string pt)
            {
                if (!_pts.TryGetValue(pt, out var at))
                    return false;
                GoTo(at);
                return true;
            }
            switch (k)
            {
                case 0:
                    if (!To("shelf"))
                        break;
                    Act("pick_bottle", 2.6f, 0.45f, () => Prop("bar/bottle", false));
                    if (To("taps"))
                    {
                        Add("prop", "L:bar/glass", 0f, default, default, -1f);
                        ActPlace("pour", 4.6f, 0.92f, true, "bar/whisky");   // (the glass she poured: she sets it down on the counter)
                    }
                    if (To("shelf"))
                        Act("pick_bottle", 2.2f, 0.55f, () => Prop(null, false));   // (the bottle goes back)
                    break;
                case 1:
                    if (!To("glasses"))
                        break;
                    Act("pick_glass", 2.8f, 0.45f, () => Prop("bar/glass", false));
                    if (To("taps"))
                        ActPlace("pick_glass", 2.4f, 0.55f, false, "bar/glass");   // (set out on the counter by her hand)
                    break;
                case 3:
                    // wipe the counter: the rag off the counter into her right hand, the wipe, the rag back where it was
                    if (!To("wipe"))
                        break;
                    TakeRag();
                    Act("wipe_counter", 9f, 1f, null);
                    PutRag();
                    break;
                case 4:
                    // a glass from the rack, dried or polished with the rag at the counter, then set out
                    if (!To("glasses"))
                        break;
                    Act("pick_glass", 2.8f, 0.45f, () => Prop("bar/glass", true));
                    if (!To("wipe"))
                        break;
                    TakeRag();
                    Act(_rng.Next(2) == 0 ? "dry_glass" : "polish_glass", 9f, 1f, null);
                    PutRag();
                    ActPlace("pick_glass", 2.4f, 0.55f, true, "bar/glass");
                    break;
                default:
                    if (!To("taps"))
                        break;
                    Add("prop", "L:bar/glass", 0f, default, default, -1f);
                    ActPlace("pull_beer", 4.2f, 0.92f, true, "bar/beer");   // (the beer she pulled: set down on the counter)
                    break;
            }
            Add("prop", "", 0f, default, default, -1f);
            GoTo(home);
        }

        /// <summary>An untimed action whose end sets what's in a hand down on the counter in front of her: the hand reaches
        /// from 0.9 s before frac of it, puts it on the spot at frac (it stays there, a model on the counter, exactly where her
        /// hand put it) and lifts off (Lilith.Hands.cs).</summary>
        void ActPlace(string act, float dur, float frac, bool left, string model)
        {
            float lead = Mathf.Min(0.9f, dur * frac * 0.8f);
            Act(act, dur, Mathf.Max(0f, frac - lead / Mathf.Max(dur, 0.01f)), () =>
            {
                var spot = CounterSpot(left);
                SetDown(left, spot, _t, _t + lead, _t + lead + 0.7f, () => Place(left, model, spot));
            });
        }

        // ------------------------------------------------------------------ her rag (2026-12-20; ThirdPartySetup.Bartender.cs)

        /// <summary>The rag where it rests on the counter (a model, this client), and that spot (world, its bottom).</summary>
        GameObject? _ragRest;
        Vector3 _ragSpot;

        /// <summary>The rag lying on the counter by the wipe point (made the first time; false without the rag pack).</summary>
        bool RagReady()
        {
            if (_ragRest != null)
                return true;
            if (!_pts.TryGetValue("wipe", out var w) || transform.parent == null)
                return false;
            _ragSpot = w.position + Flat(w.forward).normalized * 0.42f + Vector3.up * 1.1f + w.right * 0.3f;
            var par = transform.parent;
            var rot = Quaternion.LookRotation(Flat(w.forward), Vector3.up);
            _ragRest = Models.Place(par, "bar/rag", par.InverseTransformPoint(_ragSpot), Quaternion.Inverse(par.rotation) * rot, new Vector3(0f, PropHeight("bar/rag"), 0f), false);
            if (_ragRest != null)
                _ragRest.name = "lilith_rag";
            return _ragRest != null;
        }

        /// <summary>She picks the rag up off the counter: her hand reaches it, at contact it leaves the counter for her hand.</summary>
        void TakeRag()
        {
            Act("pick_up", 1.8f, 0.2f, () => SetDown(false, _ragSpot, _t, _t + 0.7f, _t + 1.3f, () =>
            {
                if (_ragRest != null)
                    _ragRest.SetActive(false);
                Prop("bar/rag", false);
            }));
        }

        /// <summary>She puts the rag back where it lies: her hand lowers it there, at contact it's on the counter again.</summary>
        void PutRag()
        {
            Act("pick_up", 1.8f, 0.2f, () => SetDown(false, _ragSpot, _t, _t + 0.7f, _t + 1.3f, () =>
            {
                Prop(null, false);
                if (_ragRest != null)
                    _ragRest.SetActive(true);
            }));
        }

        /// <summary>Where she sets a thing down on the counter in front of her (world, its bottom on the bar top, 1.1 m).</summary>
        Vector3 CounterSpot(bool left) => transform.position + Flat(transform.forward).normalized * 0.42f + Vector3.up * 1.1f + transform.right * (left ? -0.12f : 0.12f);

        /// <summary>An untimed action with something happening part-way (at frac of it).</summary>
        void Act(string act, float dur, float frac, Action? mid)
            => _steps.Add(new WorkStep { Kind = "act", Arg = act, Dur = dur, Mid = mid, MidAt = frac });

        /// <summary>What she set down on the counter (visual, this client): it stays a while, the oldest go first.</summary>
        readonly List<(GameObject g, float until)> _left = new List<(GameObject, float)>();

        /// <summary>What's in a hand goes onto the counter (at spot, where her hand put it; else in front of her, the bar top
        /// 1.1 m): the held one goes, the counter's model stands there, and her hand is empty.</summary>
        void Place(bool left, string model, Vector3? spot = null)
        {
            Prop(null, left);
            var at = spot ?? CounterSpot(left);
            var par = transform.parent;
            var rot = Quaternion.LookRotation(Flat(transform.forward));
            var g = Models.Place(par!, model, par != null ? par.InverseTransformPoint(at) : at, par != null ? Quaternion.Inverse(par.rotation) * rot : rot,
                new Vector3(0f, PropHeight(model), 0f), false);
            if (g == null)
                return;
            g.name = "left_" + model.Replace('/', '_');
            _left.Add((g, _t + 40f));
            while (_left.Count > 3)
            {
                if (_left[0].g != null)
                    Destroy(_left[0].g);
                _left.RemoveAt(0);
            }
        }

        void TidyCounter()
        {
            for (int i = _left.Count - 1; i >= 0; i--)
                if (_t >= _left[i].until)
                {
                    if (_left[i].g != null)
                        Destroy(_left[i].g);
                    _left.RemoveAt(i);
                }
        }

        /// <summary>Runs the steps: walk (<see cref="Stroll"/>), act (a one-shot at the slow pace), wait, prop (R:/L:model
        /// into a hand, "" both empty). Deadlines (<see cref="WorkStep.Until"/>) pace walks and end actions.</summary>
        void Work(float dt)
        {
            TidyCounter();
            while (_at.Count > 0 && _t >= _at[0].at)
            {
                var a = _at[0].act;
                _at.RemoveAt(0);
                a();
            }
            if (_steps.Count == 0)
            {
                _actPace = false;
                if (_pts.Count > 0 && _t >= _nextChore && _oneShot == "" && !Speaking)
                {
                    _nextChore = _t + (NewBody && _target != null ? (Captured ? R(45f, 80f) : R(28f, 50f)) : R(10f, 20f));
                    if (PinPose == "")
                        Chore();
                }
                return;
            }
            var st = _steps[0];
            if (!_stepStarted && st.Kind == "walk" && st.Walk == null && st.Until < 0f && Speaking)
                return;   // (her own errand: she says what she's saying first. A walk for an order has its time and goes)
            if (!_stepStarted)
            {
                _stepStarted = true;
                _stepEnd = st.Until >= 0f ? st.Until : _t + st.Dur;
                if (st.Skip)
                {
                    if (st.Kind == "walk")
                        Land(st.Pos, st.Fwd);
                    _steps.RemoveAt(0);
                    _stepStarted = false;
                    return;
                }
                _actPace = st.Kind == "act";
                if (st.Kind == "take")
                {
                    st.Before?.Invoke();
                    BeginTake(st.Arg, st.From >= 0f ? st.From : _t, st.Pos, st.Fill);
                    if (st.Until < 0f)
                        _stepEnd = _t + (TakeOf(st.Arg)?.Length ?? 0f);
                }
                else if (st.Kind == "act")
                {
                    float len = st.Until >= 0f ? st.Until - _t : st.Dur;
                    Play(st.Arg, len);
                    if (st.Mid != null)
                        At(_t + len * st.MidAt, st.Mid);
                }
                else if (st.Kind == "prop")
                {
                    if (st.Arg == "")
                    {
                        Prop(null, false);
                        Prop(null, true);
                    }
                    else
                        Prop(st.Arg.Substring(2), st.Arg.StartsWith("L:", StringComparison.Ordinal));
                }
                else if (st.Kind == "walk" && Sidles(st))
                    BeginSidle(st);
                else if (st.Kind == "walk")
                    BeginWalk(st);
            }
            bool done;
            switch (st.Kind)
            {
                case "sidle":
                    done = Sidle();
                    break;
                case "walk":
                    done = Stroll(dt);
                    break;
                case "act":
                    done = st.Until >= 0f ? _t >= st.Until : (_oneShot == "" || _t >= _stepEnd);
                    break;
                case "prop":
                    done = true;
                    break;
                default:
                    done = _t >= _stepEnd;
                    break;
            }
            if (done)
            {
                _actPace = false;
                _steps.RemoveAt(0);
                _stepStarted = false;
            }
        }

        void Land(Vector3 pos, Vector3 fwd)
        {
            pos.y = transform.position.y;
            transform.position = pos;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ one walk

        const string ClipLoop = "Catwalk Walk Forward", ClipStart = "Female Start Walking", ClipStop = "Catwalk Walk Stop";
        /// <summary>The catwalk loop's stride speed at her size (m/s at animation speed 1; Core's measured number until her
        /// own root motion has been seen).</summary>
        float _strideV = (float)(B.ServeWalk / B.WalkPace);
        bool _actPace;

        sealed class WalkRun
        {
            public WalkSpec W = null!;
            public float T0, T1, K, TA, TB, S, Yaw0, Yaw1, Cruise0, Stop0, TC0, V;
            /// <summary>The slip check over whole gait cycles of the loop: ground and stride distance, and the loop's cycle count,
            /// at the last completed cycle and running.</summary>
            public float Ground, Root, GroundAt, RootAt;
            public int Cycle = -1;
            public bool Long, Cruising, Stopping;
            /// <summary>It begins with a captured turn, for so long; how much of the way that takes.</summary>
            public Pivot? Turn;
            public float TurnFor, TurnGone;
            /// <summary>Where in that turn she begins (0..1): her hips may be part of the way round already.</summary>
            public float U0;
            /// <summary>The way she stood when it began, if her hips were elsewhere: the walk is reckoned from her hips, and she's eased into that.</summary>
            public float? Stood;
            /// <summary>When the clip had her hips under her again (her clock; negative: not yet).</summary>
            public float Under = -1f;
            public string Clip = "";
            public float[] Cum = Array.Empty<float>();
        }
        WalkRun? _walk;
        Vector3 _rootDelta;

        /// <summary>Root motion from the Animator (OnAnimatorMove on its GameObject; Lilith moves herself).</summary>
        internal void OnRoot(Vector3 d) => _rootDelta += d;

        void BeginWalk(WorkStep st)
        {
            var w = st.Walk;
            var pos = transform.position;
            if (w == null || w.Path.Count == 0 || Flat(w.Path[0] - pos).magnitude > 0.15f)
            {
                // (an untimed walk, or she isn't where the plan starts: from here, keeping its deadline)
                var to = w != null && w.Path.Count > 0 ? w.Path[w.Path.Count - 1] : st.Pos;
                var fwd = w?.EndFwd ?? st.Fwd;
                w = PlanTo(to, fwd);
            }
            float total = Mathf.Max(0.05f, w.Total);
            float t1 = st.Until >= 0f ? Mathf.Max(_t + 0.2f, st.Until) : _t + total;
            var r = new WalkRun { W = w, T0 = _t, T1 = t1, K = (t1 - _t) / total };
            r.TA = r.T0 + w.TurnIn * r.K;
            r.TB = r.TA + w.Move * r.K;
            if (Captured)   // (her feet are on the move from the first turn of her hips to her last step: Flowing)
                (r.TA, r.TB) = (r.T0 + 0.3f * w.TurnIn * r.K, Mathf.Max(r.T0 + 0.1f, r.T1 - 0.3f * w.TurnOut * r.K - 0.3f));
            r.Yaw0 = transform.eulerAngles.y;
            if (Captured && _grabs != null && Mathf.Abs(HipYaw()) > 12f)
            {   // (from the shelves: she stands one way and her hips face another)
                r.Stood = r.Yaw0;
                r.Yaw0 += HipYaw();
            }
            _grabs = null;
            r.Cum = new float[w.Path.Count];
            for (int i = 1; i < w.Path.Count; i++)
                r.Cum[i] = r.Cum[i - 1] + Flat(w.Path[i] - w.Path[i - 1]).magnitude;
            if (Captured && w.Path.Count > 2)
                Round(r);
            var d0 = w.Path.Count > 1 ? Flat(w.Path[1] - w.Path[0]) : Flat(w.EndFwd);
            r.Yaw1 = d0.sqrMagnitude > 1e-6f ? Mathf.Atan2(d0.x, d0.z) * Mathf.Rad2Deg : r.Yaw0;
            if (Captured && w.Len > 0.7f)
            {
                float round = Mathf.DeltaAngle(r.Yaw0, r.Yaw1);
                Pivot? best = null;
                // (2026-12-22, the owner: "like she swung one leg and turned". Fetching at the shelves leaves her hips half round to the room; she
                // came back square to the shelf in a quarter of a second and then went right round. She goes on from where they are.)
                float hips = r.Stood != null ? 0f : HipYaw(), way = Mathf.Abs(hips) > 30f && Mathf.Abs(round) > 135f ? hips : round;
                if (Mathf.Abs(round) > 115f)
                    foreach (var p in _pivots)
                        if (best == null || Mathf.Sign(p.Turn) == Mathf.Sign(way))
                            best = p;
                if (best != null && (Mathf.Sign(best.Turn) == Mathf.Sign(round) || Mathf.Abs(round) > 150f))
                {
                    r.Turn = best;
                    r.TurnFor = Mathf.Min(best.Len * 0.92f / (float)B.WalkPace, (r.T1 - r.T0) * 0.6f);
                    r.TurnGone = Mathf.Min(best.Gone, w.Len * 0.45f);
                    if (Mathf.Sign(hips) == Mathf.Sign(best.Turn) && Mathf.Abs(hips) > 12f)
                    {
                        while (r.U0 < 0.6f && Mathf.Abs(best.By(r.U0 * best.Len * 0.92f).Yaw) < Mathf.Abs(hips))
                            r.U0 += 0.01f;
                        r.TurnFor *= 1f - r.U0;
                        r.TurnGone *= 1f - Mathf.Clamp01(best.By(r.U0 * best.Len * 0.92f).Along / Mathf.Max(0.01f, best.By(best.Len * 0.92f).Along));
                    }
                    Debug.Log("lilith: turns " + round.ToString("0") + " degrees by " + best.Clip + ", hips at " + hips.ToString("0") + ", from " + r.U0.ToString("0.00") + " of it");
                    r.TA = r.T0;   // (his feet are hers: nothing planted)
                }
            }
            r.Long = B.LongWalk(w.Len) && Mathf.Abs(r.K - 1f) < 0.25f && Has(ClipLoop) && Has(ClipStart) && Has(ClipStop);
            _walk = r;
            _oneShot = "walk";
            _oneShotEnd = float.MaxValue;
            _rootDelta = Vector3.zero;
            SlipNow = 0f;
        }

        /// <summary>How far round her hips are from the way she stands (degrees, + to her right).</summary>
        float HipYaw()
        {
            var a = _anim?.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var b = _anim?.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (a == null || b == null)
                return 0f;
            var f = Vector3.Cross(Flat(b.position - a.position), Vector3.up);
            return f.sqrMagnitude < 1e-8f ? 0f : Vector3.SignedAngle(Flat(transform.forward), f, Vector3.up);
        }

        bool Has(string clip) => _anim != null && _len.ContainsKey(clip);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        Vector3 PointAt(WalkRun r, float s, out Vector3 dir)
        {
            var p = r.W.Path;
            dir = Vector3.forward;
            if (p.Count == 1)
                return p[0];
            for (int i = 1; i < p.Count; i++)
                if (s <= r.Cum[i] || i == p.Count - 1)
                {
                    float seg = Mathf.Max(1e-5f, r.Cum[i] - r.Cum[i - 1]);
                    dir = Flat(p[i] - p[i - 1]).normalized;
                    return Vector3.Lerp(p[i - 1], p[i], Mathf.Clamp01((s - r.Cum[i - 1]) / seg));
                }
            return p[p.Count - 1];
        }

        void Clip(WalkRun r, string clip, float fade)
        {
            if (r.Clip == clip || _anim == null)
                return;
            r.Clip = clip;
            if (_len.ContainsKey(clip))
                _anim.CrossFadeInFixedTime(clip, fade);
        }

        /// <summary>The speed profile of a short (eased) move of length l over d seconds, at time tau: (distance, speed).</summary>
        static (float s, float v) Ease(float l, float d, float tau)
        {
            float rmp = Mathf.Min((float)B.WalkEase, d * 0.5f);
            float vmax = l / Mathf.Max(1e-4f, d - rmp);
            tau = Mathf.Clamp(tau, 0f, d);
            if (tau < rmp)
                return (vmax * tau * tau / (2f * rmp), vmax * tau / rmp);
            if (tau < d - rmp)
                return (vmax * (rmp * 0.5f + tau - rmp), vmax);
            float u = d - tau;
            return (l - vmax * u * u / (2f * rmp), vmax * u / rmp);
        }

        float SlipNow;
        public static bool DebugStride;

        /// <summary>One frame of the walk; true when it's over.</summary>
        bool Stroll(float dt)
        {
            var r = _walk;
            if (r == null)
                return true;
            var w = r.W;
            float baseY = transform.position.y;
            var root = _rootDelta;
            _rootDelta = Vector3.zero;
            if (_t >= r.T1)
            {
                var end = w.Path[w.Path.Count - 1];
                ArriveErr = Flat(end - transform.position).magnitude;
                Land(end, w.EndFwd);
                EndWalk(true);
                return true;
            }
            if (Captured)
            {
                Flowing(r, root, dt);
                return false;
            }
            float yaw = transform.eulerAngles.y;
            float speedNow = 0f;
            if (_t < r.TA)
            {
                // the turn: her pelvis (this yaw) goes after her head and ribs; her feet step last (Lilith.Body.cs)
                float u = (_t - r.T0) / Mathf.Max(1e-4f, r.TA - r.T0), all = Mathf.DeltaAngle(r.Yaw0, r.Yaw1);
                yaw = r.Yaw0 + all * (NewBody ? HipsU(u) : Mathf.SmoothStep(0f, 1f, u));
                _headLead = all * (HeadU(u) - HipsU(u));
                _chestLead = Mathf.Clamp(all * (ChestU(u) - HipsU(u)), -38f, 38f);
            }
            else if (_t < r.TB)
            {
                _headLead = _chestLead = 0f;
                float tau = _t - r.TA, d = r.TB - r.TA;
                float stopAt = (float)(B.StopT * r.K), startFor = (float)(B.StartT * r.K);
                if (r.Long && tau < startFor)
                {
                    // the start clip: moved by its own root motion along the path
                    Clip(r, ClipStart, 0.25f);
                    _anim!.speed = (float)B.WalkPace / r.K;
                    var p0 = PointAt(r, r.S, out var dir0);
                    r.S = Mathf.Min(w.Len, r.S + Mathf.Max(0f, Vector3.Dot(Flat(root), dir0)));
                }
                else if (r.Long && tau >= d - stopAt)
                {
                    Clip(r, ClipStop, 0.3f);
                    _anim!.speed = (float)B.WalkPace / r.K;
                    var p0 = PointAt(r, r.S, out var dir0);
                    if (!r.Stopping)
                    {
                        r.Stopping = true;
                        r.Stop0 = r.S;
                    }
                    // (its root motion, scaled so it ends exactly at the path's end)
                    float left = Mathf.Max(0f, w.Len - r.Stop0);
                    float k = left / (float)B.StopD;
                    r.S = Mathf.Min(w.Len, r.S + Mathf.Max(0f, Vector3.Dot(Flat(root), dir0)) * Mathf.Clamp(k, 0.5f, 1.5f));
                }
                else if (r.Long)
                {
                    // cruising: what's left to the stop clip in the time left, at that stride
                    Clip(r, ClipLoop, 0.3f);
                    float tStop = r.TA + d - stopAt;
                    if (!r.Cruising)
                    {
                        // (one speed for the whole cruise: what's left to the stop clip in the time left)
                        r.Cruising = true;
                        r.Cruise0 = r.S;
                        r.TC0 = _t;
                        r.V = Mathf.Clamp(Mathf.Max(0f, w.Len - (float)B.StopD - r.S) / Mathf.Max(0.05f, tStop - _t), 0.3f * (float)B.ServeWalk, 2.0f * (float)B.ServeWalk);
                    }
                    float v = r.V;
                    r.S = Mathf.Min(w.Len - (float)B.StopD, r.Cruise0 + v * (_t - r.TC0));
                    speedNow = v;
                    Stride(r, v, root, dt);
                }
                else
                {
                    // a short walk: eased in and out on the loop, the stride matched to the speed all the way
                    var (s, v) = Ease(w.Len, d, tau);
                    r.S = s;
                    speedNow = v;
                    if (_anim != null && Has(ClipLoop))
                    {
                        Clip(r, ClipLoop, 0.35f);
                        Stride(r, v, root, dt);
                    }
                }
                // heading: toward a point a little ahead on the path, eased (no snapping at the corners)
                var at = PointAt(r, r.S, out var dir);
                var ahead = PointAt(r, Mathf.Min(w.Len, r.S + 0.35f), out _);
                var look = Flat(ahead - at);
                if (look.sqrMagnitude < 1e-5f)
                    look = dir;
                float want = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-dt * 6f));
                at.y = baseY;
                transform.position = at;
                _ = speedNow;
            }
            else
            {
                // at the end: the last bit of the path, then the turn to face the work, eased
                var end = w.Path[w.Path.Count - 1];
                end.y = baseY;
                transform.position = end;
                if (r.Clip != "" && _anim != null)
                {
                    r.Clip = "";
                    _anim.speed = 1f;
                    _anim.CrossFadeInFixedTime(IdleClip(), 0.5f);
                }
                var f = Flat(w.EndFwd);
                float y1 = f.sqrMagnitude > 1e-6f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : yaw;
                if (r.Yaw0 != -999f)
                {
                    r.Yaw0 = -999f;
                    r.Yaw1 = yaw;
                }
                float u = (_t - r.TB) / Mathf.Max(1e-4f, r.T1 - r.TB), all = Mathf.DeltaAngle(r.Yaw1, y1);
                yaw = r.Yaw1 + all * (NewBody ? HipsU(u) : Mathf.SmoothStep(0f, 1f, u));
                _headLead = all * (HeadU(u) - HipsU(u));
                _chestLead = Mathf.Clamp(all * (ChestU(u) - HipsU(u)), -38f, 38f);
                _yawEnd = y1;
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return false;
        }
        float _yawEnd;

        /// <summary>The corners of her way cut round (the ends stay where they are).</summary>
        static void Round(WalkRun r)
        {
            var p = r.W.Path;
            for (int k = 0; k < 3; k++)
            {
                var q = new List<Vector3> { p[0] };
                for (int i = 0; i < p.Count - 1; i++)
                {
                    if (i > 0) q.Add(Vector3.Lerp(p[i], p[i + 1], 0.25f));
                    if (i < p.Count - 2) q.Add(Vector3.Lerp(p[i], p[i + 1], 0.75f));
                }
                q.Add(p[p.Count - 1]);
                p = q;
            }
            float len = 0f;
            r.Cum = new float[p.Count];
            for (int i = 1; i < p.Count; i++)
                r.Cum[i] = len += Flat(p[i] - p[i - 1]).magnitude;
            r.W = new WalkSpec { Path = p, EndFwd = r.W.EndFwd, Len = len, TurnIn = r.W.TurnIn, Move = r.W.Move, TurnOut = r.W.TurnOut };
        }

        /// <summary>A captured turn right round into a walk: how far round (degrees) and how far along (m, on the way she goes) by each moment.</summary>
        sealed class Pivot
        {
            public string Clip = "";
            public float Len, Turn, Gone;
            public readonly List<(float Yaw, float Along)> At = new List<(float, float)>();
            public (float Yaw, float Along) By(float t)
            {
                float x = Mathf.Clamp(t * 30f, 0f, At.Count - 1.001f);
                int i = (int)x;
                return (Mathf.Lerp(At[i].Yaw, At[i + 1].Yaw, x - i), Mathf.Lerp(At[i].Along, At[i + 1].Along, x - i));
            }
        }
        readonly List<Pivot> _pivots = new List<Pivot>();

        void SampleTurns()
        {
            var at = transform.position;
            var rot = transform.rotation;
            _anim!.applyRootMotion = true;
            foreach (var clip in new[] { "Catwalk Walk Start Backwards 180L", "Catwalk Walk Start Backwards 180R" })
            {
                if (!_len.TryGetValue(clip, out float len))
                    continue;
                var p = new Pivot { Clip = clip, Len = len };
                _anim.speed = 1f;
                _anim.Play(clip, 0, 0f);
                _anim.Update(0f);
                float yaw = 0f;
                var gone = Vector3.zero;
                var way = new List<Vector3>();
                for (float t = 0f; t < len; t += 1f / 30f)
                {
                    p.At.Add((yaw, 0f));
                    way.Add(gone);
                    _anim.Update(1f / 30f);
                    yaw += Mathf.DeltaAngle(0f, _anim.deltaRotation.eulerAngles.y);
                    gone += _anim.deltaPosition;
                }
                p.Turn = yaw;
                var dir = Flat(gone).normalized;
                p.Gone = Flat(gone).magnitude;
                for (int i = 0; i < p.At.Count; i++)
                    p.At[i] = (p.At[i].Yaw, Vector3.Dot(way[i], dir));
                if (Mathf.Abs(p.Turn) > 90f && p.Gone > 0.1f)
                    _pivots.Add(p);
                Debug.Log("lilith: turn " + clip + " " + p.Turn.ToString("0") + " degrees, " + p.Gone.ToString("0.00") + " m in " + len.ToString("0.0") + " s");
            }
            transform.SetPositionAndRotation(at, rot);
            _rootDelta = Vector3.zero;
        }

        /// <summary>A walk with its turns in it (2026-12-21, the owner: "I don't like how she stops and turns"): she's under way before she has
        /// come round, and comes round to what she's going to do in her last steps. Her head goes first, then her shoulders, her hips and her
        /// feet. The same time from one end to the other as the server counts.</summary>
        void Flowing(WalkRun r, Vector3 root, float dt)
        {
            var w = r.W;
            float baseY = transform.position.y, tin = w.TurnIn * r.K, tout = w.TurnOut * r.K;
            float m0 = r.T0 + 0.3f * tin, m1 = r.T1 - 0.3f * tout, d = Mathf.Max(0.05f, m1 - m0), tau = Mathf.Clamp(_t - m0, 0f, d);
            var f = Flat(w.EndFwd);
            float end = f.sqrMagnitude > 1e-6f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : r.Yaw1;
            float going = end, turned = 0f;
            bool pivot = r.Turn != null && _t < r.T0 + r.TurnFor;
            if (w.Len > 0.05f)
            {
                var (s, v) = Ease(w.Len, d, tau);
                if (r.Turn != null)
                {
                    float u = (_t - r.T0) / r.TurnFor, rate = r.Turn.Len * 0.92f * (1f - r.U0) / r.TurnFor;
                    if (u < 1f)
                    {
                        var (yw, along) = r.Turn.By(Mathf.Lerp(r.U0, 1f, u) * r.Turn.Len * 0.92f);
                        float along0 = r.Turn.By(r.U0 * r.Turn.Len * 0.92f).Along;
                        turned = yw / r.Turn.By(r.Turn.Len * 0.92f).Yaw * (r.U0 > 0f ? Ease5((_t - r.T0) / 0.3f) : 1f);   // (as the clip takes her hips over)
                        s = (along - along0) / Mathf.Max(0.01f, r.Turn.By(r.Turn.Len * 0.92f).Along - along0) * r.TurnGone;
                        if (r.Clip != r.Turn.Clip && _anim != null)
                        {
                            r.Clip = r.Turn.Clip;
                            Into(r.Turn.Clip, r.U0 > 0f ? 0.3f : 0.22f, r.U0 * r.Turn.Len * 0.92f, rate);
                        }
                    }
                    else
                    {   // the rest at one pace, slowing at its end
                        float left = w.Len - r.TurnGone, dd = Mathf.Max(0.1f, m1 - r.T0 - r.TurnFor), tt = Mathf.Clamp(_t - r.T0 - r.TurnFor, 0f, dd), slow = Mathf.Min((float)B.WalkEase, dd * 0.5f);
                        float vv = left / (dd - slow * 0.5f);
                        s = r.TurnGone + (tt < dd - slow ? vv * tt : left - vv * (dd - tt) * (dd - tt) / (2f * slow));
                        v = tt < dd - slow ? vv : vv * (dd - tt) / slow;
                    }
                }
                r.S = s;
                var at = PointAt(r, s, out var dir);
                var look = Flat(PointAt(r, Mathf.Min(w.Len, s + 0.25f), out _) - PointAt(r, Mathf.Max(0f, s - 0.1f), out _));
                if (look.sqrMagnitude < 1e-5f)
                    look = dir;
                going = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                at.y = baseY;
                transform.position = at;
                if (_anim != null && Has(ClipLoop) && !pivot)
                {
                    if (_t > m0 - 0.1f && _t < m1 - 0.3f)
                    {
                        Clip(r, ClipLoop, 0.4f);
                        Stride(r, Mathf.Max(v, 0.18f), root, dt);
                    }
                    else if (_t >= m1 - 0.3f && r.Clip != "")
                    {
                        r.Clip = "";
                        r.Yaw1 = transform.eulerAngles.y;
                        _anim.speed = IdlePace;
                        _anim.CrossFadeInFixedTime(IdleClip(), 0.55f);
                    }
                }
            }
            // out of the way she stood, into the way she'll stand
            float a = Mathf.Max(0.3f, tin * 1.15f), b = Mathf.Max(0.3f, tout * 1.25f);
            float u0 = Mathf.Clamp01((_t - r.T0) / a), u1 = Mathf.Clamp01((_t - (r.T1 - b)) / b);
            float in0 = Mathf.DeltaAngle(r.Yaw0, going), yaw = r.Yaw0 + in0 * HipsU(u0);
            float out1 = Mathf.DeltaAngle(yaw, end);
            _headLead = in0 * (HeadU(u0) - HipsU(u0)) + out1 * (HeadU(u1) - HipsU(u1));
            _chestLead = Mathf.Clamp(in0 * (ChestU(u0) - HipsU(u0)) + out1 * (ChestU(u1) - HipsU(u1)), -38f, 38f);
            yaw += out1 * HipsU(u1);
            _yawEnd = end;
            if (r.Turn != null)
            {   // (as the performer turned)
                float all = Mathf.DeltaAngle(r.Yaw0, r.Yaw1);
                if (Mathf.Sign(all) != Mathf.Sign(r.Turn.Turn))
                    all += 360f * Mathf.Sign(r.Turn.Turn);
                yaw = pivot ? r.Yaw0 + all * turned : going;
                _headLead = pivot ? Mathf.Clamp(all * (1f - turned) * 0.35f * Mathf.Clamp01((_t - r.T0) / 0.25f), -45f, 45f) : 0f;
                _chestLead = 0f;
                float o2 = Mathf.DeltaAngle(yaw, end);
                _headLead += o2 * (HeadU(u1) - HipsU(u1));
                _chestLead += Mathf.Clamp(o2 * (ChestU(u1) - HipsU(u1)), -38f, 38f);
                yaw += o2 * HipsU(u1);
            }
            if (r.Stood != null)
            {   // (her hips lead: they go round as planned, however long the walk's clip takes to bring them back under her. 2026-12-22: over a fixed 0.3 s
                // her whole upper body was flung round, and her head was left behind)
                float hip = HipYaw();
                if (r.Under < 0f && Mathf.Abs(hip) < 10f)
                    r.Under = _t;
                yaw -= hip * (r.Under < 0f ? 1f : 1f - Smooth(Mathf.Clamp01((_t - r.Under) / 0.4f)));
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>The loop's animation speed from her ground speed and its stride speed (Core's measured clip average at her
        /// size; refined from whole cycles of her own root motion), so the feet stay put; and the slip check: over whole gait
        /// cycles (the root's speed swings +-15% within a step), the distance she moved against the distance her stride
        /// covered.</summary>
        void Stride(WalkRun r, float v, Vector3 root, float dt)
        {
            if (_anim == null)
                return;
            float sp = _anim.speed;
            float rv = dt > 1e-4f ? Flat(root).magnitude / dt : 0f;
            var info = _anim.GetCurrentAnimatorStateInfo(0);
            bool settled = r.Clip == ClipLoop && info.IsName(ClipLoop) && !_anim.IsInTransition(0);
            if (settled)
            {
                int cyc = Mathf.FloorToInt(info.normalizedTime);
                if (r.Cycle < 0)
                    r.Cycle = cyc;
                else if (cyc != r.Cycle)
                {
                    r.Cycle = cyc;
                    r.GroundAt = r.Ground;
                    r.RootAt = r.Root;
                    if (r.GroundAt > 0.3f)
                    {
                        SlipNow = Mathf.Abs(r.GroundAt - r.RootAt) / r.GroundAt;
                        CruiseV = r.GroundAt;
                        StrideV = r.RootAt;
                    }
                }
                r.Ground += v * dt;
                r.Root += rv * dt;
            }
            if (DebugStride)
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "STRIDE t {0:0.000} settled {1} v {2:0.000} rv {3:0.000} sp {4:0.000} cyc {5} ground {6:0.000} root {7:0.000}", _t, settled, v, rv, sp, r.Cycle, r.Ground, r.Root));
            _anim.speed = Mathf.Clamp(v / Mathf.Max(0.1f, _strideV), 0.02f, 2.5f);
        }

        string IdleClip() => _idle != "" && _len.ContainsKey(_idle) ? _idle : (_len.ContainsKey("Catwalk Idle") ? "Catwalk Idle" : "Breathing Idle");

        void EndWalk(bool counted)
        {
            if (_walk == null)
                return;
            if (counted)
            {
                Walks++;
                SlipMax = Mathf.Max(SlipMax, SlipNow);
                if (Walks <= 40)
                    Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "Lilith: walk {0:0.00} m in {1:0.00} s ({2}), over whole steps: ground {3:0.000} m, stride {4:0.000} m, slip {5:0.0}%, arrived {6:0.000} m off",
                        _walk.W.Len, _walk.T1 - _walk.T0, _walk.Long ? "start+loop+stop" : "eased loop", CruiseV, StrideV, SlipNow * 100f, ArriveErr));
            }
            if (_anim != null)
                _anim.speed = 1f;
            _headLead = _chestLead = 0f;
            _walk = null;
            if (_oneShot == "walk")
            {
                _oneShot = "";
                _oneShotEnd = 0f;
                _nextIdle = _t;
            }
        }

        // ------------------------------------------------------------------ props in her hands

        GameObject? _propR, _propL;
        /// <summary>Each held thing's grip rotation relative to the hand when it was picked up (the hand-led pose).</summary>
        Quaternion _gripR, _gripL;
        string _modelR = "", _modelL = "";

        /// <summary>
        /// A model in her right (or left) hand, fitted to its real size, or none. It hangs from a grip (its "held_" object,
        /// at the palm, 40% up the model) carried by the hand bone; <see cref="Grips"/> keeps the grip upright after the
        /// animation each frame (2026-12-20 PC take 2: the flute came out bowl-down on the carry, where the wrist rolls).
        /// </summary>
        void Prop(string? model, bool left)
        {
            ref GameObject? slot = ref (left ? ref _propL : ref _propR);
            if (slot != null)
            {
                GripDone(left, left ? _modelL : _modelR);   // (the grip check for what it held: Lilith.Grip.cs)
                Destroy(slot);
            }
            slot = null;
            var hand = left ? _handL : _hand;
            var palm = left ? _palmL : _palm;
            if (string.IsNullOrEmpty(model) || hand == null)
                return;
            float h = PropHeight(model!);
            var tmp = new GameObject("prop_tmp").transform;
            var m = model == "lab" ? new GameObject("lab_marker") : model == "card" ? Card(tmp) : Models.Place(tmp, model!, Vector3.zero, Quaternion.identity, new Vector3(0f, h, 0f), false);
            if (m == null)
            {
                Destroy(tmp.gameObject);
                return;
            }
            var at = palm != null ? Vector3.Lerp(hand.position, palm.position, 0.7f) : hand.position;
            var grip = new GameObject("held_" + model!.Replace('/', '_')).transform;
            grip.SetPositionAndRotation(at, transform.rotation);
            grip.SetParent(hand, true);
            m.transform.SetParent(grip, false);
            m.transform.localPosition = new Vector3(0f, -h * GripAt(model!), 0f);   // (held at its grip height: Lilith.Grip.cs)
            m.transform.localRotation = Quaternion.identity;
            Destroy(tmp.gameObject);
            slot = grip.gameObject;
            if (model == "bar/bottle" && FindCork(slot) is Transform cork && cork.TryGetComponent<Renderer>(out var cr))
                cr.sharedMaterial = Mats.Lit(new Color(0.42f, 0.25f, 0.13f), "cork");
            if (left)
            {
                _gripL = grip.localRotation;
                _modelL = model!;
            }
            else
            {
                _gripR = grip.localRotation;
                _modelR = model!;
            }
        }

        /// <summary>A bottle tips with her hand while she pours (the work clip); every other held thing (glasses, cups, cans,
        /// beers, a bottle carried) stays upright.</summary>
        public static bool FollowsHand(string model, string clip) =>
            model == "bar/rag" || model == "bar/shaker"   // (a rag or the shaker goes wherever her hand takes it)
            || ((model == "bar/bottle" || model == "bar/beer_bottle" || model == "lab_bottle") && (clip == "Bartending" || clip.StartsWith("Serve_Pour", StringComparison.Ordinal)));

        /// <summary>How much each grip follows her hand (0: upright exactly; 1: the hand-led pour), eased.</summary>
        float _followR, _followL;

        /// <summary>Where her hand is (world: between the wrist and the knuckles; her position without the rig): shots.</summary>
        public Vector3 HandPos(bool left)
        {
            var hand = left ? _handL : _hand;
            var palm = left ? _palmL : _palm;
            return hand == null ? transform.position + Vector3.up : palm != null ? Vector3.Lerp(hand.position, palm.position, 0.5f) : hand.position;
        }

        /// <summary>How far a held thing leans from upright (degrees; -1 nothing held): the carry check.</summary>
        public float HeldTilt(bool left)
        {
            var g = left ? _propL : _propR;
            return g == null ? -1f : Vector3.Angle(g.transform.up, Vector3.up);
        }

        /// <summary>Labs: an empty grip in a hand ("lab" a glass, "lab_bottle" a bottle; null clears), for the carry check
        /// where no model loads (batch mode).</summary>
        public void LabHold(string? kind, bool left)
        {
            if (kind != null && kind.StartsWith("lab:", StringComparison.Ordinal))
                Prop("lab", left, kind.Substring(4));   // (an empty grip held as that model: its profile, its height)
            else
                Prop(kind == "lab_bottle" ? "lab" : kind, left, kind);
        }

        /// <summary>The drink itself into her right hand: its glass, filled.</summary>
        void Full(string model, string? fill)
        {
            Prop(model, false);
            if (_propR != null && _propR.transform.childCount > 0)
                DrinkFill.Into(_propR.transform.GetChild(0).gameObject, model, fill);
        }

        void Prop(string? model, bool left, string? asKind)
        {
            Prop(model, left);
            if (asKind != null && (left ? _propL : _propR) != null)
            {
                if (left) _modelL = asKind; else _modelR = asKind;
            }
        }

        /// <summary>The scratcher in her hand: the same simple card the bar slides out (it is a code-made prop in the world too).</summary>
        static GameObject? Card(Transform parent)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return null;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localScale = new Vector3(0.13f, 0.01f, 0.19f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = SmuckoDome.Game.World.Mats.Lit(new Color(0.95f, 0.85f, 0.3f), "scratcher");
            return g;
        }

        /// <summary>What's in her hands (labs, shots): the right hand's model name ("" none) and the left's.</summary>
        public string HeldRight => _propR != null ? _propR.name : "";
        public string HeldLeft => _propL != null ? _propL.name : "";

        /// <summary>A held thing's real height (m).</summary>
        public static float PropHeight(string model) => model switch
        {
            "card" => 0.01f,
            "bar/bottle" => 0.3f,
            "bar/beer_bottle" => 0.24f,
            "bar/flute" or "bar/wine" => 0.22f,
            "bar/shot" => 0.07f,
            "bar/whisky" => 0.09f,
            "bar/cocktail" => 0.17f,
            "bar/rag" => 0.03f,
            "bar/shaker" => 0.27f,
            "bar/cup" => 0.085f,
            "bar/mug" => 0.16f,
            _ => 0.15f,
        };
    }

    /// <summary>On her Animator's GameObject: hands the root motion to Lilith (she moves herself along her paths).</summary>
    public sealed class LilithRoot : MonoBehaviour
    {
        public Lilith? Owner;
        Animator? _a;
        void Awake() => _a = GetComponent<Animator>();
        void OnAnimatorMove()
        {
            if (Owner != null && _a != null)
                Owner.OnRoot(_a.deltaPosition);
        }
    }
}
