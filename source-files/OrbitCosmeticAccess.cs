using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool catalogCosmetics;
    private uint selectedSessionLevel=10;
    private int cosmeticCount=-1;
    private readonly HashSet<string> catalogIds=new(StringComparer.Ordinal);
    private IntPtr cosmeticManager;
    internal static bool CosmeticCatalogEnabled()=>Current?.catalogCosmetics==true&&!Current.failed;
    [HideFromIl2Cpp]
    internal bool CatalogOwns(string id)
    {
        if(!CosmeticCatalogEnabled()||string.IsNullOrEmpty(id)||!DestroyableSingleton<HatManager>.InstanceExists)return false;
        var manager=DestroyableSingleton<HatManager>.Instance;
        var count=(manager.allHats?.Length??0)+(manager.allSkins?.Length??0)+(manager.allPets?.Length??0)+(manager.allVisors?.Length??0)+(manager.allNamePlates?.Length??0);
        if(cosmeticManager!=manager.Pointer||cosmeticCount!=count)
        {
            catalogIds.Clear();cosmeticManager=manager.Pointer;cosmeticCount=count;
            RememberCosmeticIds(manager.allHats);RememberCosmeticIds(manager.allSkins);RememberCosmeticIds(manager.allPets);RememberCosmeticIds(manager.allVisors);RememberCosmeticIds(manager.allNamePlates);
        }
        return catalogIds.Contains(id);
    }
    [HideFromIl2Cpp]
    private void RememberCosmeticIds<T>(Il2CppReferenceArray<T>? items) where T:CosmeticData
    {if(items==null)return;foreach(var item in items)if(item&&!string.IsNullOrEmpty(item.ProdId))catalogIds.Add(item.ProdId);}
    [HideFromIl2Cpp]
    internal static Il2CppReferenceArray<T> EquippableCatalog<T>(HatManager manager,Il2CppReferenceArray<T>? items,Il2CppReferenceArray<T> original) where T:CosmeticData
    {
        if(!CosmeticCatalogEnabled()||items==null)return original;
        // Preserve the native blacklist and use only identifiers shipped in this catalog.
        return new Il2CppReferenceArray<T>(items.Where(x=>x&&!string.IsNullOrEmpty(x.ProdId)&&
            (manager.CosmeticBlackList==null||!manager.CosmeticBlackList.Contains(x))).ToArray());
    }


}

[HarmonyPatch(typeof(PlayerPurchasesData),nameof(PlayerPurchasesData.GetPurchase))]
internal static class NativeCatalogOwnership
{
    private static void Postfix(string __0,ref bool __result)
    {if(!__result&&OrbitOverlay.Current?.CatalogOwns(__0)==true)__result=true;}
}
[HarmonyPatch(typeof(HatManager),nameof(HatManager.GetUnlockedHats))]
internal static class NativeCatalogHats
{private static void Postfix(HatManager __instance,ref Il2CppReferenceArray<HatData> __result)=>__result=OrbitOverlay.EquippableCatalog(__instance,__instance.allHats,__result);}
[HarmonyPatch(typeof(HatManager),nameof(HatManager.GetUnlockedSkins))]
internal static class NativeCatalogSkins
{private static void Postfix(HatManager __instance,ref Il2CppReferenceArray<SkinData> __result)=>__result=OrbitOverlay.EquippableCatalog(__instance,__instance.allSkins,__result);}
[HarmonyPatch(typeof(HatManager),nameof(HatManager.GetUnlockedVisors))]
internal static class NativeCatalogVisors
{private static void Postfix(HatManager __instance,ref Il2CppReferenceArray<VisorData> __result)=>__result=OrbitOverlay.EquippableCatalog(__instance,__instance.allVisors,__result);}
[HarmonyPatch(typeof(HatManager),nameof(HatManager.GetUnlockedPets))]
internal static class NativeCatalogPets
{private static void Postfix(HatManager __instance,ref Il2CppReferenceArray<PetData> __result)=>__result=OrbitOverlay.EquippableCatalog(__instance,__instance.allPets,__result);}
[HarmonyPatch(typeof(HatManager),nameof(HatManager.GetUnlockedNamePlates))]
internal static class NativeCatalogNameplates
{private static void Postfix(HatManager __instance,ref Il2CppReferenceArray<NamePlateData> __result)=>__result=OrbitOverlay.EquippableCatalog(__instance,__instance.allNamePlates,__result);}
