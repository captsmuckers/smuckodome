using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Import pass 2 (2026-12-20): a coworker drawn as a real zombie (Assets/ThirdParty/Resources/Models/deadline/zombie_N,
    /// Editor/ThirdPartySetup.Pass2.cs) when the pack is installed; the capsule and head otherwise. Visual only: where it
    /// stands and what it does come from the crowd packet (the server's state), its colliders are the server's maths.
    /// Each zombie picks its model and its clip variants from its id, so a crowd doesn't move in step: walkers walk, the
    /// fast ones run, at the boards they tear, in reach they swing, grabbing they bite, staggered they flinch, legless they
    /// crawl, and a killed one plays a death and lies a few seconds before it goes.
    /// </summary>
    public sealed class ZedLook : MonoBehaviour
    {
        const string Dir = "deadline/zombie_";
        static int _models = -1;
        static readonly Dictionary<string, int> _variants = new Dictionary<string, int>();
        /// <summary>The height of a scale-1 coworker (the capsule's 1.5 m and the head above it).</summary>
        public const float Height = 1.75f;
        /// <summary>Faster than this (m/s) a walker runs.</summary>
        public const double RunAt = 2.6;

        Animator _a = null!;
        int _seed;
        string _group = "";
        double _hp = 1.0;
        float _hitUntil;
        bool _dead;

        /// <summary>(labs, shots) zombies drawn with a model / deaths played.</summary>
        public static int Made, Deaths;

        /// <summary>How many zombie models are installed (0: draw the capsules).</summary>
        public static int Models
        {
            get
            {
                if (_models < 0)
                {
                    _models = 0;
                    while (_models < 8 && SmuckoDome.Game.World.Models.Load(Dir + _models) != null)
                        _models++;
                }
                return _models;
            }
        }

        /// <summary>A zombie under parent for coworker id of kind k at its scale, or null (no pack, nothing draws).</summary>
        public static GameObject? Make(Transform parent, int id, int k, float scale)
        {
            int n = Models;
            if (n == 0)
                return null;
            // the CEO (the boss) is always the realistic one, a head taller than the rest at its scale
            int pick = k == (int)ZKind.Ceo ? 0 : (int)((uint)(id * 2654435761u) >> 8) % n;
            var go = new GameObject("Zed" + id);
            go.transform.SetParent(parent, false);
            var holder = SmuckoDome.Game.World.Models.Place(go.transform, Dir + pick, Vector3.zero, Quaternion.identity, new Vector3(0, Height * scale, 0), false);
            if (holder == null)
            {
                Destroy(go);
                return null;
            }
            var an = holder.GetComponentInChildren<Animator>();
            if (an == null || an.runtimeAnimatorController == null)
                return go;
            var z = go.AddComponent<ZedLook>();
            z._a = an;
            z._seed = id;
            an.speed = 0.9f + 0.2f * ((id * 37) % 11) / 10f;
            Made++;
            z.Play("idle", true);
            return go;
        }

        int Variants(string group)
        {
            if (_variants.TryGetValue(group, out int n))
                return n;
            n = 0;
            while (n < 12 && _a.HasState(0, Animator.StringToHash(group + n)))
                n++;
            return _variants[group] = n;
        }

        /// <summary>Starts a variant of group (this zombie's own pick, or the next one for a repeat). False when the group
        /// has no clips.</summary>
        bool Play(string group, bool fresh, int bump = 0)
        {
            int n = Variants(group);
            if (n == 0)
                return false;
            int v = (int)((uint)(_seed * 40503 + bump * 7919) % (uint)n);
            _a.CrossFadeInFixedTime(group + v, fresh ? 0.25f : 0.15f, 0, fresh ? (float)((_seed % 7) * 0.13) : 0f);
            _group = group;
            return true;
        }

        int _repeat;

        /// <summary>Every frame from the crowd's state: st (CrowdSim.S*), legless, sitting, speed (m/s), health 0..1.</summary>
        public void Drive(int st, bool legless, bool chair, double spd, double hp)
        {
            if (_dead || _a == null)
                return;
            if (hp < _hp - 0.02 && Time.time >= _hitUntil && !legless && st != CrowdSim.SGrab && st != CrowdSim.SEat)
            {
                _hitUntil = Time.time + 0.45f;
                if (Play("hit", false, _repeat++))
                    return;
            }
            _hp = hp;
            if (Time.time < _hitUntil)
                return;
            string want = legless || st == CrowdSim.SCrawl || st == CrowdSim.SClimb ? "crawl"
                : chair ? "idle"
                : st switch
                {
                    CrowdSim.SOut => _seed % 5 == 0 ? "scream" : "idle",
                    CrowdSim.STear => "tear",
                    CrowdSim.SAttack or CrowdSim.SSwipe => "attack",
                    CrowdSim.SGrab or CrowdSim.SEat => "bite",
                    CrowdSim.SStagger => "hit",
                    CrowdSim.SCharge => "run",
                    CrowdSim.SDrop => "rise",
                    _ => spd > RunAt ? "run" : spd < 0.05 ? "idle" : "walk",
                };
            if (want == "scream" && Variants("scream") == 0)
                want = "idle";
            if (want != _group)
            {
                if (!Play(want, false) && want != "walk")
                    Play(spd > RunAt ? "run" : "walk", false);
            }
            else if (want is "attack" or "tear" or "bite" or "scream" or "hit")
            {
                // one-shots repeat (another variant each time) while the state holds
                var info = _a.GetCurrentAnimatorStateInfo(0);
                if (!_a.IsInTransition(0) && info.normalizedTime >= 0.97f)
                    Play(want, false, ++_repeat);
            }
            // walkers' feet roughly match their pace (the clips are ~1 m/s walks and ~3.5 m/s runs)
            if (_group == "walk")
                _a.speed = Mathf.Clamp((float)spd / 1.0f, 0.7f, 1.6f);
            else if (_group == "run")
                _a.speed = Mathf.Clamp((float)spd / 3.5f, 0.8f, 1.4f);
            else
                _a.speed = 1f;
        }

        /// <summary>Killed: the death clip where it stands (pushYaw: Godot's atan2(push.x, push.z), the packet's angle), then it sinks and goes. Returns
        /// false when there is no death clip (destroy it now).</summary>
        public bool Die(double pushYaw, bool pushed)
        {
            if (_dead || _a == null || Variants("death") == 0)
                return false;
            _dead = true;
            Deaths++;
            _a.speed = 1f;
            Play("death", false, _seed);
            if (pushed)
                transform.rotation = Quaternion.Euler(0f, (float)(-pushYaw * 180.0 / Math.PI), 0f);   // (facing back at the shot: it falls along the push)
            StartCoroutine(Sink());
            return true;
        }

        System.Collections.IEnumerator Sink()
        {
            yield return new WaitForSeconds(4.5f);
            float t = 0f;
            var p = transform.position;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                transform.position = p + Vector3.down * (t * 0.6f);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
