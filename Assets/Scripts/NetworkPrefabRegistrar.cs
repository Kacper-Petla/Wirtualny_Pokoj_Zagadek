using Unity.Netcode;
using UnityEngine;

public static class NetworkPrefabRegistrar
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterPrefabsBeforeNetworkStart()
    {
        // £aduje wszystkie prefaby z Assets/Resources/NetworkPrefabs
        GameObject[] prefabs = Resources.LoadAll<GameObject>("NetworkPrefabs");

        if (NetworkManager.Singleton == null)
        {
            Debug.LogWarning("[NetworkPrefabRegistrar] Brak aktywnego NetworkManager.Singleton!");
            return;
        }

        foreach (GameObject prefab in prefabs)
        {
            if (prefab.TryGetComponent<NetworkObject>(out _))
            {
                NetworkManager.Singleton.AddNetworkPrefab(prefab);
            }
        }
    }
}