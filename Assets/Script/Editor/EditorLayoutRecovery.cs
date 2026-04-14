using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

[InitializeOnLoad]
internal static class EditorLayoutRecovery
{
    private const string RecoverySessionKey = "GAM301_Assignment.EditorLayoutRecoveryRan";

    static EditorLayoutRecovery()
    {
        if (SessionState.GetBool(RecoverySessionKey, false))
            return;

        SessionState.SetBool(RecoverySessionKey, true);
        EditorApplication.delayCall += RecoverLayout;
    }

    private static void RecoverLayout()
    {
        try
        {
            Selection.objects = Array.Empty<UnityEngine.Object>();
            Selection.activeObject = null;
            InternalEditorUtility.LoadDefaultLayout();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Editor layout recovery skipped: {exception.Message}");
        }
    }
}