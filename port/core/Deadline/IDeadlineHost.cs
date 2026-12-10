using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// A player body as the Deadline rules read it (game.gd reads these off the player node: p.peer_id,
    /// global_position, linear_velocity, p.button_mask, p.knocked, p.grab_target, p.vehicle, p.mass, p.pname,
    /// p.mods). The host refreshes the list before each server tick; the rules never keep a body across ticks.
    /// Writes go through <see cref="IDeadlineHost"/> (impulse, knock, respawn, SetVelocity, SetBoost) so they are
    /// recorded in order.
    /// </summary>
    public sealed class DlBody
    {
        public int Pid;
        /// <summary>The player entity id (p.eid).</summary>
        public int Eid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public double Mass = 1.0;
        /// <summary>This tick's input buttons (game.inputs[pid].b).</summary>
        public int Buttons;
        /// <summary>p.button_mask (the body's held mask after the mode's edits).</summary>
        public int ButtonMask;
        /// <summary>The aim / camera direction the client sent (game.inputs[pid].a).</summary>
        public Vector3 Aim;
        /// <summary>The camera origin the client sent (shots by camera ray), or null.</summary>
        public Vector3? Cam;
        public double Knocked;
        /// <summary>p.grab_target != null.</summary>
        public bool Grabbing;
        /// <summary>p.vehicle != null.</summary>
        public bool InVehicle;
        /// <summary>Net.is_bot(pid).</summary>
        public bool IsBot;
        /// <summary>p.eliminated (benched / clocked-out bodies are out of play).</summary>
        public bool Eliminated;
        /// <summary>p.aim_flat: the aim on the floor plane (normalised).</summary>
        public Vector3 AimFlat = new Vector3(0f, 0f, -1f);
        /// <summary>p.slap_cd: the body's own slap cooldown.</summary>
        public double SlapCd;
        /// <summary>p.slap_anim: seconds left of the body's slap swing (player.gd sets 0.25 on a slap); the gamble tick
        /// reads it (a slap on the jammed copier or a radio: &gt; 0.24 = the slap's first tick).</summary>
        public double SlapAnim;
        /// <summary>p.face_aim (set by the ADS tick).</summary>
        public bool FaceAim;
        /// <summary>p.mods["speed"] (aiming's walk speed x; null = none).</summary>
        public double? SpeedMod;
        /// <summary>p.get_meta("grabbers", 0): how many hold this body.</summary>
        public int Grabbers;
        /// <summary>game.inputs[pid].m: the camera-relative move this tick.</summary>
        public Vector2 Move;
    }

    /// <summary>What a physics ray hit (Godot's intersect_ray dictionary): position, normal, and what the collider
    /// was (a RigidBody3D, frozen or not; its entity id, 0 = static level).</summary>
    public sealed record DlRayHit(Vector3 Pos, Vector3 Normal, bool Rigid, bool Frozen, int Eid);

    /// <summary>A prop the rules spawn: game.spawn("prop", pos, data) with the data keys game.gd uses
    /// (name, mass, fragility, parts, model, friction). Parts stay free-form (shape/size/radius/height/colour rows).</summary>
    public sealed class DlPropSpec
    {
        public string Name = "";
        public double Mass;
        public double Fragility;
        public double? Friction;
        public string Model = "";
        /// <summary>One part: {"shape": "box"|"cyl", "size": [x,y,z] | "radius"/"height", "color": [r,g,b,a]}.</summary>
        public List<Dictionary<string, object>> Parts = new List<Dictionary<string, object>>();
    }

    /// <summary>
    /// Everything the Deadline server rules (Core.Deadline.DeadlineRules, card P4-DL-01) ask of the engine, one method
    /// per kind of engine call in game.gd:405-4360. The Unity mode (P4-DL-32) implements it with entities, PhysX and
    /// FishNet messages; the tests implement it with a recorder whose call log matches the exporters' fake host
    /// (tools/port_export/deadline_sim.gd, deadline_play.gd) call for call, in order. Messages to clients are named
    /// after the GDScript RPC they replace. Randomness is NOT here: the rules draw from the GodotGlobalRandom they
    /// are given.
    /// </summary>
    public interface IDeadlineHost
    {
        // ---- the session (Net autoload)
        /// <summary>Net.lab: the running lab ("" in a real match).</summary>
        string Lab { get; }
        /// <summary>Net.dedicated: no local player on this server.</summary>
        bool Dedicated { get; }
        /// <summary>Net.is_peer(pid): a connected person (not a server-side bot).</summary>
        bool IsPeer(int pid);
        /// <summary>Net.is_bot(pid): a bot that has a peer entry.</summary>
        bool IsBot(int pid);
        /// <summary>Net.short_rounds (smoke tests: short breaks, a short shift).</summary>
        bool ShortRounds { get; }
        /// <summary><c>arg in OS.get_cmdline_user_args()</c> (e.g. "--deadline-bot-skill").</summary>
        bool HasArg(string arg);

        // ---- players and entities
        /// <summary>players(): the bodies on the floor, in game order.</summary>
        IReadOnlyList<DlBody> Players();
        /// <summary>game.players_by_peer.get(pid): null when the player has no body.</summary>
        DlBody? Body(int pid);
        /// <summary>pname_of(pid) (also for players with no body).</summary>
        string PNameOf(int pid);
        /// <summary>game.spawn("prop", pos, data): returns the entity id.</summary>
        int SpawnProp(Vector3 pos, DlPropSpec data);
        /// <summary>game.spawn("player", pos, {"peer", "name"}) for a filler / lab bot.</summary>
        void SpawnBot(int pid, Vector3 pos, string name);
        /// <summary>game.entities.has(eid).</summary>
        bool HasEntity(int eid);
        /// <summary>game.despawn(eid).</summary>
        void Despawn(int eid);
        /// <summary>respawn(p, pos) (mode.gd): teleport, zero velocity.</summary>
        void Respawn(int pid, Vector3 pos);
        /// <summary>body.apply_central_impulse(imp) on a player (pid) or a prop (eid; pid = 0).</summary>
        void Impulse(int pid, int eid, Vector3 imp);
        /// <summary>body.apply_central_force(f) on a player (a DRAGGER's pull, a downed crawl).</summary>
        void Force(int pid, Vector3 f);
        /// <summary>p.knock(t).</summary>
        void Knock(int pid, double t);
        /// <summary>p._slap(): the body's own slap (melee press; player.gd keeps its cooldown, p.slap_cd).</summary>
        void Slap(int pid);
        /// <summary>p._release(): let go of what the body is carrying.</summary>
        void Release(int pid);
        /// <summary>p.eliminated = on (benched bodies are hidden and out of play) and p.knocked = 0 when on.</summary>
        void SetEliminated(int pid, bool on);
        /// <summary>p.linear_velocity = v (game.gd:1208 drag of a grabbed / downed body).</summary>
        void SetVelocity(int pid, Vector3 v);
        /// <summary>p.mods["boost"] = k, or erase it when k == 1.0 (game.gd:_speed_fx 1266).</summary>
        void SetBoost(int pid, double k);
        /// <summary>p.button_mask = mask (sprint masked off while aiming).</summary>
        void SetButtonMask(int pid, int mask);
        /// <summary>The prop's position (RigidBody3D global_position), or null if gone.</summary>
        Vector3? PropPos(int eid);

        // ---- the world
        /// <summary>intersect_ray(from, to) on collision layer 1; excludePlayers = rq.exclude = _player_rids().
        /// null = nothing hit.</summary>
        DlRayHit? Ray(Vector3 from, Vector3 to, bool excludePlayers);

        // ---- words, sounds, effects (server -> clients)
        /// <summary>_say / game.announce(text, big).</summary>
        void Announce(string text, bool big);
        /// <summary>_private_say(pid, text) (_c_private).</summary>
        void PrivateSay(int pid, string text);
        /// <summary>_fx_all("_c_sound", [event, pos, size, pitch]).</summary>
        void Sound(string ev, Vector3 pos, double size, double pitch);
        /// <summary>_snd_to(pid, event, vol) (_c_ui to one player).</summary>
        void SndTo(int pid, string ev, double vol);
        /// <summary>_fx_all("_c_sting", [name, pos, vol_db]); pos null = Vector3.INF (flat).</summary>
        void Sting(string name, Vector3? pos, double volDb);
        /// <summary>game.fx(kind, pos, size) (poof, sparks...).</summary>
        void Fx(string kind, Vector3 pos, double size);
        /// <summary>_fx_all("_c_boom", [id, pos, kind]).</summary>
        void Boom(int id, Vector3 pos, string kind);
        /// <summary>_fx_all("_c_spray", [pos, dir, vis]).</summary>
        void Spray(Vector3 pos, Vector3 dir, int vis);
        /// <summary>_fx_all("_c_laser", [from, to]).</summary>
        void Laser(Vector3 from, Vector3 to);
        /// <summary>_fx_all("_c_fax", [id, owner_eid, dir, t]).</summary>
        void Fax(int id, int ownerEid, Vector3 dir, double t);
        /// <summary>_fx_all("_c_nade", [id, pos, vel, kind]).</summary>
        void Nade(int id, Vector3 pos, Vector3 vel, string kind);
        /// <summary>_fx_all("_c_board", [w, k, pid, pay]).</summary>
        void Board(int w, int k, int pid, int pay);
        /// <summary>_c_shot to everyone but the shooter: from, to, vis.</summary>
        void Shot(int pid, Vector3 from, Vector3 to, int vis);
        /// <summary>_c_earn to one player (the +$ pop).</summary>
        void Earn(int pid, int n);
        /// <summary>_c_mark to one player (hitmarker kind, MARK_RANK order).</summary>
        void Mark(int pid, int k);
        /// <summary>_c_refuse(why, mag, fired) to the shooter.</summary>
        void Refuse(int pid, int why, int mag, int fired);
        /// <summary>_c_fired(n, to, vis) to the shooter.</summary>
        void Fired(int pid, int n, Vector3 to, int vis);
        /// <summary>_c_hurt(from) to the hurt player.</summary>
        void Hurt(int pid, Vector3 from);

        // ---- the match
        /// <summary>award(lines, dict, fmt, kind) / note_all: a results line (title already formatted).</summary>
        void Award(int pid, string title, string kind);
        /// <summary>end the match (the shift is over): the round machine's end.</summary>
        void EndMatch();
        /// <summary>grid.set_door(d, open) on the walk grid the crowd uses (the rules own the Grid object; this tells
        /// the engine to open the door's collider / visual too).</summary>
        void DoorOpened(int door);
    }
}
