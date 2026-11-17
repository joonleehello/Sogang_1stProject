using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// A long cloth ribbon drawn as a mesh strip (the red ribbons strung through the night grove, the
    /// coloured ones on the old tree by the river). Either strung between two points with a sag, or tied
    /// at one end and streaming in the wind. Waves travel along it; it narrows and fades at a free end.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Ribbon : MonoBehaviour
    {
        [Tooltip("Second anchor, local to this object. With 'free' it is the direction and length of the streaming tail.")]
        public Vector2 end = new(4f, 0f);
        public bool free;
        public float sag = 0.5f;
        public float width = 0.09f;
        public Color color = new(0.78f, 0.06f, 0.06f, 1f);
        [Tooltip("Wave height, speed and how many waves fit along the ribbon.")]
        public float wave = 0.12f, speed = 1.6f, waves = 2.2f;
        public int segments = 40;
        public string sortingLayer = "Mid";
        public int sortingOrder = 20;

        Mesh mesh;
        Vector3[] verts; Color[] cols; Vector2[] uvs; int[] tris;
        float seed;

        void OnEnable()
        {
            seed = (transform.position.x * 13.1f + transform.position.y * 7.7f) % 10f;
            var mr = GetComponent<MeshRenderer>();
            if (!mr.sharedMaterial) mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            mr.sortingLayerName = sortingLayer; mr.sortingOrder = sortingOrder;
            Build();
        }

        void Build()
        {
            int n = Mathf.Max(4, segments);
            mesh = new Mesh { name = "Ribbon" };
            mesh.MarkDynamic();
            verts = new Vector3[(n + 1) * 2]; cols = new Color[verts.Length]; uvs = new Vector2[verts.Length];
            tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                int a = i * 2;
                tris[i * 6] = a; tris[i * 6 + 1] = a + 2; tris[i * 6 + 2] = a + 1;
                tris[i * 6 + 3] = a + 1; tris[i * 6 + 4] = a + 2; tris[i * 6 + 5] = a + 3;
            }
            GetComponent<MeshFilter>().sharedMesh = mesh;
            Shape(0f);
            mesh.triangles = tris;
        }

        void LateUpdate()
        {
            if (mesh == null || verts == null) Build();
            Shape(Application.isPlaying ? Time.time : 0f);
        }

        Vector2 At(float t, float time)
        {
            Vector2 p = end * t;
            var dir = end.normalized;
            var nrm = new Vector2(-dir.y, dir.x);
            if (!free) p += Vector2.down * sag * 4f * t * (1 - t);
            // waves grow toward a free end; a strung ribbon only ripples in the middle
            float amp = wave * (free ? Mathf.SmoothStep(0, 1, t) : 4f * t * (1 - t));
            p += nrm * amp * Mathf.Sin(time * speed * 2f + seed - t * waves * Mathf.PI * 2f);
            if (free) p += Vector2.down * sag * t * t; // the tail droops a little
            return p;
        }

        void Shape(float time)
        {
            int n = Mathf.Max(4, segments);
            if (verts == null || verts.Length != (n + 1) * 2) return;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                var p = At(t, time);
                var q = At(Mathf.Min(1, t + 1f / n), time) - At(Mathf.Max(0, t - 1f / n), time);
                var nrm = new Vector2(-q.y, q.x).normalized;
                // the cloth twists: its visible width breathes along the length
                float twist = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(time * speed + seed * 2f - t * waves * 3.4f));
                float w = width * twist * (free ? Mathf.Lerp(1f, 0.35f, t) : 1f);
                verts[i * 2] = p + nrm * w * 0.5f;
                verts[i * 2 + 1] = p - nrm * w * 0.5f;
                // folds read as darker bands; a free end fades out
                float shade = Mathf.Lerp(0.55f, 1f, twist);
                var c = new Color(color.r * shade, color.g * shade, color.b * shade, color.a * (free ? Mathf.Lerp(1f, 0.15f, t * t) : 1f));
                cols[i * 2] = c; cols[i * 2 + 1] = c;
                uvs[i * 2] = new Vector2(t, 0); uvs[i * 2 + 1] = new Vector2(t, 1);
            }
            mesh.vertices = verts; mesh.colors = cols; mesh.uv = uvs;
            if (mesh.triangles.Length != tris.Length) mesh.triangles = tris;
            mesh.RecalculateBounds();
        }
    }
}
