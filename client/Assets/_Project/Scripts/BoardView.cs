using System.Collections.Generic;
using NeonShift.Core;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>
    /// Renders one board (6×6×6), the hover ghost, drop ripples, clear particles, the danger warning,
    /// paint comets and the orbit camera.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        const int N = Board.N;
        static readonly float Off = (N - 1) / 2f;
        public static Vector3 WorldPos(int x, int y, int z) => new Vector3(x - Off, y + .5f, z - Off);

        public Camera Cam;
        public BeatSynth Synth;
        public bool Danger { get; private set; }
        public bool AutoOrbit;   // replay camera

        Transform _blocks, _deco;
        GameObject _ghost, _marker; Material _ghostMat, _markerMat;
        Material _floorMat, _frameMat, _gridMat;
        BoxCollider _floor;
        ulong _lastHash;
        float _camDeg = 45f, _camTarget = 45f, _shake, _flash, _tintT;
        Color _tint;

        struct Bit { public Transform Tr; public Vector3 V; public float Life; }
        readonly List<Bit> _bits = new List<Bit>();
        readonly Stack<GameObject> _bitPool = new Stack<GameObject>();
        struct Ripple { public Transform Tr; public Material M; public float T; public Color C; }
        readonly List<Ripple> _ripples = new List<Ripple>();
        struct Comet { public Transform Tr; public Vector3 A, B, C; public float T; public Material M; }
        readonly List<Comet> _comets = new List<Comet>();
        static Mesh _ringMesh;

        void Awake()
        {
            _blocks = new GameObject("Blocks").transform; _blocks.SetParent(transform, false);
            _deco = new GameObject("Deco").transform; _deco.SetParent(transform, false);
            _ringMesh = _ringMesh != null ? _ringMesh : Neon.Ring(.5f, 48);
            BuildDeco();

            _ghostMat = Neon.Ghost();
            _ghost = Neon.MeshObject("Ghost", Neon.CubeMesh, _ghostMat, transform);
            _ghost.transform.localScale = Vector3.one * .9f;
            _ghost.SetActive(false);

            _markerMat = Neon.Ghost();
            _marker = Neon.MeshObject("Marker", Neon.CubeMesh, _markerMat, transform);
            _marker.transform.localScale = new Vector3(.96f, N, .96f);
            _marker.SetActive(false);
        }

        /// <summary>Floor, grid and frame use theme colours, so they are rebuilt on theme change.</summary>
        public void BuildDeco()
        {
            foreach (Transform c in _deco) Destroy(c.gameObject);
            var floor = Neon.MeshObject("Floor", Neon.CubeMesh, null, _deco);
            _floorMat = new Material(Neon.Block(Chroma.Blue));
            _floorMat.SetTexture("_BaseMap", null); _floorMat.SetTexture("_EmissionMap", null);
            _floorMat.SetColor("_BaseColor", Neon.Floor);
            floor.GetComponent<MeshRenderer>().sharedMaterial = _floorMat;
            floor.transform.localScale = new Vector3(N + .4f, .2f, N + .4f);
            floor.transform.localPosition = new Vector3(0, -.1f, 0);
            _floor = floor.AddComponent<BoxCollider>();

            _gridMat = new Material(Neon.Unlit(Neon.Cyan * 1.6f));
            var grid = Neon.MeshObject("Grid", Neon.Grid(N, 1f), _gridMat, _deco);
            grid.transform.localPosition = new Vector3(0, .01f, 0);
            _frameMat = new Material(Neon.Unlit(Neon.Violet));
            var frame = Neon.MeshObject("Frame", Neon.EdgeCube(N), _frameMat, _deco);
            frame.transform.localPosition = new Vector3(0, N / 2f, 0);
            _lastHash = 0;
        }

        public void ResetView() { _camDeg = _camTarget = 45f; _lastHash = 0; _tintT = 0; foreach (Transform c in _blocks) Destroy(c.gameObject); }
        public void Rotate(int dir) => _camTarget += dir * 90f;
        public void Shake(float s) => _shake = Mathf.Max(_shake, s);
        public void Flash() => _flash = 1f;
        public void Tint(Color c) { _tint = c; _tintT = 1f; }

        /// <summary>Snap the camera to a lens (used by replays), turning the short way round.</summary>
        public void FollowLens(int lens)
        {
            float target = 45f + lens * 90f;
            float delta = Mathf.DeltaAngle(_camTarget, target);
            _camTarget += delta;
        }

        public void Sync(VoxelGrid g, bool force = false)
        {
            ulong h = g.Hash();
            if (h == _lastHash && !force) return;
            _lastHash = h;
            foreach (Transform c in _blocks) Destroy(c.gameObject);
            Danger = false;
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                if (Board.ColumnHeight(g, x, z) >= N - 1) Danger = true;
                for (int y = 0; y < N; y++)
                {
                    var c = g.Get(new Int3(x, y, z));
                    if (c == Chroma.None) continue;
                    var b = Neon.Block(c, _blocks, .9f, true);
                    b.transform.localPosition = WorldPos(x, y, z);
                    var cell = b.AddComponent<BoardCell>(); cell.X = x; cell.Z = z;
                }
            }
        }

        public Vector2Int? Pick(Vector2 screen)
        {
            if (!Physics.Raycast(Cam.ScreenPointToRay(screen), out var hit, 100f)) return null;
            var cell = hit.collider.GetComponent<BoardCell>();
            if (cell != null)
            {
                // top face → stack on this column; side face → the neighbouring column it faces
                var n = transform.InverseTransformDirection(hit.normal);
                if (n.y > .5f) return new Vector2Int(cell.X, cell.Z);
                int nx = cell.X + Mathf.RoundToInt(n.x), nz = cell.Z + Mathf.RoundToInt(n.z);
                return nx >= 0 && nz >= 0 && nx < N && nz < N ? new Vector2Int(nx, nz) : new Vector2Int(cell.X, cell.Z);
            }
            if (hit.collider != _floor) return null;
            var p = transform.InverseTransformPoint(hit.point);
            int x = Mathf.RoundToInt(p.x + Off), z = Mathf.RoundToInt(p.z + Off);
            return x >= 0 && z >= 0 && x < N && z < N ? new Vector2Int(x, z) : (Vector2Int?)null;
        }

        public void ShowGhost(VoxelGrid g, Vector2Int? col, Chroma next)
        {
            int y = col.HasValue ? Board.DropHeight(g, col.Value.x, col.Value.y) : -1;
            _ghost.SetActive(y >= 0);
            if (y < 0) return;
            _ghost.transform.localPosition = WorldPos(col.Value.x, y, col.Value.y);
            var c = Neon.Of(next); c.a = .35f + Synth.Pulse * .2f;
            _ghostMat.SetColor("_BaseColor", c);
        }

        /// <summary>Tutorial: highlight a column.</summary>
        public void Marker(Vector2Int? col, Color c)
        {
            _marker.SetActive(col.HasValue);
            if (!col.HasValue) return;
            _marker.transform.localPosition = new Vector3(col.Value.x - Off, N / 2f, col.Value.y - Off);
            c.a = .12f + .18f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
            _markerMat.SetColor("_BaseColor", c);
        }

        public void Drop(Int3 p, Chroma c)
        {
            var m = Neon.Ghost();
            var go = Neon.MeshObject("Ripple", _ringMesh, m, transform);
            go.transform.localPosition = new Vector3(p.X - Off, p.Y + .02f, p.Z - Off);
            _ripples.Add(new Ripple { Tr = go.transform, M = m, T = 0, C = Neon.Of(c) * 2f });
        }

        /// <summary>A glowing comet flies from the board to a screen point (or back) — paint made visible.</summary>
        public void PaintComet(Vector2 viewport, bool outgoing, Color c)
        {
            var screenWorld = Cam.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, 7f));
            var local = transform.InverseTransformPoint(screenWorld);
            var board = new Vector3(0, N * .6f, 0);
            var a = outgoing ? board : local; var b = outgoing ? local : board;
            var m = new Material(Neon.Unlit(c * 4f));
            var go = Neon.MeshObject("Comet", Neon.CubeMesh, m, transform);
            go.transform.localScale = Vector3.one * .45f;
            _comets.Add(new Comet { Tr = go.transform, A = a, B = b, C = (a + b) / 2 + Vector3.up * 4f, T = 0, M = m });
        }

        public void Burst(ClearResult r)
        {
            for (int i = 0; i < r.Cells.Count; i++)
            {
                var p = Board.Pos(r.Cells[i], N);
                var col = r.CellColors[i] == Chroma.Static ? Neon.StaticTint : Neon.Of(r.CellColors[i]);
                SpawnBits(WorldPos(p.X, p.Y, p.Z), col, 4, 1f);
            }
        }

        void SpawnBits(Vector3 pos, Color col, int count, float speed)
        {
            var mat = Neon.Unlit(col * 3f);
            for (int k = 0; k < count; k++)
            {
                var go = _bitPool.Count > 0 ? _bitPool.Pop() : Neon.MeshObject("Bit", Neon.CubeMesh, mat, transform);
                go.SetActive(true);
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.transform.localPosition = pos;
                _bits.Add(new Bit
                {
                    Tr = go.transform, Life = 1f,
                    V = new Vector3(Random.Range(-4f, 4f), Random.Range(2f, 9f), Random.Range(-4f, 4f)) * speed,
                });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime, pulse = Synth.Pulse;
            if (AutoOrbit) _camTarget += dt * 12f;
            _camDeg = Mathf.Lerp(_camDeg, _camTarget, 1f - Mathf.Exp(-dt * 8f));
            float a = _camDeg * Mathf.Deg2Rad, r = Cam.aspect < 1 ? 18f : 13f;
            var shake = Random.insideUnitSphere * _shake;
            Cam.transform.position = transform.position + new Vector3(Mathf.Sin(a) * r, Cam.aspect < 1 ? 11f : 9f, Mathf.Cos(a) * r) + shake;
            Cam.transform.LookAt(transform.position + new Vector3(0, 2.2f, 0));
            _shake *= Mathf.Exp(-dt * 7f);

            _tintT *= Mathf.Exp(-dt * 1.5f);
            Cam.backgroundColor = Color.Lerp(Neon.Bg, _tint * .35f, _tintT * .6f);

            _floorMat.SetColor("_EmissionColor", Neon.Floor * (2f + pulse * 3f + _flash * 6f) + Neon.Cyan * _flash);
            var frame = Danger ? Color.Lerp(Neon.Violet, Color.red * 2.5f, .5f + .5f * Mathf.Sin(Time.time * 12f)) : Neon.Violet * (.4f + pulse * 1.2f);
            _frameMat.SetColor("_BaseColor", frame);
            _flash *= Mathf.Exp(-dt * 4f);
            float s = .9f * (1f + pulse * .05f);
            foreach (Transform b in _blocks) b.localScale = Vector3.one * s;

            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.V.y -= 18f * dt; b.Tr.localPosition += b.V * dt; b.Life -= dt * 1.2f;
                b.Tr.localScale = Vector3.one * Mathf.Max(.001f, b.Life * .2f);
                b.Tr.Rotate(b.V * 40f * dt);
                if (b.Life <= 0) { b.Tr.gameObject.SetActive(false); _bitPool.Push(b.Tr.gameObject); _bits.RemoveAt(i); }
                else _bits[i] = b;
            }

            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                var rp = _ripples[i];
                rp.T += dt / .6f;
                rp.Tr.localScale = Vector3.one * Mathf.Lerp(1f, 7f, rp.T);
                var c = rp.C; c.a = (1 - rp.T) * .9f; rp.M.SetColor("_BaseColor", c);
                if (rp.T >= 1) { Destroy(rp.Tr.gameObject); _ripples.RemoveAt(i); }
                else _ripples[i] = rp;
            }

            for (int i = _comets.Count - 1; i >= 0; i--)
            {
                var cm = _comets[i];
                cm.T += dt / .55f;
                float t = Mathf.Clamp01(cm.T);
                var p = Vector3.Lerp(Vector3.Lerp(cm.A, cm.C, t), Vector3.Lerp(cm.C, cm.B, t), t);
                cm.Tr.localPosition = p;
                cm.Tr.Rotate(400 * dt, 300 * dt, 0);
                if (Random.value < .7f) SpawnBits(p, cm.M.GetColor("_BaseColor") / 4f, 1, .25f);
                if (cm.T >= 1) { Destroy(cm.Tr.gameObject); _comets.RemoveAt(i); }
                else _comets[i] = cm;
            }
        }
    }
}
