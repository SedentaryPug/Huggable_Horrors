using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Lista das ações que os NPCs podem lembrar. Fica em Assets/HorrorFPS/Resources/HorrorFPS/MemoryCatalog.asset (o menu
    /// Tools > Horror FPS > Quests > Create Memory Catalog cria). Uma ação fora do catálogo também é lembrada, mas como
    /// neutra, sem aviso, sem esquecer e sem espalhar.
    /// </summary>
    [CreateAssetMenu(menuName = "HorrorFPS/Memory Catalog", fileName = "MemoryCatalog")]
    public class MemoryCatalog : ScriptableObject
    {
        public const string ResourcePath = "HorrorFPS/MemoryCatalog";

        [SerializeField] List<MemoryEntry> memories = new List<MemoryEntry>();

        public IList<MemoryEntry> Memories { get { return memories; } }

        public static MemoryCatalog Load()
        {
            return Resources.Load<MemoryCatalog>(ResourcePath);
        }
    }
}
