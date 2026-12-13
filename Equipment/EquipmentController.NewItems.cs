using UnityEngine;

namespace HorrorFPS
{
    // Itens de dez/2026: jato do extintor (EquipKind.Spray), chama do isqueiro (lanterna com 'flame'), sangramento,
    // machado contra madeira e o caco de vidro que corta a mão ao quebrar. O resto do controlador está em EquipmentController.cs.
    public partial class EquipmentController
    {
        // ------------------------------------------------------------------ jato (extintor)
        /// <summary>Segurar o botão da mão solta o jato: gasta a carga, faz barulho e atordoa quem estiver no cone (IStunnable).</summary>
        void UpdateSpray(HandState h, ItemEquip eq)
        {
            bool want = UseHeld(h) && !h.busy && EnsureCamera();
            bool hasCharge = eq.spraySeconds <= 0f || EquipState.SprayOf(h.item) > 0;
            if (want && !hasCharge)
            {
                if (UsePressed(h))
                {
                    Say(h.item.GetName(this) + ": vazio.");
                    Play(ProceduralAudio.DryClick(), 0.7f);
                }
                want = false;
            }
            if (!want) { StopSpray(h); return; }

            if (h.spray == null)
            {
                h.spray = ItemFx.SprayJet(h.root, eq.sprayColor, eq.sprayRange, eq.sprayAngle);
                if (h.spray != null) h.spray.transform.localPosition = new Vector3(0f, 0.02f, 0.3f);
            }
            if (h.spray != null)
            {
                Transform ct = cam.transform;
                h.spray.transform.rotation = Quaternion.LookRotation(ct.forward, ct.up);    // o jato sai para onde o jogador olha
                if (!h.spray.isEmitting) h.spray.Play();
            }
            if (!h.spraying)
            {
                h.spraying = true;
                AudioSource hiss = SprayAudio(h);
                if (hiss != null && !hiss.isPlaying) hiss.Play();
            }

            float dt = Time.deltaTime;
            if (eq.spraySeconds > 0f)
            {
                h.sprayAcc += dt * 10f;
                if (h.sprayAcc >= 1f)
                {
                    int ds = Mathf.FloorToInt(h.sprayAcc);
                    h.sprayAcc -= ds;
                    int left = h.item.AddCounter(EquipState.Spray, -ds);
                    if (left <= 0)
                    {
                        h.item.SetCounter(EquipState.Spray, 0);
                        Say(h.item.GetName(this) + " acabou a carga.");
                        StopSpray(h);
                        return;
                    }
                }
            }

            if (Time.time >= h.nextSprayTick)
            {
                h.nextSprayTick = Time.time + 0.15f;
                SprayHit(eq);
            }
            if (Time.time >= h.nextSprayNoise)
            {
                h.nextSprayNoise = Time.time + 0.6f;
                Emit(eq.sprayNoise, NoiseKind.Impact);
            }
        }

        static readonly Collider[] sprayBuffer = new Collider[48];

        /// <summary>Quem está no cone do jato (e sem parede no meio) fica atordoado; uma nuvem fica no ar onde o jato bate.</summary>
        void SprayHit(ItemEquip eq)
        {
            Transform ct = cam.transform;
            Vector3 origin = ct.position;
            Vector3 fwd = ct.forward;
            float range = Mathf.Max(0.5f, eq.sprayRange);
            float cos = Mathf.Cos(Mathf.Clamp(eq.sprayAngle * 0.5f + 6f, 3f, 60f) * Mathf.Deg2Rad);   // um pouco mais largo que o desenho: a fumaça espalha

            int n = Physics.OverlapSphereNonAlloc(origin + fwd * range * 0.5f, range * 0.6f, sprayBuffer, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = sprayBuffer[i];
                if (c == null || IsOwn(c)) continue;
                IStunnable s = c.GetComponentInParent<IStunnable>();
                if (s == null) continue;
                Vector3 to = c.bounds.center - origin;
                float d = to.magnitude;
                if (d > range + 0.5f || d < 0.01f || Vector3.Dot(to / d, fwd) < cos) continue;
                RaycastHit wall;
                if (Physics.Raycast(origin, to / d, out wall, d, hitMask, QueryTriggerInteraction.Ignore)
                    && !IsOwn(wall.collider) && wall.collider.GetComponentInParent<IStunnable>() != s) continue;     // parede no meio
                s.Stun(Mathf.Max(0.1f, eq.sprayStunSeconds), player.gameObject);
            }

            // a fumaça para na primeira parede e fica um pouco no ar
            RaycastHit hit;
            float reach = Physics.Raycast(origin, fwd, out hit, range, hitMask, QueryTriggerInteraction.Ignore) && !IsOwn(hit.collider) ? hit.distance : range;
            if (Random.value < 0.25f) ItemFx.SmokeCloud(origin + fwd * reach * 0.85f, eq.sprayColor, 0.6f, 1.2f);
        }

        void StopSpray(HandState h)
        {
            if (h.spray != null && h.spray.isEmitting) h.spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (h.spray != null)
            {
                AudioSource hiss = h.spray.GetComponent<AudioSource>();
                if (hiss != null && hiss.isPlaying) hiss.Stop();
            }
            h.spraying = false;
        }

        /// <summary>Chiado em loop preso ao jato (o FlareHiss é um loop, não um som curto).</summary>
        static AudioSource SprayAudio(HandState h)
        {
            if (h.spray == null) return null;
            AudioSource a = h.spray.GetComponent<AudioSource>();
            if (a != null) return a;
            AudioClip clip = ProceduralAudio.FlareHiss();
            if (clip == null) return null;
            a = h.spray.gameObject.AddComponent<AudioSource>();
            AudioCategoryFilter.Attach(a, AudioCategory.Effects);
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 0.6f;
            a.volume = 0.55f;
            a.pitch = 1.25f;
            return a;
        }

        // ------------------------------------------------------------------ chama (isqueiro)
        static bool IsFlame(HandState h)
        {
            return IsFlashlight(h) && h.item.data.equip.flame;
        }

        /// <summary>Cria a luz da chama no pavio do modelo, as partículas e acha a tampa (filho com 'lidChild' no nome).</summary>
        void AttachFlame(HandState h, ItemInstance it)
        {
            ItemEquip eq = it.data.equip;
            Transform parent = h.model != null ? h.model : h.root;
            GameObject lg = new GameObject("Flame");
            lg.transform.SetParent(parent, false);
            lg.transform.localPosition = eq.flamePoint;
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = eq.lightRange;
            l.intensity = eq.lightIntensity;
            l.color = eq.lightColor;
            l.shadows = LightShadows.Soft;
            l.enabled = it.HasFlag(EquipState.Lit) && (eq.batterySeconds <= 0 || EquipState.BatteryOf(it) > 0);
            lg.AddComponent<SanityLight>();
            h.beam = l;
            h.flameFx = ItemFx.Flame(lg.transform, 1f);

            h.lid = string.IsNullOrEmpty(eq.lidChild) || h.model == null ? null : FindChildContaining(h.model, eq.lidChild);
            if (h.lid != null) h.lidClosed = h.lid.localRotation;
            h.lidT = l.enabled ? 1f : 0f;
            ApplyLid(h, eq);
        }

        static Transform FindChildContaining(Transform root, string part)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return c;
                Transform deep = FindChildContaining(c, part);
                if (deep != null) return deep;
            }
            return null;
        }

        /// <summary>Tampa abrindo e fechando, tremor da chama e as partículas (chamado pelo TickLamp a cada quadro).</summary>
        void TickFlame(HandState h, bool on, float dt)
        {
            ItemEquip eq = h.item.data.equip;
            h.lidT = Mathf.MoveTowards(h.lidT, on ? 1f : 0f, dt / 0.18f);
            ApplyLid(h, eq);
            if (h.flameFx != null)
            {
                if (on && !h.flameFx.isEmitting) h.flameFx.Play();
                else if (!on && h.flameFx.isEmitting) h.flameFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        static void ApplyLid(HandState h, ItemEquip eq)
        {
            if (h.lid == null) return;
            float t = Mathf.SmoothStep(0f, 1f, h.lidT);
            h.lid.localRotation = h.lidClosed * Quaternion.Euler(eq.lidOpenEuler * t);
        }

        /// <summary>True se o jogador tem uma chama acesa na mão que acende coisas (isqueiro com 'ignites'). Usado pelo Lightable.</summary>
        public static bool HasFlame(PlayerContext p)
        {
            if (p == null) return false;
            for (int i = 0; i < all.Count; i++)
            {
                EquipmentController c = all[i];
                if (c == null || c.player != p) continue;
                if (c.FlameLit(c.right) || c.FlameLit(c.left)) return true;
            }
            return false;
        }

        bool FlameLit(HandState h)
        {
            return IsFlame(h) && h.item.data.equip.ignites && h.beam != null && h.beam.enabled && Usable(h);
        }

        // ------------------------------------------------------------------ extras do golpe
        float nextWoodHint;

        /// <summary>Contra madeira (Breakable com 'wooden'): machado multiplica o dano; as outras armas fazem a fração do próprio Breakable.</summary>
        float WoodFactor(Collider c, ItemEquip eq)
        {
            Breakable b = c != null ? c.GetComponentInParent<Breakable>() : null;
            if (b == null || !b.Wooden) return 1f;
            if (eq.chopsWood) return Mathf.Max(1f, eq.woodDamageMultiplier);
            if (b.NonChopDamage <= 0f && Time.time >= nextWoodHint)
            {
                nextWoodHint = Time.time + 2f;
                Say("Isto precisa de um machado.");
            }
            return Mathf.Max(0f, b.NonChopDamage);
        }

        /// <summary>Cano enferrujado: cada golpe que acerta tem uma chance de abrir um sangramento.</summary>
        void TryBleed(Collider c, ItemEquip eq)
        {
            if (eq.bleedChance <= 0f || c == null || Random.value > eq.bleedChance) return;
            ItemBleed.Apply(c, eq.bleedDamagePerSecond, eq.bleedSeconds, player.gameObject);
        }

        /// <summary>O item quebrou na mão e corta quem segura (caco de vidro).</summary>
        void BreakCut(ItemEquip eq, Vector3 dir)
        {
            if (eq.breakSelfDamage <= 0f) return;
            Say("Você cortou a mão!");
            HurtSelf(eq.breakSelfDamage, -dir);
        }
    }
}
