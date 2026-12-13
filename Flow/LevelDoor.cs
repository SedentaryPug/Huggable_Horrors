using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Porta/escotilha/elevador que leva para outro nível quando o jogador interage.</summary>
    [AddComponentMenu("Huggable Horrors/Flow/Level Door")]
    public class LevelDoor : Interactable
    {
        [Header("Destino")]
        [Tooltip("Id do nível no GameCatalog (ou o nome de uma cena, se não usar catálogo).")]
        [SerializeField] string levelId = "";
        [Tooltip("Grupo de SpawnPoints do destino onde os jogadores aparecem.")]
        [SerializeField] string spawnId = SpawnPoint.DefaultId;
        [Tooltip("Variável do jogo que precisa estar ligada para abrir (ex.: 'tem_chave'). Vazio = sempre abre.")]
        [SerializeField] string requiredVariable = "";
        [Tooltip("Texto mostrado enquanto a variável não está ligada (ex.: 'Sem energia'). Vazio = 'Trancado. Procure a chave'.")]
        [SerializeField] string lockedText = "";

        protected override string DefaultVerb { get { return UIText.Enter; } }

        void Reset() { SetIcon(null, IconKind.Door); }

        bool Unlocked { get { return string.IsNullOrEmpty(requiredVariable) || GameSession.GetBool(requiredVariable); } }

        public override bool CanInteract(PlayerContext player) { return Unlocked && !SceneDirector.IsBusy; }

        public override string GetBlockedReason(PlayerContext player)
        {
            if (Unlocked) return null;
            return string.IsNullOrEmpty(lockedText) ? UIText.LockedNeedsKey : lockedText;
        }

        public override void Interact(PlayerContext player) { SceneDirector.GoToLevel(levelId, spawnId); }
    }
}
