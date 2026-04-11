using UnityEngine;
using UnityEditor;

public class FindMissingScriptsInProject
{
    [MenuItem("Tools/Find Missing Scripts In Project")]
    static void FindMissingScripts()
    {
        string[] allAssetPaths = AssetDatabase.GetAllAssetPaths();
        int count = 0;
        foreach (string path in allAssetPaths)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null)
            {
                Component[] components = go.GetComponentsInChildren<Component>(true);
                foreach (Component c in components)
                {
                    if (c == null)
                    {
                        Debug.LogWarning("Missing script in: " + path, go);
                        count++;
                    }
                }
            }
        }
        Debug.Log("Total missing scripts in project: " + count);
    }
}