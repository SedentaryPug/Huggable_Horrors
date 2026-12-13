using System.Collections.Generic;

namespace HorrorFPS.ItemsEditor
{
    /// <summary>Um bloco de campos do <see cref="ItemEquip"/> mostrado no Inspector do item e no Item Studio.</summary>
    public sealed class ItemScriptGroup
    {
        public readonly string title;
        public readonly string[] fields;
        /// <summary>Pode ser recolhido (foldout). Blocos principais do script ficam sempre abertos.</summary>
        public readonly bool collapsible;
        public readonly bool openByDefault;

        public ItemScriptGroup(string title, bool collapsible, bool openByDefault, params string[] fields)
        {
            this.title = title;
            this.collapsible = collapsible;
            this.openByDefault = openByDefault;
            this.fields = fields;
        }
    }

    /// <summary>Um "script" de item: o que o item faz equipado, quem executa e quais opções ele tem.</summary>
    public sealed class ItemScriptInfo
    {
        public EquipKind kind;
        public string label;
        public string runner;
        public string summary;
        public ItemScriptGroup[] groups;
    }

    /// <summary>
    /// A lista de scripts de item (um por <see cref="EquipKind"/>). É a fonte única do Item Studio (lista "Script do item") e do
    /// Inspector do campo Equip: escolher o script mostra só as opções DELE. Os campos são nomes de <see cref="ItemEquip"/>.
    /// </summary>
    public static class ItemScriptCatalog
    {
        public static readonly ItemScriptGroup InHand = new ItemScriptGroup("Na mão", false, true,
            "heldPrefab", "heldPosition", "heldEuler", "heldScale", "blocksGrab");

        public static readonly ItemScriptGroup Arms = new ItemScriptGroup("Braços e corpo (como as mãos seguram o item)", true, false,
            "handGripPosition", "handGripEuler", "supportGripPosition", "supportGripEuler", "bodyHeldPosition", "bodyHeldEuler");

        static readonly ItemScriptGroup LampMain = new ItemScriptGroup("Lanterna", false, true,
            "lightRange", "lightAngle", "lightIntensity", "lightColor", "batterySeconds", "useSound");
        static readonly ItemScriptGroup LampFlame = new ItemScriptGroup("Chama (isqueiro, vela)", true, false,
            "flame", "flamePoint", "lidChild", "lidOpenEuler", "ignites");

        static readonly ItemScriptGroup MeleeMain = new ItemScriptGroup("Arma branca", false, true,
            "grip", "damage", "range", "noise", "swingSeconds", "hitRadius", "durability", "heavyAttack", "heavyHoldSeconds",
            "heavyDamageMultiplier", "heavySwingMultiplier", "heavyNoiseMultiplier", "heavyDurabilityCost", "useSound");
        static readonly ItemScriptGroup MeleeExtras = new ItemScriptGroup("Extras da arma branca (sangramento, machado, quebrar)", true, false,
            "breakSelfDamage", "bleedChance", "bleedDamagePerSecond", "bleedSeconds", "chopsWood", "woodDamageMultiplier");

        static readonly ItemScriptGroup GunMain = new ItemScriptGroup("Arma de fogo", false, true,
            "grip", "damage", "range", "noise", "shotsPerSecond", "automatic", "pellets", "spread", "magazineSize",
            "ammoItem", "reloadSeconds", "recoil", "useSound", "emptySound", "reloadSound");
        static readonly ItemScriptGroup GunAim = new ItemScriptGroup("Mira (segurar o botão de mirar)", true, true,
            "aimFov", "aimPosition", "aimSpreadMultiplier", "aimSeconds");
        static readonly ItemScriptGroup GunPrecision = new ItemScriptGroup("Precisão e arma pesada (uma mão só)", true, true,
            "bloomPerShot", "bloomMax", "bloomRecover", "moveSpread", "oneHandSpreadMultiplier", "oneHandRecoilMultiplier", "oneHandDropChance");

        static readonly ItemScriptGroup ThrowMain = new ItemScriptGroup("Arremessável", false, true,
            "throwEffect", "throwPrefab", "throwSpeed", "throwChargeSeconds", "throwMinPower", "throwArc", "throwNoise",
            "throwImpactSound", "throwDamage");
        static readonly ItemScriptGroup ThrowLure = new ItemScriptGroup("Isca (continua chamando o monstro depois de jogado)", true, true,
            "lureSeconds", "lureNoise", "lureInterval", "lureSound", "lureAlwaysInvestigate", "lureKey");
        static readonly ItemScriptGroup ThrowFlare = new ItemScriptGroup("Sinalizador (luz)", true, false,
            "flareColor", "flareRange", "flareIntensity");

        static readonly ItemScriptGroup SprayMain = new ItemScriptGroup("Jato (extintor)", false, true,
            "sprayRange", "sprayAngle", "spraySeconds", "sprayStunSeconds", "sprayNoise", "sprayColor", "useSound");

        public static readonly ItemScriptInfo[] All =
        {
            new ItemScriptInfo
            {
                kind = EquipKind.None, label = "Nenhum",
                runner = "ItemData.actions (menu do item)",
                summary = "Sem comportamento ao equipar: o botão da mão usa a ação principal do item (Usar, Ler, Comer...). Serve para consumíveis, chaves, documentos e itens carregados.",
                groups = new ItemScriptGroup[0]
            },
            new ItemScriptInfo
            {
                kind = EquipKind.Flashlight, label = "Lanterna",
                runner = "EquipmentController: lanterna",
                summary = "Item de mão que liga e desliga com o botão da mão, gasta bateria (pilhas da mochila recarregam) e pode ser uma chama de isqueiro.",
                groups = new[] { LampMain, LampFlame }
            },
            new ItemScriptInfo
            {
                kind = EquipKind.Melee, label = "Arma branca",
                runner = "EquipmentController: golpe (UpdateMelee)",
                summary = "Golpe na frente da câmera: toque = fraco, segurar e soltar = forte. Dano, alcance, barulho, durabilidade, sangramento e corte de madeira.",
                groups = new[] { MeleeMain, MeleeExtras }
            },
            new ItemScriptInfo
            {
                kind = EquipKind.Firearm, label = "Arma de fogo",
                runner = "EquipmentController: tiro e recarga (TryFire)",
                summary = "Carregador, munição da mochila, recarga, coice, mira, dispersão e arma pesada com uma mão só. Estilos de uso podem acrescentar a coronhada.",
                groups = new[] { GunMain, GunAim, GunPrecision }
            },
            new ItemScriptInfo
            {
                kind = EquipKind.Throwable, label = "Arremessável",
                runner = "EquipmentController: arremesso (UpdateThrowable)",
                summary = "Segurar o botão carrega a força, soltar joga uma unidade. Garrafa, sinalizador ou rádio: o barulho do objeto atrai o monstro.",
                groups = new[] { ThrowMain, ThrowLure, ThrowFlare }
            },
            new ItemScriptInfo
            {
                kind = EquipKind.Spray, label = "Jato (extintor)",
                runner = "EquipmentController: jato (UpdateSpray)",
                summary = "Segurar o botão solta uma fumaça em cone que gasta a carga e atordoa o monstro que ela pega.",
                groups = new[] { SprayMain }
            }
        };

        static string[] labels;

        public static string[] Labels
        {
            get
            {
                if (labels == null)
                {
                    labels = new string[All.Length];
                    for (int i = 0; i < All.Length; i++) labels[i] = All[i].label;
                }
                return labels;
            }
        }

        public static int IndexOf(EquipKind k)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].kind == k) return i;
            return 0;
        }

        public static ItemScriptInfo Of(EquipKind k) { return All[IndexOf(k)]; }

        /// <summary>Todos os blocos de campos que valem para este tipo, na ordem do Inspector: "Na mão", o script, extras e "Braços e corpo".</summary>
        public static List<ItemScriptGroup> GroupsFor(EquipKind k, IList<EquipKind> styleKinds)
        {
            List<ItemScriptGroup> list = new List<ItemScriptGroup>();
            if (k == EquipKind.None) return list;
            list.Add(InHand);
            ItemScriptInfo info = Of(k);
            for (int i = 0; i < info.groups.Length; i++) list.Add(info.groups[i]);

            // estilos de uso que arremessam ou soltam jato usam os campos do item: aparecem (recolhidos) mesmo que o tipo principal seja outro
            if (styleKinds != null)
                for (int s = 0; s < styleKinds.Count; s++)
                {
                    EquipKind sk = styleKinds[s];
                    if (sk != EquipKind.Throwable && sk != EquipKind.Spray) continue;
                    ItemScriptInfo si = Of(sk);
                    for (int i = 0; i < si.groups.Length; i++)
                        if (!list.Contains(si.groups[i])) list.Add(si.groups[i]);
                }

            list.Add(Arms);
            return list;
        }
    }
}
