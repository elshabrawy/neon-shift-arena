using NeonShift.Core;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>27 neon cubes fly in from space and lock into a 3×3×3 cube, then a frame + ring snap around it.</summary>
    public sealed class SplashCube : MonoBehaviour
    {
        public const float AssembleTime = 2.6f;
        public float T { get; private set; }
        public bool Assembled => T >= AssembleTime;
        public BeatSynth Synth;

        struct Piece { public Transform Tr; public Vector3 From, To; public Quaternion Rot; public float Delay; }
        Piece[] _pieces;
        Transform _shell, _ring, _spin;

        void Awake()
        {
            _spin = new GameObject("Spin").transform; _spin.SetParent(transform, false);
            Chroma[] palette = { Chroma.Red, Chroma.Green, Chroma.Blue, Chroma.Yellow, Chroma.Magenta, Chroma.Cyan, Chroma.Prism };
            var rnd = new System.Random(2026);
            _pieces = new Piece[27];
            int i = 0;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                var go = Neon.Block(palette[rnd.Next(palette.Length)], _spin);
                var dir = new Vector3((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f).normalized;
                _pieces[i++] = new Piece
                {
                    Tr = go.transform, From = dir * (14f + (float)rnd.NextDouble() * 8f), To = new Vector3(x, y, z) * 1.02f,
                    Rot = Quaternion.Euler(rnd.Next(360), rnd.Next(360), rnd.Next(360)), Delay = (float)rnd.NextDouble() * .9f,
                };
            }
            _shell = Neon.MeshObject("Shell", Neon.EdgeCube(3.4f), Neon.Unlit(Neon.Cyan * 3f), _spin).transform;
            _shell.localScale = Vector3.zero;
            _ring = Neon.MeshObject("Ring", RingMesh(3.4f, 96), Neon.Unlit(Neon.Magenta * 3f), transform).transform;
            Restart();
        }

        public void Restart() { T = 0; Update(); }

        void Update()
        {
            T += Time.deltaTime;
            float pulse = Synth != null ? Synth.Pulse : 0f;
            foreach (var p in _pieces)
            {
                float k = Mathf.Clamp01((T - p.Delay) / 1.3f);
                float e = 1f - Mathf.Pow(1f - k, 4f);
                p.Tr.localPosition = Vector3.LerpUnclamped(p.From, p.To, e);
                p.Tr.localRotation = Quaternion.Slerp(p.Rot, Quaternion.identity, e);
                p.Tr.localScale = Vector3.one * 0.9f * (k >= 1 ? 1f + pulse * .08f : 1f);
            }
            float s = Mathf.Clamp01((T - 2.2f) / .5f);
            _shell.localScale = Vector3.one * (s > 0 ? EaseBack(s) + pulse * .04f : 0f);
            _ring.localScale = Vector3.one * (1f + Mathf.Sin(T * 2f) * .05f);
            _ring.Rotate(0, 60f * Time.deltaTime, 0, Space.Self);
            _spin.localRotation = Quaternion.Euler(Mathf.Sin(T * .7f) * 17f + 20f, T * 34f, 0);
        }

        static float EaseBack(float t) { const float c = 1.70158f; t -= 1; return 1 + (c + 1) * t * t * t + c * t * t; }

        static Mesh RingMesh(float r, int seg)
        {
            var v = new Vector3[seg]; var idx = new int[seg * 2];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v[i] = new Vector3(Mathf.Cos(a) * r, -1.9f, Mathf.Sin(a) * r);
                idx[i * 2] = i; idx[i * 2 + 1] = (i + 1) % seg;
            }
            var m = new Mesh { vertices = v }; m.SetIndices(idx, MeshTopology.Lines, 0);
            return m;
        }
    }
}
