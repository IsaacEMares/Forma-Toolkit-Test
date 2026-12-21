using System;
using System.Linq;
using Forma;
using Forma.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class RecordCheck
{
    static void Check(bool pass,string label)
    {
        if(!pass) throw new Exception("FORMA FAILED " + label);
        Debug.Log("FORMA PASS " + label);
    }
    static void Link(FormaRecord record,string field, Object obj)
    {
        var so=new SerializedObject(record);
        var prop=so.FindProperty(field);
        if(prop.isArray) { prop.arraySize++; prop=prop.GetArrayElementAtIndex(prop.arraySize-1); }
        prop.objectReferenceValue=obj;
        so.ApplyModifiedProperties();
    }
    static string Key(FormaRecord record)
    {
        if(!RecordIdentity.TryPersistentKey(record,out var key)) throw new Exception("No persistent key for "+record.name);
        return key;
    }
    static bool Width(FormaRecord record,float expected) => record.TryRead("width",out var x) && x==expected;

    public static void Run()
    {
        if(!Application.isBatchMode) throw new Exception("Use only in an isolated batch project.");
        FormaCheck.Run();
        string folder="FormaFixture"+Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets",folder);
        string path="Assets/"+folder+"/";
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var shared=ScriptableObject.CreateInstance<FormaDefinition>();
        shared.defaultRole="Window";
        AssetDatabase.CreateAsset(shared,path+"Definition.asset");
        var wall=new GameObject("Wall").AddComponent<FormaRecord>();
        var win=new GameObject("Window").AddComponent<FormaRecord>();
        win.transform.SetParent(wall.transform);
        win.transform.localPosition=Vector3.up;
        Link(win,"definition",shared);
        Link(wall,"links",win);
        Check(!RecordIdentity.TryPersistentKey(win,out _),"unsaved scene is transient");
        Check(win.TrySet("width",1f,0) && !win.TrySet("width",3f,0),"revision guard");
        var so=new SerializedObject(win);
        var locks=so.FindProperty("protectedFields");
        locks.arraySize=1;
        locks.GetArrayElementAtIndex(0).stringValue="height";
        so.ApplyModifiedProperties();
        Check(!win.TrySet("height",5,win.Revision),"protected parameter");
        var prefab=PrefabUtility.SaveAsPrefabAsset(wall.gameObject,path+"Wall.prefab");
        Object.DestroyImmediate(wall.gameObject);
        var outside=new GameObject("Street").AddComponent<FormaRecord>();
        var first=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        Link(first.GetComponent<FormaRecord>(),"links",outside);
        var second=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        Link(second.GetComponent<FormaRecord>(),"links",outside);
        var third=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        Link(third.GetComponent<FormaRecord>(),"links",outside);
        var cloned=Object.Instantiate(first);
        var cloneSource=first.GetComponent<FormaRecord>();
        var cloneRoot=cloned.GetComponent<FormaRecord>();
        Check(cloneRoot.Links[0]!=cloneSource.Links[0] && cloneRoot.Links[0].Parent==cloneRoot && cloneRoot.Links[1]==outside,"clone remaps only internal references");
        Object.DestroyImmediate(cloned);
        var children=new[]{first,second,third}.Select(go=>go.GetComponentInChildren<FormaRecord>(true).Links[0]).ToArray();
        Check(children.Distinct().Count()==3 && children.All(c=>c.Parent.Links[1]==outside),"internal and external clone links");
        Check(children.Select(c=>c.LiveId).Distinct().Count()==3,"live identity");
        var file=path+"A.unity";
        Check(EditorSceneManager.SaveScene(scene,file),"save fixture");
        var ids=children.Select(Key).ToArray();
        Check(ids.Distinct().Count()==3 && children.Select(c=>c.LocalId).Distinct().Count()==1,"unique occurrences with shared local ID");
        var target=children[1];
        target.name="Edited window";
        PrefabUtility.RecordPrefabInstancePropertyModifications(target.gameObject);
        Check(RecordIdentity.SetParameter(target,"width",2,1),"instance edit");
        third.SetActive(false);
        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        scene=EditorSceneManager.OpenScene(file);
        var map=RecordIdentity.Index(scene);
        var loaded=ids.Select(k=>map[k]).ToArray();
        Check(loaded.All(c=>PrefabUtility.IsPartOfPrefabInstance(c)),"prefab connections after reload");
        Check(loaded[1].name=="Edited window" && Width(loaded[0],1) && Width(loaded[1],2) && Width(loaded[2],1),"rename and isolated edit after reload");
        Check(loaded.All(c=>c.Definition==shared && c.Role=="Window" && c.transform.localPosition==Vector3.up && c.Parent.Links[0]==c && c.Parent.Links[1].name=="Street"),"shared asset, local pose and links after reload");
        var copy=path+"B.unity";
        AssetDatabase.CopyAsset(file,copy);
        var other=EditorSceneManager.OpenScene(copy,OpenSceneMode.Additive);
        var secondMap=RecordIdentity.Index(other);
        Check(secondMap.Count==map.Count && !secondMap.Keys.Intersect(map.Keys).Any(),"additive scene copy");
        Check(loaded[1].Revision==2 && !loaded[1].TrySet("width",4,1),"revision after reload");
    }
}

