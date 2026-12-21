using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Forma;
using Forma.Editor;

#if UNITY_6000_7_OR_NEWER
// Retain editor subscriptions across play mode. State is explicitly managed.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
public static class DomainCheck
{
    static int cycles;
    static int phase;
    static bool enabled;
    static EnterPlayModeOptions options;
    static double deadline;
    static void End(int code)
    {
        EditorApplication.playModeStateChanged-=Transition;
        EditorApplication.update-=Timeout;
        EditorSettings.enterPlayModeOptions=options;
        EditorSettings.enterPlayModeOptionsEnabled=enabled;
        EditorApplication.Exit(code);
    }
    static void Timeout()
    {
        if(EditorApplication.timeSinceStartup>deadline) { End(2); return; }
        if(phase==1)
        {
            phase=0;
            EditorApplication.ExitPlaymode();
        }
        else if(phase==2)
        {
            phase=0;
            if(++cycles<2) EditorApplication.EnterPlaymode();
            else
            {
                Debug.Log("FORMA PASS two play cycles with domain reload disabled");
                Debug.Log("FORMA PROBE BEGIN");
                EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                Debug.Log("FORMA PROBE END");
                End(0);
            }
        }
    }
    public static void Run()
    {
        enabled=EditorSettings.enterPlayModeOptionsEnabled;
        options=EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Reload fixture").AddComponent<ModifierStack>();
        EditorSceneManager.SaveScene(scene,"Assets/Reload"+Guid.NewGuid().ToString("N")+".unity");
        deadline=EditorApplication.timeSinceStartup+80;
        EditorApplication.playModeStateChanged+=Transition;
        EditorApplication.update+=Timeout;
        EditorApplication.EnterPlaymode();
    }
    static void Transition(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode) phase=1;
        if(state==PlayModeStateChange.EnteredEditMode) phase=2;
    }
}
