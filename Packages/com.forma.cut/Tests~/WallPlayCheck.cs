using System;
using System.IO;
using Forma.Cut;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WallPlayCheck
{
    const string Flag="Forma.Cut.PlayFixture";
    static WallPlayCheck()
    {
        EditorApplication.update-=Poll;
        EditorApplication.update+=Poll;
    }
    public static void Run()
    {
        var path=File.ReadAllLines(Path.Combine(Application.dataPath,"..","wall-fixture.txt"))[0];
        EditorSceneManager.OpenScene(path);
        SessionState.SetBool(Flag,true);
        EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
    }
    static void Poll()
    {
        if(!SessionState.GetBool(Flag,false) || !EditorApplication.isPlaying || Time.frameCount<3) return;
        SessionState.SetBool(Flag,false);
        try
        {
            var w=GameObject.Find("Forma Wall").GetComponent<WallAuthoring>();
            Physics.SyncTransforms();
            bool Blocked(float x)=>Physics.CapsuleCast(w.transform.TransformPoint(x,.4f,-1),
                w.transform.TransformPoint(x,1.4f,-1),.4f,w.transform.forward,2.4f);
            if(Blocked(1.6f)) throw new Exception("Door blocked");
            Debug.Log("FORMA PASS 0.4 radius and 1.8 height capsule through rotated door");
            if(!Blocked(3)) throw new Exception("Disabled doorway still open");
            Debug.Log("FORMA PASS disabled doorway blocks capsule");
            if(!Blocked(4.5f)) throw new Exception("Missing sill");
            Debug.Log("FORMA PASS window sill blocks capsule");
            EditorApplication.Exit(0);
        }
        catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}

