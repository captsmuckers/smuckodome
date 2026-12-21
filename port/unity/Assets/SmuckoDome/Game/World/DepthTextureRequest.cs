using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Turns the URP depth texture on for the camera that is drawing, only while this object lives (the URP asset keeps
    /// none, so every other mode looks and costs the same), and tells its renderer's material through <see cref="Flag"/>
    /// (on its own copy of the material: 1 while the texture is on, else 0). Floor Is Lava's lava uses it for the bright rim where the
    /// lava meets a wall (game.gd:1443-1448, Shaders/Lava.shader _Rim).
    /// </summary>
    public sealed class DepthTextureRequest : MonoBehaviour
    {
        public string Flag = "_Rim";
        UniversalAdditionalCameraData? _data;
        CameraOverrideOption _was;
        Renderer? _r;
        Material? _own;
        float _set = -1f;

        /// <summary>The camera whose depth texture this has turned on (null = none).</summary>
        public UnityEngine.Camera? On => _data != null ? _data.GetComponent<UnityEngine.Camera>() : null;

        void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            if (_data == null || _data.gameObject != (cam != null ? cam.gameObject : null))
            {
                Restore();
                if (cam != null && cam.GetUniversalAdditionalCameraData() is UniversalAdditionalCameraData d)   // (adds it if the camera has none yet)
                {
                    _data = d;
                    _was = d.requiresDepthOption;
                    d.requiresDepthOption = CameraOverrideOption.On;
                }
            }
            Tell(_data != null ? 1f : 0f);
        }

        void Tell(float v)
        {
            if (v == _set)
                return;
            _r ??= GetComponent<Renderer>();
            if (_r == null)
                return;
            _own ??= _r.material;   // (its own copy: the flag is this renderer's, the shared material stays as it is)
            _own.SetFloat(Flag, v);
            if (v > 0f && _set < 0f)
                Debug.Log("[depth] " + name + ": the depth texture is on for " + On?.name);
            _set = v;
        }

        void OnDestroy()
        {
            if (_own != null)
                Destroy(_own);
        }

        void Restore()
        {
            if (_data != null)
                _data.requiresDepthOption = _was;
            _data = null;
        }

        void OnDisable()
        {
            Restore();
            Tell(0f);
        }
    }
}
