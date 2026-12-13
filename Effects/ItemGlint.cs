using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Brilho que acompanha um item no chão. Fica num objeto separado (não altera o item nem o tamanho dele) e some junto com ele.
    /// Criado sozinho pelo ItemFxRunner.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Effects/Item Glint")]
    public class ItemGlint : MonoBehaviour
    {
        [Tooltip("Distância (m) a partir da qual o brilho aparece.")]
        [SerializeField] float showDistance = 9f;

        WorldItem target;
        ParticleSystem particles;
        Renderer[] renderers;
        float nextCheck;
        bool shown = true;

        public void Bind(WorldItem item)
        {
            target = item;
            renderers = item.GetComponentsInChildren<Renderer>();
            particles = ItemFx.Glint(transform);
            nextCheck = 0f;
        }

        void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            if (particles == null) return;

            Vector3 top = Vector3.zero;
            bool visible = target.isActiveAndEnabled && TryTop(out top);
            if (!visible) top = target.transform.position;
            transform.position = top;

            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            if (!visible && target.isActiveAndEnabled) renderers = target.GetComponentsInChildren<Renderer>();      // o visual pode ter nascido depois
            Show(visible && FxSettings.ItemGlint && PlayerNear(top));
        }

        bool TryTop(out Vector3 top)
        {
            Bounds b = new Bounds();
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            top = any ? new Vector3(b.center.x, b.max.y + 0.05f, b.center.z) : Vector3.zero;
            return any;
        }

        bool PlayerNear(Vector3 point)
        {
            List<PlayerContext> all = PlayerContext.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && (all[i].transform.position - point).sqrMagnitude < showDistance * showDistance) return true;
            return false;
        }

        void Show(bool value)
        {
            if (value == shown) return;
            shown = value;
            if (value) particles.Play();
            else particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
