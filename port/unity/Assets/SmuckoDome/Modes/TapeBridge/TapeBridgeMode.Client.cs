using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.TapeBridge;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.TapeBridge.BridgeRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TapeBridge
{
    /// <summary>
    /// P4-TB-07, tape_bridge.gd:535-646 the client side: the snap ghost of your own held piece (the same Plan the server
    /// uses, from your body and aim; green = spans two supports, yellow = one end) with its two tape marks, the grill /
    /// cooler ids a client finds by name, and prompt_for. TODO-L2: the wall's client sounds (_wall_sounds 550-570: the
    /// sound system is not ported); ClientFrame is not called by GameSession yet (no client mode frame hook), so the
    /// ghost shows once that lands.
    /// </summary>
    public sealed partial class TapeBridgeMode
    {
        TbPlan? _localPlan;
        GameObject? _ghost;
        readonly GameObject?[] _tapeMarks = new GameObject?[2];

        /// <summary>:535-547 _process: this peer's plan for its own held loose piece, then the ghost.</summary>
        public override void ClientFrame(double dt)
        {
            if (Game == null || Game.Roster.Dedicated)
                return;
            Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me);
            var t = HeldOf(me);
            _localPlan = null;
            if (me != null && t != null && SpanOf(t) != null && St(t) == 0)
            {
                var aim = Game.Rig != null ? Game.Rig.Aim() : ((PlayerBody)me).AimFlat;
                _localPlan = PlanFor(((EntityBase)me).DrawnPosition, aim, t);
            }
            ShowGhost(t);
        }

        /// <summary>:587-619 _show_ghost.</summary>
        void ShowGhost(PropBody? t)
        {
            if (!Build.Draws)
                return;
            if (_ghost == null)
            {
                _ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(_ghost.GetComponent<Collider>());
                _ghost.transform.SetParent(transform, false);
                for (int i = 0; i < 2; i++)
                {
                    var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(m.GetComponent<Collider>());
                    m.transform.SetParent(transform, false);
                    m.transform.localScale = new Vector3(0.3f, 0.05f, 0.55f);
                    m.GetComponent<Renderer>().material.color = new Color(0.85f, 0.85f, 0.88f);
                    _tapeMarks[i] = m;
                }
            }
            bool on = _localPlan != null && t != null;
            _ghost.SetActive(on);
            foreach (var m in _tapeMarks)
                m!.SetActive(false);
            if (!on)
                return;
            var pl = _localPlan!;
            var rot = PlanRot(pl).ToUnity();
            _ghost.transform.position = pl.Origin.ToUnity();
            _ghost.transform.rotation = rot;
            _ghost.transform.localScale = (SpanOf(t)!.Value + new Vec3(0.02f, 0.02f, 0.02f)).ToUnitySize();
            _ghost.GetComponent<Renderer>().material.color = pl.Solid ? new Color(0.3f, 1.0f, 0.45f, 0.42f) : new Color(1.0f, 0.8f, 0.15f, 0.42f);
            var ends = new[] { pl.A, pl.B };
            for (int i = 0; i < 2; i++)
            {
                if (ends[i] == null)
                    continue;
                _tapeMarks[i]!.SetActive(true);
                _tapeMarks[i]!.transform.rotation = rot;
                _tapeMarks[i]!.transform.position = (ends[i]!.P + pl.Y * 0.15f).ToUnity();
            }
        }

        /// <summary>:573-582 _bbq_id: the grill / cooler eid (a client finds it by name once).</summary>
        int BbqId(int[] ids, string what, int t)
        {
            if (ids[t] < 0 || !Game.Entities.ContainsKey(ids[t]))
            {
                string tn = TeamNameOf(t);
                string want = tn.Substring(0, 1) + tn.Substring(1).ToLowerInvariant() + " " + what;
                foreach (var kv in Game.Entities)
                    if (kv.Value is PropBody p && p.Valid && p.PName == want)
                    {
                        ids[t] = kv.Key;
                        break;
                    }
            }
            return ids[t];
        }

        /// <summary>_in_zone on any peer.</summary>
        bool InZoneAny(int id, int t)
        {
            if (!Game.Entities.TryGetValue(id, out var e))
                return false;
            var d = e.Position - R.Zone(t);
            return System.Math.Abs(d.X) < R.ZoneHalf.X && System.Math.Abs(d.Z) < R.ZoneHalf.Z && e.Position.Y > -0.5f;
        }

        /// <summary>:622-646 prompt_for.</summary>
        public override string PromptFor(IPlayer p)
        {
            var t = HeldOf(p);
            int team = p is PlayerBody pb ? pb.Team : -1;
            if (t == null)
            {
                if (team < 0)
                    return "";
                if (R.SideOf(p.Position) != team)
                    return "WRONG SIDE";
                if (p.Position.Z < -R.Canal - 0.3)
                {
                    if (!InZoneAny(BbqId(S.Grills, "grill", team), team) || !InZoneAny(BbqId(S.Coolers, "cooler", team), team))
                        return "need GRILL + COOLER";
                    return "wait for team";
                }
                return "";
            }
            if (SpanOf(t) == null)
            {
                if (t.Eid == BbqId(S.Grills, "grill", 0) || t.Eid == BbqId(S.Grills, "grill", 1)
                    || t.Eid == BbqId(S.Coolers, "cooler", 0) || t.Eid == BbqId(S.Coolers, "cooler", 1))
                    return "carry to BBQ";
                return "";
            }
            int st = St(t);
            if (st > 0)
                return (st == 1 + team ? "{use} rip tape (YOURS)" : "{use} rip tape") + "    {slap} chuck";
            if (_localPlan == null)
                return "";
            return _localPlan.Solid ? "{use} tape (solid)" : "{use} tape (one end)";
        }
    }
}
