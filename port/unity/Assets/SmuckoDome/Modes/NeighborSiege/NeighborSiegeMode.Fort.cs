using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:602-856 (card P4-NS-08): the fort kit and pieces, snapping a piece into the next free slot of the
    /// hut, knocking it loose, a shot's hit on a snapped piece, smashing everything near a point, Use while holding (load
    /// the bucket, snap onto the tower), the hands tick (grabbing a snapped piece pulls it off; dropping a fort piece by
    /// your tower snaps it), the junk and special ammo, their contacts (specials go off) and the bursts.
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        sealed class Kind
        {
            public string Name = "";
            public Vec3? Size;
            public string? Shape;
            public double? Radius, Height;
            public Vec3? Rot;
            public Rgba Color;
            public double Mass;
            public double? Friction;
            public double Bounce;
            public string? Model;
            public bool Shield, Robot, LockTilt;
            public string? Boom;
            public List<object?>? Parts;
        }

        static readonly Dictionary<string, Kind> FortKinds = new Dictionary<string, Kind>
        {
            ["box"] = new Kind { Size = new Vec3(0.9f, 0.9f, 0.9f), Color = new Rgba(0.78f, 0.62f, 0.4f), Mass = 3.0, Model = "furniture/cardboardBoxClosed" },
            ["sandbag"] = new Kind { Size = new Vec3(0.75f, 0.32f, 0.45f), Color = new Rgba(0.72f, 0.62f, 0.42f), Mass = 25.0, Friction = 1.0 },
            ["plank"] = new Kind { Size = new Vec3(2.4f, 0.12f, 0.4f), Color = Wood, Mass = 10.0 },
            ["door"] = new Kind { Size = new Vec3(2.0f, 0.08f, 0.9f), Color = new Rgba(0.9f, 0.9f, 0.85f), Mass = 16.0 },
            ["bin"] = new Kind { Shape = "cyl", Radius = 0.35, Height = 0.9, Color = new Rgba(0.3f, 0.4f, 0.35f), Mass = 8.0, Model = "furniture/trashcan" },
            ["lid"] = new Kind
            {
                Name = "Bin lid", Mass = 2.0, Shield = true,
                Parts = new List<object?>
                {
                    P(("shape", "cyl"), ("radius", 0.42), ("height", 0.05), ("rot", L(90, 0, 0)), ("color", L(0.55, 0.6, 0.58))),
                    P(("size", L(0.22, 0.06, 0.08)), ("offset", L(0, 0, 0.06)), ("color", L(0.3, 0.33, 0.32)), ("nocol", true)),
                },
            },
            ["mattress"] = new Kind { Name = "Bouncy mattress", Size = new Vec3(1.0f, 0.3f, 2.0f), Color = new Rgba(0.9f, 0.9f, 1.0f), Mass = 18.0, Bounce = 0.9, Model = "furniture/bedSingle" },
        };

        static readonly Dictionary<string, Kind> AmmoKinds = new Dictionary<string, Kind>
        {
            ["block"] = new Kind { Size = new Vec3(0.45f, 0.22f, 0.22f), Color = new Rgba(0.6f, 0.6f, 0.62f), Mass = 15.0 },
            ["tire"] = new Kind { Shape = "cyl", Radius = 0.35, Height = 0.25, Rot = new Vec3(90, 0, 0), Color = new Rgba(0.1f, 0.1f, 0.1f), Mass = 9.0, Bounce = 0.5, Model = "car/debris-tire" },
            ["flamingo"] = new Kind
            {
                Mass = 2.0,
                Parts = new List<object?>
                {
                    P(("shape", "cyl"), ("radius", 0.03), ("height", 0.6), ("color", L(0.2, 0.2, 0.2))),
                    P(("size", L(0.35, 0.2, 0.12)), ("offset", L(0, 0.38, 0)), ("color", L(1, 0.4, 0.7))),
                    P(("shape", "cyl"), ("radius", 0.03), ("height", 0.3), ("offset", L(0.15, 0.55, 0)), ("color", L(1, 0.4, 0.7)), ("nocol", true)),
                },
            },
            ["recliner"] = new Kind { Size = new Vec3(0.9f, 0.9f, 0.9f), Color = new Rgba(0.5f, 0.3f, 0.25f), Mass = 30.0, Model = "furniture/loungeChair" },
            ["melon"] = new Kind { Name = "Tar bomb", Shape = "sphere", Radius = 0.26, Color = new Rgba(0.2f, 0.55f, 0.2f), Mass = 6.0, Model = "food/watermelon", Boom = "melon" },
            ["bowling"] = new Kind { Name = "Wrecking ball", Shape = "sphere", Radius = 0.2, Color = new Rgba(0.12f, 0.1f, 0.3f), Mass = 12.0, Boom = "bowling" },
            ["robot"] = new Kind
            {
                Name = "Saw bot", Mass = 6.0, Friction = 0.4, LockTilt = true, Robot = true,
                Parts = new List<object?>
                {
                    P(("size", L(0.4, 0.45, 0.3)), ("offset", L(0, 0.1, 0)), ("color", L(0.75, 0.78, 0.82))),
                    P(("size", L(0.3, 0.22, 0.25)), ("offset", L(0, 0.45, 0)), ("color", L(0.85, 0.85, 0.9))),
                    P(("shape", "cyl"), ("radius", 0.12), ("height", 0.04), ("offset", L(0, 0.15, 0.17)), ("rot", L(90, 0, 0)), ("color", L(0.95, 0.75, 0.2)), ("nocol", true)),
                    P(("size", L(0.08, 0.08, 0.02)), ("offset", L(0.07, 0.48, -0.13)), ("color", L(1, 0.2, 0.2)), ("nocol", true)),
                    P(("size", L(0.08, 0.08, 0.02)), ("offset", L(-0.07, 0.48, -0.13)), ("color", L(1, 0.2, 0.2)), ("nocol", true)),
                },
            },
            ["toilet"] = new Kind { Name = "THE TOILET", Size = new Vec3(0.7f, 0.8f, 0.9f), Color = White, Mass = 30.0, Model = "furniture/toilet", Boom = "toilet" },
        };

        /// <summary>prop.gd spawn data for a kind (parts from its size / shape, as Build.add_parts takes them).</summary>
        static GdDict<string, object?> DataOf(Kind k, out SgData sd)
        {
            var d = new GdDict<string, object?> { ["name"] = k.Name, ["mass"] = k.Mass, ["fragility"] = 0.0 };
            sd = new SgData { Size = k.Size, Shape = k.Shape, Radius = k.Radius, Height = k.Height, Bounce = k.Bounce, Shield = k.Shield };
            if (k.Parts != null)
                d["parts"] = k.Parts;
            else
            {
                var part = new GdDict<string, object?> { ["color"] = L(k.Color) };
                if (k.Shape != null) part["shape"] = k.Shape;
                if (k.Size is Vec3 sz) part["size"] = L(sz);
                if (k.Radius is double r) part["radius"] = r;
                if (k.Height is double h) part["height"] = h;
                if (k.Rot is Vec3 rt) part["rot"] = L(rt);
                d["parts"] = new List<object?> { part };
                if (k.Size is Vec3 sz2) d["size"] = L(sz2);
            }
            if (k.Friction is double fr) d["friction"] = fr;
            if (k.Bounce > 0.0) d["bounce"] = k.Bounce;
            if (k.Model != null) d["model"] = k.Model;
            if (k.LockTilt) d["lock_tilt"] = true;
            foreach (var kinds in new[] { FortKinds, AmmoKinds })   // (what it looks like: SiegeLooks)
                foreach (var kv in kinds)
                    if (ReferenceEquals(kv.Value, k)) d["look"] = kv.Key;
            return d;
        }

        /// <summary>neighbor_siege.gd:602-612 _piece.</summary>
        public EntityBase Piece(int t, string kind, Vec3 pos, bool fromSky = false)
        {
            var k = FortKinds[kind];
            var d = DataOf(k, out var sd);
            if (!k.Shield)
            {
                d["fort"] = true;   // (clients read this from the spawn data: prompts)
                sd.Fort = true;
            }
            var e = (EntityBase)Gs.SpawnAt("prop", pos + (fromSky ? Vec3.UnitY * 5.0f : Vec3.Zero), Quat.Identity, d);
            Pieces[e.Eid] = new SgPiece { Eid = e.Eid, Data = sd, FortTeam = t, ShieldMeta = k.Shield, Pos = e.Position };
            X(e.Eid).Model = k.Model ?? "";
            e.Meta["fort"] = (long)t;
            if (k.Shield)
                e.Meta["shield"] = true;
            return e;
        }

        /// <summary>neighbor_siege.gd:615-623 the fort kit round the tower (a couple of spares further off).</summary>
        static readonly (string Kind, double X, double Z, double Y)[] Kit =
        {
            ("door", 13.9, 2.9, 0.1), ("box", 15.0, 0.6, 0.5), ("door", 17.4, 1.3, 0.1), ("box", 18.4, 0.4, 0.5),
            ("mattress", 18.8, -3.0, 0.2), ("box", 18.4, -5.8, 0.5), ("plank", 15.5, -5.9, 0.15), ("box", 12.8, -5.6, 0.5),
            ("door", 11.6, -3.6, 0.1), ("bin", 12.2, 3.2, 0.5), ("sandbag", 16.2, 3.2, 0.2), ("box", 10.6, -7.0, 0.5),
        };

        void FortKit(int t)
        {
            foreach (var k in Kit)
                Piece(t, k.Kind, R.Yard(t, new Vec2((float)k.X, (float)k.Z), k.Y));
            Piece(t, "lid", R.Yard(t, new Vec2(4.5f, 6.0f), 0.4));
        }

        /// <summary>neighbor_siege.gd:689-714 _snap: into the next free slot of team t's hut.</summary>
        public bool Snap(EntityBase piece, int t, int by = 0)
        {
            int k = R.FreeSlot(S, t);
            if (k < 0)
                return false;
            foreach (var q in Players())
                if (ReferenceEquals(q.GrabTarget, piece))
                {
                    q.Release();
                    q.GrabLock = true;
                }
            Gs.Untape(piece);
            var sp = Pieces[piece.Eid];
            // Teleport first, then freeze STATIC: a kinematic freeze would sweep it into the slot and swat people.
            piece.Freeze = false;
            var (pos, rot) = Xf(R.SlotXf(t, k, sp.Data!));
            piece.Position = pos;
            piece.Rotation = rot;
            piece.Velocity = Vec3.Zero;
            piece.AngularVelocity = Vec3.Zero;
            piece.LastV = Vec3.Zero;
            piece.Freeze = true;
            sp.SlotTeam = t;
            sp.SlotIdx = k;
            sp.Hp = R.PieceHp(sp);
            sp.Pos = pos;
            piece.Meta["grab_frozen"] = true;   // (people can still grab it: that pulls it off, _hands_tick)
            S.Slots[t][k] = sp;
            Game.Fx("tape", piece.Position, 1.0);
            if (by != 0)
                S.Snaps[by] = S.Snaps.Get(by, 0) + 1;
            return true;
        }

        /// <summary>neighbor_siege.gd:721-734 _unslot: knock a snapped piece loose (push = its new velocity).</summary>
        public void Unslot(EntityBase piece, Vec3 push = default)
        {
            if (!Pieces.TryGetValue(piece.Eid, out var sp) || !sp.HasSlot)
                return;
            S.Slots[sp.SlotTeam][sp.SlotIdx] = null;
            sp.SlotTeam = -1;
            sp.SlotIdx = -1;
            UnslotBody(piece, push);
        }

        /// <summary>_unslot's physical part (Core's "unslot" call has already cleared the slot).</summary>
        void UnslotBody(EntityBase piece, Vec3 push)
        {
            if (Pieces.TryGetValue(piece.Eid, out var sp))
                sp.Hp = 0;
            piece.Meta.Remove("grab_frozen");
            piece.Freeze = false;
            piece.Velocity = push.Length() > 9.0f ? Vec3.Normalize(push) * 9.0f : push;
            var g = Game.Rng;
            piece.AngularVelocity = new Vec3((float)g.RandfRange(-3, 3), (float)g.RandfRange(-3, 3), (float)g.RandfRange(-3, 3));
            piece.LastV = piece.Velocity;
            Game.Fx("poof", piece.Position, 0.6);
        }

        /// <summary>neighbor_siege.gd:739-749 _hit_piece: the first hit rattles it, the second knocks it loose (the
        /// mattress takes three).</summary>
        void HitPiece(EntityBase piece, Vec3 v, int by)
        {
            var sp = Pieces[piece.Eid];
            if (sp.Hp > 1)
            {
                sp.Hp -= 1;
                Game.Fx("poof", piece.Position, 0.4);
                if ((sp.Data?.Bounce ?? 0.0) > 0.5)
                    Game.Announce("BOING! The mattress roof held");
                return;
            }
            Unslot(piece, v * 0.35f + Vec3.UnitY * 2.0f);
            if (by != 0 && Teams.Get(by, -1) != (sp.FortTeam ?? -1))
                S.Wrecks[by] = S.Wrecks.Get(by, 0) + 1;
        }

        /// <summary>neighbor_siege.gd:753-767 _smash: knock loose every snapped piece within r of pos. Returns how many.</summary>
        int Smash(Vec3 pos, double r, double push, int by)
        {
            int n = 0;
            for (int t = 0; t < 2; t++)
                for (int k = 0; k < R.Slots.Length; k++)
                {
                    var s = S.Slots[t][k];
                    if (s == null || !s.HasSlot || !(EntOf(s.Eid) is EntityBase se))
                        continue;
                    var away = se.Position - pos;
                    if (away.Length() > r)
                        continue;
                    away.Y = 0f;
                    s.Hp = 0;
                    HitPiece(se, (away.Length() > 0.05f ? Vec3.Normalize(away) : Vec3.Zero) * (float)(push / 0.35), by);
                    n++;
                }
            return n;
        }

        /// <summary>neighbor_siege.gd:771-793 on_use_held: near your bucket, load it; near your tower, snap it on.</summary>
        public override bool OnUseHeld(IPlayer ip, IEntity iheld)
        {
            if (!(iheld is EntityBase held) || !held.Valid)
                return true;
            int t = TeamOf(ip.PeerId);
            var bucket = R.RestBucket(t, R.Yaw(S, t));
            var sp = Pieces.TryGetValue(held.Eid, out var s0) ? s0 : null;
            if (R.Near2(ip.Position, bucket, 2.6) && !(sp?.HasSlot ?? false))
            {
                if (held is PlayerBody)
                {
                    Game.Announce("No AIR MAIL: people stay on their own side of the wall");
                    return true;
                }
                foreach (var q in Players())
                    if (ReferenceEquals(q.GrabTarget, held))
                    {
                        q.Release();
                        q.GrabLock = true;
                    }
                Gs.Untape(held);
                if (held is PropBody hp)
                    ResetProp(hp, bucket + new Vec3(0, 0.55f, 0));
                Game.Fx("poof", bucket + Vec3.UnitY * 0.5f, 0.5);
                return true;
            }
            if (sp != null && sp.FortTeam != null && !sp.ShieldMeta)
            {
                if (R.AtTower(S, t, ip.Position) && !Snap(held, t, ip.PeerId))
                    Game.Announce("Your bunker is finished. Keep that one for repairs");
            }
            return true;   // no free taping in this mode
        }

        /// <summary>neighbor_siege.gd:797-813 _hands_tick.</summary>
        void HandsTick()
        {
            foreach (var p in Players())
            {
                var cur = p.GrabTarget is EntityBase ce && ce.Valid ? ce : null;
                int prevEid = _heldPrev.TryGetValue(p.PeerId, out var pe) ? pe : 0;
                _heldPrev[p.PeerId] = cur?.Eid ?? 0;
                if (cur != null && Pieces.TryGetValue(cur.Eid, out var cs) && cs.HasSlot)
                {
                    int ft = cs.FortTeam ?? -1;
                    Unslot(cur);
                    if (ft >= 0 && ft != TeamOf(p.PeerId))
                    {
                        Rips[p.PeerId] = Rips.Get(p.PeerId, 0) + 1;
                        Game.Announce(GdFormat.F("%s is ripping up the %s fort!", p.PName, TeamNames[ft]));
                    }
                }
                if (prevEid != 0 && prevEid != (cur?.Eid ?? 0) && EntOf(prevEid) is EntityBase prev && Pieces.TryGetValue(prevEid, out var ps)
                    && ps.FortTeam != null && !ps.ShieldMeta && !ps.HasSlot && !prev.Freeze)
                {
                    int t = TeamOf(p.PeerId);
                    if (R.AtTower(S, t, prev.Position, 2.2))
                        Snap(prev, t, p.PeerId);
                }
                if (cur != null && Pieces.ContainsKey(cur.Eid))
                    X(cur.Eid).WasHeld = true;
            }
        }

        /// <summary>neighbor_siege.gd:837-854 _ammo: junk at the pile behind the catapult (or at), a special's contacts on.</summary>
        public EntityBase Ammo(int t, string kind, bool fromSky = false, Vec3? at = null)
        {
            var k = AmmoKinds[kind];
            var d = DataOf(k, out var sd);
            d["ammo"] = true;   // (clients read this from the spawn data: prompts)
            sd.Ammo = true;
            Vec3 pos;
            if (at is Vec3 a)
                pos = a;
            else
            {
                double ox = (Game.Rng.Randi() % 2) * 0.9;
                double oz = Game.Rng.RandfRange(-2.4, 2.4);
                pos = R.Yard(t, new Vec2((float)(R.PivotX + R.ArmBucket + 1.6 + ox), (float)oz), 0.4);
            }
            if (fromSky)
                pos.Y += 6.0f;
            var e = (EntityBase)Gs.SpawnAt("prop", pos, Quat.Identity, d);
            Pieces[e.Eid] = new SgPiece { Eid = e.Eid, Data = sd, AmmoTeam = t, Boom = k.Boom != null, Pos = e.Position };
            X(e.Eid).Model = k.Model ?? "";
            e.Meta["ammo"] = (long)t;
            if (k.Robot)
                X(e.Eid).Robot = 0.0;   // (seconds marched so far)
            if (k.Boom != null)
            {
                e.Meta["boom"] = k.Boom;
                if (e is PropBody pb)
                    pb.Contact += AmmoContact;
            }
            return e;
        }

        /// <summary>neighbor_siege.gd:857-886 _ammo_contact: a special goes off when it hits something after a launch or a
        /// throw.</summary>
        void AmmoContact(PropBody p, EntityBase? body)
        {
            if (IsDead(p.Eid) || !p.Meta.TryGetValue("boom", out var bk))
                return;
            var x = X(p.Eid);
            bool live = x.Live != null;
            bool thrown = x.WasHeld && Grabbers(p) == 0;
            if (!live && !thrown)
                return;
            if (p.LastV.Length() < 4.0f)
                return;
            if (body is KinematicBody)
                return;
            if (body != null && Ext.TryGetValue(body.Eid, out var bx) && bx.Live != null && bx.Live == x.Live)
                return;   // its shot-mates in the air
            int by = LastToucher(p);
            string kind = (string)bk!;
            if (kind == "bowling")
            {
                if (body != null && (body is PropBody) && !(body is PlayerBody))
                {
                    if (Smash(p.Position, 1.0, 6.0, by) > 0)
                        Game.Announce("STRIKE! The wrecking ball went through the fort");
                    if (!body.Freeze)
                        body.ApplyCentralImpulse(p.LastV * p.Mass * 1.5f);
                    Game.Fx("poof", p.Position, 0.8);
                }
                return;
            }
            Burst(kind, p.Position, by);
            if (kind == "toilet")
            {
                x.Live = null;
                p.Meta.Remove("boom");
                if (Pieces.TryGetValue(p.Eid, out var tsp)) tsp.Boom = false;
                return;
            }
            x.Dead = true;
            Gs.Despawn(p.Eid);
        }

        /// <summary>neighbor_siege.gd:889-932 _burst.</summary>
        void Burst(string kind, Vec3 pos, int by)
        {
            double radius = 1.6, push = 5.0, knockT = 1.6;
            switch (kind)
            {
                case "melon":
                    Game.Fx("splat", pos, 1.8);
                    break;
                case "toilet":
                    radius = 4.5;
                    push = 10.0;
                    knockT = 2.2;
                    Smash(pos, 4.0, 7.0, by);
                    for (int tt = 0; tt < 2; tt++)
                        if (R.Near2(pos, R.TowerPos(tt), 4.0) && Teams.Get(by, 1 - tt) != tt)
                        {
                            int ttc = tt;
                            Rules(() => R.Damage(S, Scoring, ttc, R.ToiletDmg, by));
                        }
                    Game.Fx("boom", pos, 2.2);
                    Game.Fx("splash", pos, 3.5);
                    Game.Announce("THE TOILET HAS LANDED", true);
                    break;
            }
            var seen = new HashSet<int>();
            var knocked = new List<string>();
            foreach (var h in Gs.Physics.Capsule(pos, (float)radius, (float)(radius * 2.0), 0xFFFFFFFFu, null, 48))
            {
                if (!h.IsRigid || !(h.Entity is EntityBase b) || !b.Valid || seen.Contains(b.Eid) || b.Freeze)
                    continue;
                seen.Add(b.Eid);
                var away = b.Position - pos;
                away.Y = 0f;
                var outv = (away.Length() > 0.05f ? Vec3.Normalize(away) : Vec3.Zero) * (float)push + Vec3.UnitY * (float)(push * 0.5);
                if (b is PlayerBody pl)
                {
                    if (pl.Vehicle != null || Shielded(pl))
                        continue;
                    pl.Knock(knockT);
                    pl.ApplyCentralImpulse(outv * pl.Mass);
                    knocked.Add(pl.PName);
                }
                else
                {
                    b.ApplyCentralImpulse(outv * Math.Min(b.Mass, 40f) * 0.6f);
                    if (by != 0)
                        b.Meta["last_toucher"] = (long)by;
                }
            }
            if (knocked.Count >= 2 && kind != "toilet")
                Game.Announce(GdFormat.F("SPLAT! The %s took out %d people!", kind == "melon" ? "tar bomb" : kind, (long)knocked.Count));
        }

        /// <summary>neighbor_siege.gd:936-937 _shielded: holding a trash-can lid.</summary>
        bool Shielded(PlayerBody p) => p.GrabTarget is EntityBase g && g.Valid && Pieces.TryGetValue(g.Eid, out var gs) && gs.ShieldMeta;
    }
}
