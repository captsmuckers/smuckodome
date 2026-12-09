using System;
using System.Collections.Generic;
using SmuckoDome.Game.Modes;
using UnityEngine;

namespace SmuckoDome.App
{
    /// <summary>
    /// The process entry (scripts/main.gd + scripts/boot.gd): reads the command line (--host / --server / --join /
    /// --port= / --mode= / --lab= / --headless-style flags), sets CultureInfo.DefaultThreadCurrentCulture to
    /// InvariantCulture, creates the platform, the FishNet NetworkManager and the GameSession, and shows the first
    /// screen ("Server"). A dedicated server build (Unity Dedicated Server platform) starts hosting without a window.
    /// Lives on a GameObject in Assets/SmuckoDome/Scenes/Boot.unity (the only scene; everything else is built in code).
    /// Claude, phase 2.
    /// </summary>
    public sealed class AppEntry : MonoBehaviour
    {
        void Awake() => throw new NotImplementedException();
    }

    /// <summary>
    /// Every mode, listed once (scripts/game.gd:29-46 MODES + scripts/registry.gd for games/&lt;id&gt;). Add a line here
    /// when a mode is ported; the parked modes (moving, hottub, hose_down, ready_or_not, duck_duck_goose) are never added.
    /// </summary>
    public sealed class ModeRegistry : IModeRegistry
    {
        /// <summary>id -&gt; component type. Example entry: { "template", typeof(SmuckoDome.Modes.Template.TemplateMode) }.</summary>
        static readonly Dictionary<string, Type> Modes = new Dictionary<string, Type>
        {
            { "template", typeof(SmuckoDome.Modes.Template.TemplateMode) },
        };

        public bool Has(string id) => Modes.ContainsKey(id);
        public ModeBase Create(string id, GameObject host) => (ModeBase)host.AddComponent(Modes[id]);
        public ModeMeta? MetaOf(string id) => throw new NotImplementedException();
        public IReadOnlyList<string> Ids => new List<string>(Modes.Keys);
    }
}
