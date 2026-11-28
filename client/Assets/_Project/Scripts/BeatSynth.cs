using System.Collections.Generic;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>
    /// Procedural synthwave track + SFX generated on the audio thread (no audio files needed).
    /// The audio clock is the master clock: the match simulation and the visual pulse both read it,
    /// so "ON BEAT" in the rules matches exactly what the player hears.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class BeatSynth : MonoBehaviour
    {
        public const float Bpm = 120f;
        public const double BeatSec = 60.0 / Bpm;

        public bool Overdrive, SuddenDeath;
        public float MusicVolume = 0.8f;

        int _sr;
        long _sample;                    // written on audio thread
        double _startDsp;
        readonly object _lock = new object();
        readonly List<Voice> _voices = new List<Voice>();
        System.Random _noise = new System.Random(1);
        static readonly float[] Bass = { 55f, 55f, 65.41f, 49f };
        static readonly float[] Arp = { 440f, 554.37f, 659.25f, 880f };
        double _bassPhase, _arpPhase, _kickPhase;

        enum Wave { Sine, Square, Saw, Triangle, Noise }
        sealed class Voice { public Wave W; public double F0, F1, Phase; public float Dur, T, Vol; }

        void Awake()
        {
            _sr = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0;
            ResetClock();
            src.Play();
        }

        public void ResetClock() { _sample = 0; _startDsp = AudioSettings.dspTime; }

        /// <summary>Seconds since the clock was reset, from the audio DSP clock.</summary>
        public double Time => AudioSettings.dspTime - _startDsp;

        /// <summary>0 right on the beat â†’ 1 just before the next beat.</summary>
        public float BeatPhase => (float)((Time % BeatSec) / BeatSec);

        /// <summary>Strong right after each beat, used for pulsing visuals.</summary>
        public float Pulse { get { float p = 1f - BeatPhase; return p * p * p * p; } }

        public void Sfx(float f0, float dur = 0.15f, float vol = 0.15f, float f1 = 0, int wave = 3)
        {
            lock (_lock) _voices.Add(new Voice { W = (Wave)wave, F0 = f0, F1 = f1 > 0 ? f1 : f0, Dur = dur, Vol = vol });
        }

        public void Chord(Chroma2 c)
        {
            float b = c == Chroma2.Prism ? 523.25f : 392f;
            Sfx(b, .35f, .1f, b * 2, 1); Sfx(b * 1.25f, .35f, .08f, 0, 3); Sfx(b * 1.5f, .45f, .08f, 0, 3);
        }
        public enum Chroma2 { Chroma, Prism }

        void OnAudioFilterRead(float[] data, int channels)
        {
            double dt = 1.0 / _sr;
            int beatLen = (int)(_sr * BeatSec);
            lock (_lock)
            {
                for (int i = 0; i < data.Length; i += channels)
                {
                    long s = _sample++;
                    int beat = (int)(s / beatLen);
                    double tb = (s % beatLen) * dt;              // time since beat
                    double half = BeatSec / 2;
                    float m = 0;

                    // kick: sine with pitch drop
                    double kf = 40 + 110 * System.Math.Exp(-tb * 25);
                    _kickPhase += kf * dt;
                    m += (float)(System.Math.Sin(_kickPhase * 2 * System.Math.PI) * System.Math.Exp(-tb * 9)) * 0.55f;

                    // off-beat hat
                    if (tb > half && tb < half + 0.04)
                        m += (float)(_noise.NextDouble() * 2 - 1) * (float)System.Math.Exp(-(tb - half) * 90) * 0.06f;

                    // sudden death: 16th-note hats for urgency
                    if (SuddenDeath)
                    {
                        double q = tb % (BeatSec / 4);
                        if (q < 0.03) m += (float)(_noise.NextDouble() * 2 - 1) * (float)System.Math.Exp(-q * 120) * 0.05f;
                    }

                    // sawtooth bass, one note per bar
                    double bf = Bass[(beat >> 2) & 3] * (Overdrive ? 2 : 1);
                    _bassPhase = (_bassPhase + bf * dt) % 1.0;
                    m += (float)((_bassPhase * 2 - 1) * System.Math.Exp(-tb * 3)) * 0.09f;

                    // overdrive arpeggio on 16ths
                    if (Overdrive)
                    {
                        int step = (int)(tb / (BeatSec / 4));
                        double ts = tb - step * BeatSec / 4;
                        _arpPhase = (_arpPhase + Arp[(beat * 4 + step) & 3] * dt) % 1.0;
                        m += (float)((1 - 4 * System.Math.Abs(_arpPhase - 0.5)) * System.Math.Exp(-ts * 18)) * 0.07f;
                    }
                    m *= MusicVolume;

                    // SFX voices
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        var vo = _voices[v];
                        float k = vo.T / vo.Dur;
                        double f = vo.F0 * System.Math.Pow(vo.F1 / vo.F0, k);
                        vo.Phase = (vo.Phase + f * dt) % 1.0;
                        float w;
                        switch (vo.W)
                        {
                            case Wave.Sine: w = (float)System.Math.Sin(vo.Phase * 2 * System.Math.PI); break;
                            case Wave.Square: w = vo.Phase < .5 ? 1 : -1; break;
                            case Wave.Saw: w = (float)(vo.Phase * 2 - 1); break;
                            case Wave.Noise: w = (float)(_noise.NextDouble() * 2 - 1); break;
                            default: w = (float)(1 - 4 * System.Math.Abs(vo.Phase - .5)); break;
                        }
                        m += w * vo.Vol * (1 - k) * (1 - k);
                        vo.T += (float)dt;
                        if (vo.T >= vo.Dur) _voices.RemoveAt(v);
                    }

                    m = m / (1 + System.Math.Abs(m)); // soft clip
                    for (int c = 0; c < channels; c++) data[i + c] = m;
                }
            }
        }
    }
}
