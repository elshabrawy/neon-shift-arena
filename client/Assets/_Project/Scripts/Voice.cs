using System.Collections.Generic;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>Announcer: plays Resources/Voice/{en|ar}/{key}.wav in the current language, rate-limited.</summary>
    public sealed class Voice : MonoBehaviour
    {
        AudioSource _src;
        readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();
        float _busyUntil;

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false; _src.spatialBlend = 0; _src.volume = 1f;
        }

        /// <summary>priority: true interrupts whatever is playing.</summary>
        public void Say(string key, bool priority = false)
        {
            if (!Settings.Voice) return;
            if (!priority && Time.unscaledTime < _busyUntil) return;
            string path = $"Voice/{Loc.Code}/{key}";
            if (!_cache.TryGetValue(path, out var clip)) _cache[path] = clip = Resources.Load<AudioClip>(path);
            if (clip == null) return;
            _src.Stop(); _src.clip = clip; _src.Play();
            _busyUntil = Time.unscaledTime + clip.length * .85f;
        }
    }
}
