using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Efeitos visuais de armas e itens, gerados por código (sem assets). Os efeitos curtos reaproveitam poucos sistemas de
    /// partículas compartilhados (nada é criado a cada tiro). As cores ficam nas constantes no começo da classe.
    /// </summary>
    public static class ItemFx
    {
        static readonly Color FlashColor = new Color(1f, 0.82f, 0.45f, 1f);
        static readonly Color SparkColor = new Color(1f, 0.7f, 0.25f, 1f);
        static readonly Color SmokeColor = new Color(0.55f, 0.53f, 0.5f, 0.3f);
        static readonly Color DustColor = new Color(0.5f, 0.45f, 0.38f, 0.55f);
        static readonly Color BloodColor = new Color(0.35f, 0.02f, 0.02f, 0.95f);       // troque aqui se o monstro soltar enchimento em vez de sangue
        static readonly Color GlassColor = new Color(0.8f, 0.97f, 0.9f, 0.9f);

        static Transform hub;
        static ParticleSystem flash, sparks, puffs, drops, motes;
        static Material material;
        static Texture2D texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            hub = null; flash = null; sparks = null; puffs = null; drops = null; motes = null;
            material = null; texture = null;
        }

        // ------------------------------------------------------------------ efeitos
        /// <summary>Clarão, faíscas e fumaça na boca do cano.</summary>
        public static void Muzzle(Vector3 position, Vector3 direction, bool heavy)
        {
            if (!Ready()) return;
            float k = heavy ? 1.5f : 1f;
            Vector3 dir = direction.normalized;
            Put(flash, position + dir * 0.03f, dir * 0.4f, 0.16f * k, 0.05f, FlashColor);
            Put(flash, position + dir * 0.09f, dir * 0.8f, 0.09f * k, 0.04f, Color.white);
            for (int i = 0; i < (heavy ? 12 : 6); i++)
                Put(sparks, position, (dir + Random.insideUnitSphere * 0.35f) * Random.Range(3f, 8f), 0.012f, Random.Range(0.08f, 0.2f), SparkColor);
            for (int i = 0; i < (heavy ? 5 : 3); i++)
                Put(puffs, position + dir * 0.05f, dir * Random.Range(0.2f, 0.7f) + Random.insideUnitSphere * 0.12f + Vector3.up * 0.15f,
                    0.07f * k, Random.Range(0.4f, 0.8f), SmokeColor);
        }

        /// <summary>Acerto de golpe ou tiro: sangue em monstros e jogadores; poeira (e faíscas, se for tiro) no resto.</summary>
        public static void Impact(Collider target, Vector3 point, Vector3 normal, bool ranged, bool heavy)
        {
            if (!Ready()) return;
            bool living = target != null && (target.GetComponentInParent<StalkerBrain>() != null || target.GetComponentInParent<PlayerContext>() != null);
            Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
            Vector3 p = point + n * 0.02f;
            int extra = heavy ? 6 : 0;
            if (living)
            {
                for (int i = 0; i < 12 + extra; i++)
                    Put(drops, p, (n + Random.insideUnitSphere * 0.8f) * Random.Range(0.8f, 2.6f), Random.Range(0.02f, 0.055f), Random.Range(0.3f, 0.6f), BloodColor);
                Put(puffs, p, n * 0.3f, 0.12f, 0.35f, new Color(BloodColor.r, BloodColor.g, BloodColor.b, 0.5f));
                return;
            }
            Dust(p, n, heavy ? 1.4f : 1f);
            if (ranged || heavy)
                for (int i = 0; i < 8 + extra; i++)
                    Put(sparks, p, (n + Random.insideUnitSphere * 0.9f) * Random.Range(1.5f, 4.5f), 0.012f, Random.Range(0.12f, 0.35f), SparkColor);
            if (ranged) Put(flash, p, Vector3.zero, 0.1f, 0.06f, SparkColor);
        }

        /// <summary>Nuvem curta de poeira.</summary>
        public static void Dust(Vector3 point, Vector3 normal, float strength)
        {
            if (!Ready()) return;
            for (int i = 0; i < 5; i++)
                Put(puffs, point, (normal + Random.insideUnitSphere * 0.7f) * Random.Range(0.25f, 0.8f) * strength,
                    Random.Range(0.06f, 0.13f) * strength, Random.Range(0.35f, 0.7f), DustColor);
            for (int i = 0; i < 6; i++)
                Put(drops, point, (normal + Random.insideUnitSphere * 0.8f) * Random.Range(0.8f, 2f) * strength, 0.018f, Random.Range(0.25f, 0.5f), DustColor);
        }

        /// <summary>Garrafa quebrando: brilhos de vidro e uma névoa rápida (os cacos continuam com o arremessável).</summary>
        public static void GlassBreak(Vector3 point)
        {
            if (!Ready()) return;
            for (int i = 0; i < 26; i++)
            {
                Vector3 v = Random.insideUnitSphere * 2.4f + Vector3.up * 1.2f;
                Put(drops, point, v, Random.Range(0.012f, 0.032f), Random.Range(0.35f, 0.75f), GlassColor);
            }
            for (int i = 0; i < 4; i++)
                Put(puffs, point, Random.insideUnitSphere * 0.5f + Vector3.up * 0.2f, 0.16f, 0.4f, new Color(0.8f, 0.9f, 0.85f, 0.25f));
        }

        /// <summary>Cura ou alívio ao usar um item: pontinhos subindo em volta do corpo.</summary>
        public static void Rise(Vector3 feet, Color color)
        {
            if (!Ready()) return;
            for (int i = 0; i < 28; i++)
            {
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(0.35f, 0.7f);
                Vector3 p = feet + new Vector3(c.x, Random.Range(0.05f, 0.9f), c.y);
                Put(motes, p, Vector3.up * Random.Range(0.35f, 0.9f), Random.Range(0.025f, 0.055f), Random.Range(0.7f, 1.3f), color);
            }
        }

        /// <summary>Faíscas e fumaça colorida presas ao sinalizador enquanto ele queima.</summary>
        public static void Flare(Transform parent, Color color, float seconds)
        {
            if (parent == null || seconds <= 0f || !Ready()) return;
            ParticleSystem s = Emitter(parent, "FlareSparks", seconds, 45f, 0.8f, new Vector2(0.2f, 0.5f), new Vector2(0.5f, 1.6f), new Vector2(0.012f, 0.025f),
                                       Color.Lerp(color, Color.white, 0.45f), 0.2f);
            s.Play();
            ParticleSystem m = Emitter(parent, "FlareSmoke", seconds, 9f, -0.08f, new Vector2(1.6f, 2.8f), new Vector2(0.05f, 0.25f), new Vector2(0.08f, 0.15f),
                                       new Color(color.r, color.g * 0.8f, color.b * 0.8f, 0.28f), 4f);
            m.Play();
        }

        /// <summary>Faíscas intermitentes de um item no chão (usado pelo ItemGlint).</summary>
        public static ParticleSystem Glint(Transform parent)
        {
            if (parent == null || !Ready()) return null;
            ParticleSystem g = Emitter(parent, "Glint", 1f, 3f, -0.02f, new Vector2(0.5f, 0.9f), new Vector2(0.01f, 0.06f), new Vector2(0.018f, 0.04f),
                                       new Color(1f, 0.9f, 0.55f, 0.95f), 0.1f);
            ParticleSystem.MainModule main = g.main;
            main.loop = true;
            ParticleSystem.ShapeModule shape = g.shape;
            shape.radius = 0.12f;
            g.Play();
            return g;
        }

        /// <summary>Jato de fumaça em cone (extintor), preso à mão. Fica em laço: ligue com Play() e desligue com Stop().</summary>
        public static ParticleSystem SprayJet(Transform parent, Color color, float range, float angle)
        {
            if (parent == null || !Ready()) return null;
            float speed = Mathf.Max(2f, range * 2.2f);
            ParticleSystem s = Emitter(parent, "SprayJet", 1f, 90f, -0.05f, new Vector2(0.35f, 0.55f), new Vector2(speed * 0.8f, speed),
                                       new Vector2(0.06f, 0.12f), new Color(color.r, color.g, color.b, 0.55f), 9f);
            ParticleSystem.MainModule main = s.main;
            main.loop = true;
            ParticleSystem.ShapeModule shape = s.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = Mathf.Clamp(angle * 0.5f, 2f, 40f);
            shape.radius = 0.02f;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = s.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = speed * 0.25f;
            limit.dampen = 0.35f;
            return s;
        }

        /// <summary>Nuvem de fumaça parada (extintor estourado, jato que ficou no ar). Some sozinha em 'seconds'.</summary>
        public static void SmokeCloud(Vector3 center, Color color, float radius, float seconds)
        {
            if (seconds <= 0f || !Ready()) return;
            GameObject go = new GameObject("SmokeCloudFx");
            go.transform.position = center;
            ParticleSystem s = Emitter(go.transform, "Smoke", Mathf.Max(0.3f, seconds * 0.6f), 40f, -0.02f, new Vector2(2.2f, 3.5f), new Vector2(0.2f, 0.9f),
                                       new Vector2(radius * 0.35f, radius * 0.6f), new Color(color.r, color.g, color.b, 0.5f), 2.2f);
            ParticleSystem.ShapeModule shape = s.shape;
            shape.radius = Mathf.Max(0.1f, radius * 0.5f);
            ParticleSystem.MainModule main = s.main;
            main.maxParticles = 220;
            s.Emit(30);
            s.Play();
            Object.Destroy(go, seconds + 4f);
        }

        /// <summary>Chama pequena (isqueiro, vela): partículas alaranjadas subindo, em laço. Ligue com Play() e desligue com Stop().</summary>
        public static ParticleSystem Flame(Transform parent, float scale)
        {
            if (parent == null || !Ready()) return null;
            ParticleSystem f = Emitter(parent, "Flame", 1f, 38f, -0.25f, new Vector2(0.12f, 0.22f), new Vector2(0.05f, 0.18f),
                                       new Vector2(0.012f, 0.022f) * Mathf.Max(0.1f, scale), new Color(1f, 0.62f, 0.22f, 0.9f), 0.25f);
            ParticleSystem.MainModule main = f.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.ShapeModule shape = f.shape;
            shape.radius = 0.003f * Mathf.Max(0.1f, scale);
            return f;
        }

        // ------------------------------------------------------------------ montagem
        /// <summary>Material transparente compartilhado (Sprites/Default funciona no URP e respeita a transparência).</summary>
        public static Material SharedMaterial()
        {
            if (material != null) return material;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogWarning("[Effects] Shader 'Sprites/Default' não encontrado: inclua-o em Project Settings > Graphics > Always Included Shaders.");
                return null;
            }
            if (texture == null)
            {
                texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 1.6f)));
                    }
                }
                texture.Apply();
            }
            material = new Material(shader);
            material.mainTexture = texture;
            return material;
        }

        static bool Ready()
        {
            if (!Application.isPlaying || SharedMaterial() == null) return false;
            if (hub != null) return true;
            GameObject go = new GameObject("[HorrorFPS] FX");
            Object.DontDestroyOnLoad(go);
            hub = go.transform;
            flash = Shared("Flash", 0f, 0.5f, false, 80);
            sparks = Shared("Sparks", 1f, 0.3f, true, 400);
            puffs = Shared("Puffs", -0.04f, 2.6f, false, 300);
            drops = Shared("Drops", 1f, 0.4f, false, 500);
            motes = Shared("Motes", -0.03f, 0.1f, false, 200);
            return true;
        }

        static ParticleSystem Create(Transform parent, string name, float gravity, float endSize, int max)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = max;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endSize));

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        /// <summary>Sistema compartilhado: não emite sozinho; cada partícula é colocada por Put.</summary>
        static ParticleSystem Shared(string name, float gravity, float endSize, bool stretch, int max)
        {
            ParticleSystem ps = Create(hub, name, gravity, endSize, max);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            if (stretch)
            {
                ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.03f;
                rend.lengthScale = 1f;
            }
            ps.Play();
            return ps;
        }

        /// <summary>Sistema próprio, preso a um objeto, que emite sozinho por 'duration' segundos.</summary>
        static ParticleSystem Emitter(Transform parent, string name, float duration, float rate, float gravity, Vector2 life, Vector2 speed,
                                      Vector2 size, Color color, float endSize)
        {
            ParticleSystem ps = Create(parent, name, gravity, endSize, Mathf.CeilToInt(rate * life.y) + 10);
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.duration = duration;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(color);
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.02f;
            return ps;
        }

        static void Put(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = position;
            p.velocity = velocity;
            p.startSize = size;
            p.startLifetime = life;
            p.startColor = color;
            ps.Emit(p, 1);
        }
    }
}
