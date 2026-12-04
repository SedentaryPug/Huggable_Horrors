using System.Collections.Generic;
using System.Text;
using HorrorFPS.ItemsEditor;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Menus do comércio: criar lojas e formas de pagamento, pôr o vendedor em objetos, conferir e repor o estoque.</summary>
    static class ShopMenu
    {
        public static string ShopFolder { get { return ProjectPaths.Folder("Resources/HorrorFPS/Shops"); } }

        // ------------------------------------------------------------------ assets

        [MenuItem(HorrorFPSMenu.Shops + "Create Barter Shop", false, HorrorFPSMenu.ShopsOrder + 0)]
        static void CreateBarter() { CreateShop(ShopMode.Barter, "NovaTroca", "Trocador"); }

        [MenuItem(HorrorFPSMenu.Shops + "Create Buy Shop", false, HorrorFPSMenu.ShopsOrder + 0)]
        static void CreateBuy() { CreateShop(ShopMode.Buy, "NovaLoja", "Vendedor"); }

        static void CreateShop(ShopMode mode, string assetName, string merchant)
        {
            ShopData shop = ScriptableObject.CreateInstance<ShopData>();
            shop.mode = mode;
            shop.merchantName = merchant;
            ShopOffer offer = new ShopOffer();
            offer.gives.Add(new ShopStack());
            if (mode == ShopMode.Barter) offer.wants.Add(new ShopStack());
            else offer.price.Add(new ShopPrice());
            shop.offers.Add(offer);
            shop.EnsureOfferIds();
            Save(shop, assetName);
            Debug.Log("[Shops] Loja criada em " + AssetDatabase.GetAssetPath(shop) + ". Renomeie o asset (ou preencha 'Id') antes de usar, escolha os itens e arraste para um Shop Interactable ou para uma ação Open Shop de um diálogo.", shop);
        }

        [MenuItem(HorrorFPSMenu.Shops + "Create Counter Payment", false, HorrorFPSMenu.ShopsOrder + 0)]
        static void CreatePayment()
        {
            CounterPayment payment = ScriptableObject.CreateInstance<CounterPayment>();
            payment.DisplayName = "almas";
            Save(payment, "NovoPagamento");
            Debug.Log("[Shops] Forma de pagamento criada em " + AssetDatabase.GetAssetPath(payment) + ". Escolha a variável do saldo e use num preço do tipo Custom.", payment);
        }

        static void Save(ScriptableObject asset, string assetName)
        {
            WizardUtil.EnsureFolder(ShopFolder);
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(ShopFolder + "/" + assetName + ".asset"));
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        // ------------------------------------------------------------------ cena

        [MenuItem(HorrorFPSMenu.Shops + "Add Shop Interactable To Selected", false, HorrorFPSMenu.ShopsOrder + 1)]
        static void AddInteractable()
        {
            // se há uma loja entre os selecionados (no Project), ela já entra no componente
            ShopData shop = null;
            Object[] picked = Selection.GetFiltered(typeof(ShopData), SelectionMode.Assets);
            if (picked.Length > 0) shop = picked[0] as ShopData;

            GameObject[] selected = Selection.gameObjects;
            int added = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                if (!selected[i].scene.IsValid() || selected[i].GetComponent<ShopInteractable>() != null) continue;
                ShopInteractable s = Undo.AddComponent<ShopInteractable>(selected[i]);
                if (shop != null) s.Shop = shop;
                if (selected[i].GetComponentInChildren<Collider>() == null)
                    Debug.LogWarning("[Shops] '" + selected[i].name + "' não tem colisor: o jogador não consegue olhar para ele.", selected[i]);
                added++;
            }
            Debug.Log("[Shops] Shop Interactable adicionado a " + added + " objeto(s). Escolha a loja no campo 'Shop'.");
        }

        [MenuItem(HorrorFPSMenu.Shops + "Add Shop Interactable To Selected", true)]
        static bool CanAddInteractable() { return Selection.gameObjects.Length > 0; }

        // ------------------------------------------------------------------ conferência

        [MenuItem(HorrorFPSMenu.Shops + "Check Shops And Stock", false, HorrorFPSMenu.ShopsOrder + 1)]
        static void CheckShops()
        {
            List<ShopData> shops = AllShops();
            StringBuilder sb = new StringBuilder("[Shops] ").Append(shops.Count).Append(" loja(s).");
            if (Application.isPlaying) sb.Append(" Moedas: ").Append(Wallet.Get());
            Dictionary<string, string> ids = new Dictionary<string, string>();
            List<string> problems = new List<string>();
            int total = 0;
            for (int i = 0; i < shops.Count; i++)
            {
                ShopData shop = shops[i];
                sb.Append("\n  ").Append(shop.name).Append(" (id ").Append(shop.Id).Append(", ").Append(shop.mode == ShopMode.Barter ? "troca" : "compra").Append(')');
                if (Application.isPlaying && shop.offers != null)
                    for (int k = 0; k < shop.offers.Count; k++)
                    {
                        ShopOffer o = shop.offers[k];
                        if (o == null) continue;
                        int left = Shops.StockLeft(shop, o);
                        sb.Append("\n      ").Append(Shops.TitleOf(o)).Append(": feita ").Append(Shops.TimesDone(shop, o)).Append("x");
                        if (left >= 0) sb.Append(", restam ").Append(left);
                    }

                problems.Clear();
                ShopDataEditor.Check(shop, problems);
                string other;
                if (ids.TryGetValue(shop.Id, out other)) problems.Add("mesmo id de '" + other + "': as duas dividiriam o estoque. Troque o campo 'Id'.");
                else ids[shop.Id] = shop.name;
                for (int p = 0; p < problems.Count; p++) sb.Append("\n      ! ").Append(problems[p]);
                total += problems.Count;
            }
            if (total > 0) Debug.LogWarning(sb.ToString());
            else Debug.Log(sb.ToString());
        }

        [MenuItem(HorrorFPSMenu.Shops + "Restock All Shops", false, HorrorFPSMenu.ShopsOrder + 1)]
        static void RestockAll()
        {
            List<ShopData> shops = AllShops();
            for (int i = 0; i < shops.Count; i++) Shops.Restock(shops[i]);
            Debug.Log("[Shops] Estoque de " + shops.Count + " loja(s) reposto.");
        }

        [MenuItem(HorrorFPSMenu.Shops + "Restock All Shops", true)]
        static bool CanRestockAll() { return Application.isPlaying; }

        static List<ShopData> AllShops()
        {
            List<ShopData> list = new List<ShopData>();
            string[] guids = AssetDatabase.FindAssets("t:ShopData");
            for (int i = 0; i < guids.Length; i++)
            {
                ShopData s = AssetDatabase.LoadAssetAtPath<ShopData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (s != null) list.Add(s);
            }
            return list;
        }
    }
}
