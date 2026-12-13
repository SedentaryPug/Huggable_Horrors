using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Anel no chão que se abre até o raio de um barulho: mostra até onde o som chega (em campo aberto). Criado pelo ItemFxRunner.</summary>
    [AddComponentMenu("Huggable Horrors/Effects/Noise Ring Fx")]
    public class NoiseRingFx : MonoBehaviour
    {
        const int Segments = 72;
        const float GrowSeconds = 0.55f;
        const float TotalSeconds = 1.1f;

        static int alive;
        static Material lineMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { alive = 0; lineMaterial = null; }

        LineRenderer line;
        Color color;
        float radius;
        float age;

        public static void Show(Vector3 position, float radius, Color color)
        {
            Material mat = ItemFx.SharedMaterial();
            if (mat == null || alive >= 12) return;

            if (lineMaterial == null)
            {
                lineMaterial = new Material(mat);
                lineMaterial.mainTexture = Texture2D.whiteTexture;
            }
            position = Floor(position);

            GameObject go = new GameObject("NoiseRing");
            go.transform.position = position + Vector3.up * 0.06f;
            NoiseRingFx ring = go.AddComponent<NoiseRingFx>();
            ring.radius = radius;
            ring.color = color;
            ring.Build();
        }

        /// <summary>Chão logo abaixo do barulho, ignorando jogadores e objetos soltos.</summary>
        static Vector3 Floor(Vector3 from)
        {
            RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 point = from;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (hits[i].distance >= best || c.attachedRigidbody != null || c.GetComponentInParent<PlayerContext>() != null) continue;
                best = hits[i].distance;
                point = hits[i].point;
            }
            return point;
        }

        void Awake() { alive++; }

        void OnDestroy() { alive--; }

        void Build()
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = Segments;
            line.sharedMaterial = lineMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            Redraw(0.1f, 1f);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= TotalSeconds)
            {
                Destroy(gameObject);
                return;
            }
            float grow = Mathf.Clamp01(age / GrowSeconds);
            grow = 1f - (1f - grow) * (1f - grow);
            Redraw(Mathf.Max(0.1f, radius * grow), 1f - Mathf.Clamp01((age - GrowSeconds) / (TotalSeconds - GrowSeconds)));
        }

        void Redraw(float r, float alpha)
        {
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            Color c = color;
            c.a *= alpha;
            line.startColor = c;
            line.endColor = c;
            line.widthMultiplier = 0.05f;
        }
    }
}
